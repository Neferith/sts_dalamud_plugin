using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Exporte pour Discord comme Markdown, sans échapper les crochets et avec U+200B après
/// chaque « @ ». <see cref="Split"/> produit des blocs de 1 900 caractères maximum, sans
/// couper une paire de substitution ni une séquence d'échappement et en préservant la
/// mise en forme.
/// </summary>
public sealed class DiscordExporter : ISceneExporter
{
    /// <summary>Taille maximale d'un bloc Discord.</summary>
    public const int MaxBlockLength = 1900;

    // Fenêtre de recherche d'un espace avant la limite : au-delà, coupe franche.
    private const int SpaceWindow = 500;

    private readonly ExportPreparer _preparer;

    /// <summary>Initialise l'exporteur.</summary>
    /// <param name="timeZone">Fuseau pour les dates et heures locales.</param>
    /// <param name="channelLabels">Libellés courts des canaux, propres à l'export.</param>
    public DiscordExporter(TimeZoneInfo timeZone, IReadOnlyDictionary<SceneChannel, string> channelLabels)
        => _preparer = new ExportPreparer(timeZone, channelLabels);

    /// <inheritdoc/>
    public string FileExtension => "txt";

    /// <inheritdoc/>
    public string Export(Scene scene, CleanedScene cleaned, ExportOptions options)
        => ExportPrepared(_preparer.Prepare(scene, cleaned, options));

    /// <inheritdoc/>
    public string ExportPrepared(PreparedExport prepared)
    {
        var blocks = new List<string>();

        if (prepared.Date is not null)
        {
            if (!string.IsNullOrWhiteSpace(prepared.Title))
                blocks.Add("# " + MarkdownRender.Escape(prepared.Title, discord: true));
            blocks.Add(prepared.Place is null
                ? MarkdownRender.Escape(prepared.Date, discord: true)
                : MarkdownRender.Escape(prepared.Date, discord: true) + " — "
                  + MarkdownRender.Escape(prepared.Place, discord: true));
            if (prepared.Participants.Count > 0)
            {
                blocks.Add("Participants : " + string.Join(", ",
                    prepared.Participants.Select(p => MarkdownRender.Escape(p, discord: true))));
            }
        }

        foreach (var line in prepared.Lines)
            blocks.Add(MarkdownRender.RenderLine(line, discord: true));

        return string.Join("\n\n", blocks);
    }

    /// <summary>Découpe un texte déjà échappé en blocs de <see cref="MaxBlockLength"/> caractères maximum.</summary>
    public IReadOnlyList<string> Split(string text)
    {
        var blocks = new List<string>();
        var current = "";

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine;
            while (true)
            {
                var candidate = current.Length == 0 ? line : current + "\n" + line;
                if (candidate.Length <= MaxBlockLength)
                {
                    current = candidate;
                    break;
                }
                if (current.Length > 0)
                {
                    blocks.Add(current);
                    current = "";
                    continue;
                }
                var (part, remaining) = CutLine(line);
                blocks.Add(part);
                line = remaining;
            }
        }

        if (current.Length > 0)
            blocks.Add(current);
        return blocks;
    }

    /// <summary>
    /// Coupe une ligne en préservant sa mise en forme. Si refermer et rouvrir les
    /// marqueurs empêcherait le reste de rétrécir, une coupe franche garantit la terminaison.
    /// </summary>
    private static (string Part, string Remaining) CutLine(string line)
    {
        var (cut, atSpace) = FindCut(line, MaxBlockLength);
        while (true)
        {
            var (stack, quote) = ScanFormatting(line, cut);
            var closers = string.Concat(stack.AsEnumerable().Reverse());
            if (cut + closers.Length <= MaxBlockLength)
            {
                var part = line[..cut] + closers;
                var remaining = (quote ? "> " : "") + string.Concat(stack)
                               + (atSpace ? line[(cut + 1)..] : line[cut..]);
                if (remaining.Length < line.Length)
                    return (part, remaining);

                // Coupe franche de secours : le reste rétrécit strictement.
                return (line[..cut], atSpace ? line[(cut + 1)..] : line[cut..]);
            }
            (cut, atSpace) = FindCut(line, cut - 1);
        }
    }

    /// <summary>
    /// Choisit la dernière espace dans la fenêtre de recherche, sinon la limite.
    /// Évite les séquences d'échappement, paires de substitution et doubles étoiles.
    /// </summary>
    private static (int Cut, bool AtSpace) FindCut(string line, int limit)
    {
        var min = Math.Max(1, limit - SpaceWindow);
        for (var s = Math.Min(limit, line.Length - 1); s >= min; s--)
        {
            if (line[s] == ' ')
                return (s, true);
        }

        var cut = Math.Max(1, Math.Min(limit, line.Length - 1)); // jamais 0 : le reste doit rétrécir
        while (cut > 1
               && (line[cut - 1] == '\\'
                   || (char.IsHighSurrogate(line[cut - 1]) && cut < line.Length && char.IsLowSurrogate(line[cut]))
                   || (line[cut - 1] == '*' && cut < line.Length && line[cut] == '*')))
        {
            cut--;
        }
        return (cut, false);
    }

    /// <summary>
    /// Analyse les marqueurs encore ouverts avant la coupe et la citation en tête de ligne.
    /// Ignore les séquences échappées.
    /// </summary>
    private static (List<string> Stack, bool Quote) ScanFormatting(string line, int cut)
    {
        var stack = new List<string>();
        var quote = line.StartsWith("> ", StringComparison.Ordinal);
        for (var i = 0; i < cut; i++)
        {
            var c = line[i];
            if (c == '\\')
            {
                i++;
                continue;
            }
            if (c == '*')
            {
                if (i + 1 < cut && line[i + 1] == '*')
                {
                    Toggle(stack, "**");
                    i++;
                }
                else
                {
                    Toggle(stack, "*");
                }
                continue;
            }
            if (c == '_')
            {
                Toggle(stack, "_");
            }
        }
        return (stack, quote);
    }

    private static void Toggle(List<string> stack, string marker)
    {
        if (stack.Count > 0 && stack[^1] == marker)
            stack.RemoveAt(stack.Count - 1);
        else
            stack.Add(marker);
    }
}
