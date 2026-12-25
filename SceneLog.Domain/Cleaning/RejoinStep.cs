using SceneLog.Domain.Models;
using System.Text;
using System.Text.RegularExpressions;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Recolle les messages coupés d'un même locuteur, canal et index, sauf jets, « [STS] »,
/// StandardEmote, Random et locuteur null. Les marqueurs ne sont retirés que des chaînes
/// recollées ; les regex sont précompilées.
/// </summary>
public sealed class RejoinStep
{
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(120);
    private const int LongMessageBytes = 400;

    // « >> » avant « > » pour retirer le marqueur complet.
    private static readonly string[] EndMarkers = [">>", ">", "→", "+", "[…]", "[...]", "(suite)"];
    private static readonly string[] StartMarkers = [">", "→", "[…]", "[...]", "(suite)"];

    // Numérotation « n/total » (1 à 2 chiffres), en début ou fin de texte.
    private static readonly Regex NumberingAtStart = new(@"^\s*\(?\s*(\d{1,2})\s*/\s*(\d{1,2})\s*\)?", RegexOptions.Compiled);
    private static readonly Regex NumberingAtEnd = new(@"\(?\s*(\d{1,2})\s*/\s*(\d{1,2})\s*\)?\s*$", RegexOptions.Compiled);
    private static readonly Regex NumberingStartToRemove = new(@"^\s*\(?\s*\d{1,2}\s*/\s*\d{1,2}\s*\)?\s*", RegexOptions.Compiled);
    private static readonly Regex NumberingEndToRemove = new(@"\s*\(?\s*\d{1,2}\s*/\s*\d{1,2}\s*\)?\s*$", RegexOptions.Compiled);

    private enum RejoinCause { None, Numbering, EndMarker, StartMarker, Length }

    private sealed record Link(RejoinCause Cause, bool LeftNumberingAtStart, bool RightNumberingAtStart);

    /// <summary>
    /// Retourne des groupes dans l'ordre des Id du premier morceau. Les entrées non
    /// recollables forment des groupes singletons au texte intact.
    /// </summary>
    /// <param name="interruptingIds">
    /// Ids d'entrées qui interrompent un recollage, y compris les changements de lieu
    /// masqués. Deux messages séparés par un tel Id ne sont jamais recollés.
    /// </param>
    public List<RejoinGroup> Apply(Scene scene, List<CleaningEntry> entries, IReadOnlyCollection<int>? interruptingIds = null)
    {
        var result = new List<RejoinGroup>();
        var interrupting = interruptingIds is null ? null : interruptingIds.OrderBy(i => i).ToList();

        // Les messages d'autres personnes peuvent s'intercaler dans une chaîne.
        foreach (var group in entries.Where(CanRejoin).GroupBy(KeyOf))
        {
            var chain = new List<CleaningEntry>();
            var links = new List<Link>();
            foreach (var e in group.OrderBy(e => e.Entry.Id))
            {
                if (chain.Count > 0)
                {
                    var last = chain[^1];
                    var gap = e.Entry.At - last.Entry.At;
                    var link = (gap > MaxGap || gap < TimeSpan.Zero || IsInterrupted(interrupting, last.Entry.Id, e.Entry.Id))
                        ? new Link(RejoinCause.None, false, false)
                        : GetLink(last, e);

                    if (link.Cause == RejoinCause.None)
                    {
                        result.Add(MakeGroup(chain, links));
                        chain = [];
                        links = [];
                    }
                    else
                    {
                        links.Add(link);
                    }
                }
                chain.Add(e);
            }
            if (chain.Count > 0)
                result.Add(MakeGroup(chain, links));
        }

        foreach (var e in entries.Where(e => !CanRejoin(e)))
            result.Add(new RejoinGroup([e], e.Text));

        return result.OrderBy(g => g.Parts[0].Entry.Id).ToList();
    }

    private static string KeyOf(CleaningEntry e)
        => $"{e.Entry.Speaker!.Key}|{e.Entry.Channel}|{e.Entry.ChannelIndex?.ToString() ?? "-"}";

    /// <summary>Vrai si un Id interruptif (changement de lieu) se trouve strictement entre deux Ids.</summary>
    private static bool IsInterrupted(List<int>? sorted, int afterId, int beforeId)
    {
        if (sorted is null || sorted.Count == 0)
            return false;

        var index = sorted.BinarySearch(afterId);
        if (index < 0)
            index = ~index;
        else
            index++;

        return index < sorted.Count && sorted[index] < beforeId;
    }

