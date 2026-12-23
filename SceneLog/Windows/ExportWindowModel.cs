using SceneLog.Resources;
using System.Collections.Generic;
using System.Text;

namespace SceneLog.Windows;

/// <summary>
/// Logique pure de la fenêtre d'export (lot 8.4), testable sans ImGui ni Dalamud :
/// premier bloc Discord à copier, début d'un bloc pour la liste (marques de mise en
/// forme retirées, coupe sans casser une paire de substitution), découpe de l'aperçu
/// (calculée UNE fois par résultat), libellés compteurs (« 1 message », « 6 messages »).
/// </summary>
public static class ExportWindowModel
{
    /// <summary>Nombre de lignes max de l'aperçu (HTML et Markdown).</summary>
    public const int MaxPreviewLines = 200;

    /// <summary>Nombre de caractères max du début de bloc affiché dans la liste Discord.</summary>
    public const int MaxBlockPreviewChars = 48;

    // Marques de mise en forme retirées à l'affichage : * _ > , backslash (code 92)
    // et espace de largeur nulle U+200B (code 0x200B). Écrits en codes de caractères
    // pour éviter tout littéral délicat dans le source.
    private static bool IsFormattingMark(char c)
        => c is '*' or '_' or '>' || c == (char)92 || c == (char)0x200B;

    /// <summary>
    /// Index du premier bloc NON copié (mis en avant dans la liste), null s'il n'y a
    /// aucun bloc ou si tous sont copiés.
    /// </summary>
    public static int? FirstUncopiedBlock(int blockCount, IReadOnlySet<int> copied)
    {
        for (var i = 0; i < blockCount; i++)
        {
            if (!copied.Contains(i))
                return i;
        }
        return null;
    }

    /// <summary>
    /// Début d'un bloc pour la liste Discord — AFFICHAGE SEUL (le texte copié ne
    /// change pas) : marques de mise en forme retirées, retours à la ligne remplacés
    /// par une espace, espaces multiples réduites à une, « # » de tête retirés
    /// (en-tête Markdown de la scène), espaces de tête retirés, coupé à
    /// <see cref="MaxBlockPreviewChars"/> sans jamais couper une paire de
    /// substitution (emoji), « … » ajouté si coupé. Bloc vide → "".
    /// </summary>
    public static string BlockPreview(string block)
    {
        var stripped = new StringBuilder(block.Length);
        var previousSpace = false;
        foreach (var c in block)
        {
            if (IsFormattingMark(c))
                continue;

            // Retour à la ligne → espace ; espaces multiples réduites à une.
            var outChar = c is '\r' or '\n' ? ' ' : c;
            if (outChar == ' ')
            {
                if (previousSpace)
                    continue;
                previousSpace = true;
            }
            else
            {
                previousSpace = false;
            }
            stripped.Append(outChar);
        }

        // Espaces de tête puis « # » de tête (en-tête Markdown), puis espaces
        // qui les suivaient.
        var text = stripped.ToString().TrimStart().TrimStart('#').TrimStart();
        if (text.Length <= MaxBlockPreviewChars)
            return text;

        var cut = MaxBlockPreviewChars;
        if (char.IsHighSurrogate(text[cut - 1]))
            cut--; // ne pas couper une paire de substitution (emoji) en deux
        return text[..cut] + "…";
    }

    /// <summary>
    /// Découpe l'aperçu UNE fois (à l'application d'un résultat, pas à chaque image) :
    /// au plus <see cref="MaxPreviewLines"/> lignes + indicateur de troncature.
    /// </summary>
    public static (string[] Lines, bool Truncated) PreviewLines(string text)
    {
        var lines = text.Split('\n');
        return lines.Length > MaxPreviewLines
            ? (lines[..MaxPreviewLines], true)
            : (lines, false);
    }

    /// <summary>« 1 message à coller dans l'ordre » / « 6 messages à coller dans l'ordre ».</summary>
    public static string BlocksToCopyLabel(int count)
        => string.Format(Strings.ExportBlocksToCopyLabel,
            MainWindowModel.CountLabel(count, Strings.MessageSingular, Strings.MessagePlural));

    /// <summary>« 1 message copié sur 6 » / « 2 messages copiés sur 6 » (accord compris).</summary>
    public static string CopiedCountLabel(int copied, int total)
        => string.Format(Strings.ExportCopiedCountLabel,
            MainWindowModel.CountLabel(copied, Strings.MessageSingular, Strings.MessagePlural),
            copied <= 1 ? Strings.ExportCopiedSingular : Strings.ExportCopiedPlural,
            total);
}
