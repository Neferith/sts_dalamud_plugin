using SceneLog.Domain.Models;
using System.Text;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Nettoie le HRP : groupes « (( … )) », ouvertures sur plusieurs messages (même
/// locuteur, canal et index, 60 s) et « )) » orphelins. Applique aussi l'option des
/// parenthèses simples.
/// </summary>
public sealed class HrpStep : ICleaningStep
{
    private static readonly TimeSpan MultiMessageWindow = TimeSpan.FromSeconds(60);

    private sealed class PendingOpen
    {
        public required CleaningEntry Entry { get; init; }
        public required DateTimeOffset At { get; init; }
        public bool Consumed { get; set; }
    }

    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        var pendingByKey = new Dictionary<string, List<PendingOpen>>();

        foreach (var e in entries)
        {
            if (e.IsHidden || e.ForceShow)
                continue;

            // Un changement de lieu n'est jamais du HRP.
            if (e.Entry.Channel == SceneChannel.PlaceChange)
                continue;

            var text = e.Entry.Text;
            var (pairs, orphanOpens, orphanCloses) = PairUp(HrpParser.ParseDouble(text));

            foreach (var (open, close) in pairs)
                e.Removals.Add((open.Position, close.Position + 2 - open.Position));

            foreach (var open in orphanOpens)
            {
                e.Removals.Add((open.Position, text.Length - open.Position));
                if (e.Entry.Speaker is not null)
                {
                    var key = KeyOf(e.Entry);
                    if (!pendingByKey.TryGetValue(key, out var list))
                        pendingByKey[key] = list = [];
                    list.Add(new PendingOpen { Entry = e, At = e.Entry.At });
                }
            }

            // Fermetures orphelines : consommées par une ouverture en attente, sinon
            // masquées, sauf si elles ferment des « ( » simples du même message.
            foreach (var close in orphanCloses)
            {
                var consumed = TryConsumeClose(e, close, pendingByKey, out var existedButTooLate);
                if (consumed is not null)
                {
                    // Dans les 60 s, masque aussi les messages intermédiaires du même
                    // locuteur, canal et index.
                    MaskIntermediates(entries, e, consumed);
                    continue;
                }

                if (existedButTooLate)
                    continue; // Ouverture trop ancienne : pas orpheline.

                if (HrpParser.UnclosedParenDepthBefore(text, close.Position) > 0)
                    continue;

                e.Hide(HiddenReason.OutOfCharacter);
            }

            if (scene.Cleaning.CleanSimpleParentheses)
                ApplySimpleParentheses(e);
        }

        foreach (var e in entries)
        {
            if (e.IsHidden || e.ForceShow || e.Removals.Count == 0)
                continue;

            e.Text = RebuildText(e.Entry.Text, e.Removals);
            if (!e.Text.Any(char.IsLetterOrDigit) && e.Text is not ("…" or "..."))
                e.Hide(HiddenReason.OutOfCharacter);
        }
    }

    private static string KeyOf(SceneEntry entry)
        => $"{entry.Speaker!.Key}|{entry.Channel}|{entry.ChannelIndex?.ToString() ?? "-"}";

    private static (List<(HrpMarker Open, HrpMarker Close)> Pairs, List<HrpMarker> OrphanOpens, List<HrpMarker> OrphanCloses)
        PairUp(List<HrpMarker> markers)
    {
        var pairs = new List<(HrpMarker, HrpMarker)>();
        var orphanOpens = new List<HrpMarker>();
        var usedClosePositions = new HashSet<int>();
        var closes = markers.Where(m => !m.IsOpen).OrderBy(m => m.Position).ToList();

        foreach (var open in markers.Where(m => m.IsOpen).OrderBy(m => m.Position))
        {
            HrpMarker? close = closes
                .Where(c => c.Position > open.Position && !usedClosePositions.Contains(c.Position))
                .Cast<HrpMarker?>()
                .FirstOrDefault();

            if (close is { } found)
            {
                usedClosePositions.Add(found.Position);
                pairs.Add((open, found));
            }
            else
            {
                orphanOpens.Add(open);
            }
        }

        var orphanCloses = closes.Where(c => !usedClosePositions.Contains(c.Position)).ToList();
        return (pairs, orphanOpens, orphanCloses);
    }

    /// <summary>
    /// Consomme une fermeture avec la dernière ouverture en attente de la même clé.
    /// <paramref name="existedButTooLate"/> indique une ouverture trop ancienne, qui
    /// empêche de traiter la fermeture comme orpheline.
    /// </summary>
    private static PendingOpen? TryConsumeClose(CleaningEntry e, HrpMarker close, Dictionary<string, List<PendingOpen>> pendingByKey, out bool existedButTooLate)
    {
        existedButTooLate = false;

        if (e.Entry.Speaker is null)
            return null;

        if (!pendingByKey.TryGetValue(KeyOf(e.Entry), out var list))
            return null;

        for (var i = list.Count - 1; i >= 0; i--)
        {
            var open = list[i];
            if (open.Consumed || ReferenceEquals(open.Entry, e))
                continue;

            var elapsed = e.Entry.At - open.At;
            if (elapsed < TimeSpan.Zero)
                continue;

            if (elapsed <= MultiMessageWindow)
            {
                open.Consumed = true;
                e.Removals.Add((0, close.Position + 2));
                return open;
            }

            existedButTooLate = true;
            return null;
        }

        return null;
    }

    /// <summary>
    /// Masque les messages strictement entre l'ouverture et sa fermeture pour la même clé.
    /// Ignore les choix « Show » et les entrées déjà masquées.
    /// </summary>
    private static void MaskIntermediates(List<CleaningEntry> entries, CleaningEntry closer, PendingOpen open)
    {
        var key = KeyOf(closer.Entry);
        foreach (var e in entries)
        {
            if (ReferenceEquals(e, open.Entry) || ReferenceEquals(e, closer))
                continue;
            if (e.IsHidden || e.ForceShow || e.Entry.Speaker is null)
                continue;
            if (KeyOf(e.Entry) != key)
                continue;
            if (e.Entry.At <= open.At || e.Entry.At >= closer.Entry.At)
                continue;

            e.Hide(HiddenReason.OutOfCharacter);
        }
    }

    private static void ApplySimpleParentheses(CleaningEntry e)
    {
        if (e.IsRoll)
            return;

        foreach (var group in HrpParser.ClosedSimpleGroups(e.Entry.Text))
        {
            if (!IsRejoinMarker(group.Content))
                e.Removals.Add((group.Start, group.Length));
        }
    }

    private static bool IsRejoinMarker(string content)
    {
        if (content.Equals("suite", StringComparison.OrdinalIgnoreCase))
            return true;

        var slash = content.IndexOf('/');
        if (slash <= 0 || slash != content.LastIndexOf('/'))
            return false;
        return int.TryParse(content[..slash], out _) && int.TryParse(content[(slash + 1)..], out _);
    }

    private static string RebuildText(string text, List<(int Start, int Length)> removals)
    {
        var sorted = removals.OrderBy(r => r.Start).ToList();
        var merged = new List<(int Start, int End)>();
        foreach (var (start, length) in sorted)
        {
            var end = start + length;
            if (merged.Count > 0 && start <= merged[^1].End)
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, end));
            else
                merged.Add((start, end));
        }

        var sb = new StringBuilder(text.Length);
        var cursor = 0;
        foreach (var (start, end) in merged)
        {
            if (start > cursor)
                sb.Append(text, cursor, start - cursor);
            cursor = Math.Max(cursor, end);

            var next = cursor;
            while (next < text.Length && text[next] == ' ')
                next++;
            if (next < text.Length && text[next] is '.' or ',' or '…')
            {
                // Le retrait ne doit pas laisser d'espace avant ces ponctuations.
                // Ailleurs, l'espacement d'origine est conservé.
                while (sb.Length > 0 && sb[^1] == ' ')
                    sb.Length--;
                cursor = next;
            }
        }
        if (cursor < text.Length)
            sb.Append(text, cursor, text.Length - cursor);

        return CollapseSpaces(sb.ToString()).Trim();
    }

    private static string CollapseSpaces(string text)
    {
        var sb = new StringBuilder(text.Length);
        var previousSpace = false;
        foreach (var c in text)
        {
            if (c == ' ')
            {
                if (previousSpace)
                    continue;
                previousSpace = true;
            }
            else
            {
                previousSpace = false;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
