using SceneLog.Resources;
using System.Collections.Generic;
using System.Text;

namespace SceneLog.ViewModels;

/// <summary>Logique pure de l'export : blocs Discord, aperçus tronqués et libellés compteurs.</summary>
public static class ExportWindowModel
{
    /// <summary>Nombre de lignes max de l'aperçu (HTML et Markdown).</summary>
    public const int MaxPreviewLines = 200;

    /// <summary>Nombre de caractères max du début de bloc affiché dans la liste Discord.</summary>
    public const int MaxBlockPreviewChars = 48;

    // Marques retirées à l'affichage ; les codes évitent les littéraux délicats dans le source.
    private static bool IsFormattingMark(char c)
        => c is '*' or '_' or '>' || c == (char)92 || c == (char)0x200B;

    /// <summary>Premier bloc non copié, null s'il n'y en a pas ou si tous sont copiés.</summary>
    public static int? FirstUncopiedBlock(int blockCount, IReadOnlySet<int> copied)
    {
        for (var i = 0; i < blockCount; i++)
        {
            if (!copied.Contains(i))
                return i;
        }
        return null;
    }

    /// <summary>Nettoie le début d'un bloc pour l'affichage seulement, sans modifier le texte copié ni casser une paire de substitution.</summary>
    public static string BlockPreview(string block)
    {
        var stripped = new StringBuilder(block.Length);
        var previousSpace = false;
        foreach (var c in block)
        {
            if (IsFormattingMark(c))
                continue;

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

        // Retirer aussi l'en-tête Markdown et les espaces qui l'entourent.
        var text = stripped.ToString().TrimStart().TrimStart('#').TrimStart();
        if (text.Length <= MaxBlockPreviewChars)
            return text;

        var cut = MaxBlockPreviewChars;
        if (char.IsHighSurrogate(text[cut - 1]))
            cut--; // Préserver les paires de substitution.
        return text[..cut] + "…";
    }

    /// <summary>Découpe l'aperçu à l'application du résultat, pas à chaque image, avec indicateur de troncature.</summary>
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
            DisplayText.CountLabel(count, Strings.MessageSingular, Strings.MessagePlural));

    /// <summary>« 1 message copié sur 6 » / « 2 messages copiés sur 6 » (accord compris).</summary>
    public static string CopiedCountLabel(int copied, int total)
        => string.Format(Strings.ExportCopiedCountLabel,
            DisplayText.CountLabel(copied, Strings.MessageSingular, Strings.MessagePlural),
            copied <= 1 ? Strings.ExportCopiedSingular : Strings.ExportCopiedPlural,
            total);
}
