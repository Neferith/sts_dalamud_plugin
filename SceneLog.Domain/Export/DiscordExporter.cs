using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Exporteur Discord (lot 7.1) : comme Markdown, sans échapper [ ], avec U+200B
/// après chaque « @ ». Méthode <see cref="Split"/> : blocs de 1 900 caractères
/// maximum (U+200B et échappements compris), coupés entre deux lignes ; une ligne
/// trop longue est coupée à une espace proche de la limite, sinon à la limite.
/// Jamais de coupe dans une paire de substitution (emoji) ni dans une séquence
/// d'échappement ; une ligne coupée garde sa mise en forme (refermer puis rouvrir
/// _ ou **, répéter « &gt; ») ; aucun bloc vide.
/// </summary>
public sealed class DiscordExporter : ISceneExporter
{
    /// <summary>Taille maximale d'un bloc Discord.</summary>
    public const int MaxBlockLength = 1900;

    // Fenêtre de recherche d'une espace avant la limite : au-delà, coupe franche.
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

    /// <summary>
    /// Découpe un texte exporté en blocs de <see cref="MaxBlockLength"/> caractères
    /// maximum. Attend un texte DÉJÀ échappé (séquences « \X » bien formées).
    /// </summary>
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
                    // La ligne ne tient pas avec le bloc courant : on ferme le bloc
                    // et on réessaie la ligne seule.
                    blocks.Add(current);
                    current = "";
                    continue;
                }
                // Ligne seule trop longue : la couper.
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
    /// Coupe une ligne trop longue en (partie, reste), mise en forme préservée.
    /// SÉCURITÉ anti-boucle : si le reste n'est pas STRICTEMENT plus court que la
    /// ligne (pile de mise en forme qui grandit sans fin sur des marqueurs mal
    /// appariés), coupe franche SANS refermer ni rouvrir — le reste rétrécit
    /// toujours, la découpe terminate garantit.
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
            // Refermer la mise en forme dépasserait la limite : couper plus court.
            (cut, atSpace) = FindCut(line, cut - 1);
        }
    }

    /// <summary>
    /// Position de coupe : dernière espace dans la fenêtre [limite-500, limite),
    /// sinon coupe franche à la limite (jamais dans une séquence d'échappement
    /// ni une paire de substitution).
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
        // Ne jamais couper entre « \ » et son caractère, dans une paire de
        // substitution, ni entre les deux étoiles de « ** ».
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
    /// Analyse la mise en forme ouverte dans line[0..cut) : pile de marqueurs
    /// (« ** », « _ » ou « * » italique écrit par un joueur) encore ouverts, et
    /// citation « &gt; » en tête de ligne. Les séquences échappées (« \X ») sont ignorées.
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
                i++; // séquence d'échappement : ignorer les deux caractères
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
                    Toggle(stack, "*"); // italique « *…* » écrit par un joueur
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