    private static bool CanRejoin(CleaningEntry e)
    {
        if (e.Entry.Speaker is null)
            return false;
        if (e.IsRoll || RollDetector.IsRoll(e.Entry))
            return false;
        return e.Entry.Channel is not (SceneChannel.StandardEmote or SceneChannel.Random);
    }

    private static Link GetLink(CleaningEntry a, CleaningEntry b)
    {
        if (TryGetNumbering(a.Text, out var na, out var ta, out var aStart)
            && TryGetNumbering(b.Text, out var nb, out var tb, out var bStart)
            && ta == tb && nb == na + 1)
            return new Link(RejoinCause.Numbering, aStart, bStart);

        var aTrimmed = a.Text.TrimEnd();
        var bTrimmed = b.Text.TrimStart();

        if (EndMarkers.Any(m => aTrimmed.EndsWith(m, StringComparison.Ordinal)))
            return new Link(RejoinCause.EndMarker, false, false);

        if (StartMarkers.Any(m => bTrimmed.StartsWith(m, StringComparison.Ordinal)))
            return new Link(RejoinCause.StartMarker, false, false);

        if (Encoding.UTF8.GetByteCount(a.Text) >= LongMessageBytes && !EndsWithSentenceEnd(aTrimmed))
            return new Link(RejoinCause.Length, false, false);

        return new Link(RejoinCause.None, false, false);
    }

    /// <summary>
    /// Extrait une numérotation « n/total » en début (prioritaire) ou fin de texte.
    /// Exige 1 ≤ n ≤ total pour ne pas confondre une date avec une numérotation.
    /// </summary>
    private static bool TryGetNumbering(string text, out int n, out int total, out bool atStart)
    {
        n = 0;
        total = 0;
        atStart = false;

        var match = NumberingAtStart.Match(text);
        if (match.Success)
        {
            atStart = true;
        }
        else
        {
            match = NumberingAtEnd.Match(text);
            if (!match.Success)
                return false;
        }

        n = int.Parse(match.Groups[1].Value);
        total = int.Parse(match.Groups[2].Value);
        return n >= 1 && n <= total;
    }

    private static bool EndsWithSentenceEnd(string trimmed)
    {
        if (trimmed.Length == 0)
            return true;
        return trimmed[^1] is '.' or '!' or '?' or '…' or '"' or '\'' or '»' or '”' or '’';
    }

    private static RejoinGroup MakeGroup(List<CleaningEntry> chain, List<Link> links)
    {
        if (chain.Count == 1)
            return new RejoinGroup(chain, chain[0].Text);

        // Ne retire la numérotation que des morceaux recollés grâce à elle, à la
        // position qui a servi au lien.
        var removeStart = new bool[chain.Count];
        var removeEnd = new bool[chain.Count];
        for (var i = 0; i < links.Count; i++)
        {
            if (links[i].Cause != RejoinCause.Numbering)
                continue;

            if (links[i].LeftNumberingAtStart) removeStart[i] = true; else removeEnd[i] = true;
            if (links[i].RightNumberingAtStart) removeStart[i + 1] = true; else removeEnd[i + 1] = true;
        }

        var parts = chain
            .Select((e, i) => CleanMarkers(e.Text, removeStart[i], removeEnd[i]))
            .Where(t => t.Length > 0);
        return new RejoinGroup(chain, string.Join(" ", parts));
    }

    /// <summary>Retire les marqueurs d'un morceau recollé : numérotation (selon les drapeaux) et continuations.</summary>
    private static string CleanMarkers(string text, bool removeNumberingStart, bool removeNumberingEnd)
    {
        var t = text.Trim();

        if (removeNumberingStart)
        {
            var start = NumberingStartToRemove.Match(t);
            if (start.Success && start.Length > 0)
                t = t[start.Length..];
        }

        if (removeNumberingEnd)
        {
            var end = NumberingEndToRemove.Match(t);
            if (end.Success && end.Length > 0)
                t = t[..^end.Length];
        }

        t = t.Trim();
        foreach (var marker in EndMarkers)
        {
            if (t.EndsWith(marker, StringComparison.Ordinal))
            {
                t = t[..^marker.Length].TrimEnd();
                break;
            }
        }
        foreach (var marker in StartMarkers)
        {
            if (t.StartsWith(marker, StringComparison.Ordinal))
            {
                t = t[marker.Length..].TrimStart();
                break;
            }
        }
        return t.Trim();
    }
}
