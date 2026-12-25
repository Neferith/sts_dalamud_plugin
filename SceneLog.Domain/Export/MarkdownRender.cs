using System.Text;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Rendu partagé de Markdown et Discord : échappement et lignes préparées.
/// Discord conserve les crochets et insère U+200B après chaque « @ ».
/// </summary>
internal static class MarkdownRender
{
    /// <summary>
    /// Échappe un texte pour Markdown ou Discord, avec U+200B après chaque « @ » pour
    /// Discord ; les étoiles ne sont échappées que si leur nombre est impair.
    /// <paramref name="protectLineStart"/> empêche un texte sans locuteur de devenir un titre, une liste ou une citation.
    /// </summary>
    public static string Escape(string text, bool discord, bool protectLineStart = false)
    {
        var escapeStars = text.Count(c => c == '*') % 2 != 0;
        var sb = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '`': sb.Append("\\`"); break;
                case '_': sb.Append("\\_"); break;
                case '<': sb.Append("\\<"); break;
                case '>': sb.Append("\\>"); break;
                case '~': sb.Append("\\~"); break;
                case '|': sb.Append("\\|"); break;
                case '[': sb.Append(discord ? "[" : "\\["); break;
                case ']': sb.Append(discord ? "]" : "\\]"); break;
                case '*': sb.Append(escapeStars ? "\\*" : "*"); break;
                case '@': sb.Append(discord ? "@\u200B" : "@"); break;
                default: sb.Append(c); break;
            }
        }
        var escaped = sb.ToString();
        if (!protectLineStart || text.Length == 0)
            return escaped;

        if (text[0] is '#' or '-' or '+')
            return "\\" + escaped;

        // Protège une liste à puces seulement si les étoiles sont conservées.
        if (text.Length > 1 && text[0] == '*' && text[1] == ' ' && !escapeStars)
            return "\\*" + escaped[1..];

        // Les positions restent identiques entre le texte et sa version échappée.
        var digits = 0;
        while (digits < text.Length && char.IsDigit(text[digits]))
            digits++;
        if (digits > 0 && digits < text.Length)
        {
            if (text[digits] == '.' && digits + 1 < text.Length && text[digits + 1] == ' ')
                return escaped.Insert(digits, "\\");
            if (text[digits] == ')')
                return escaped.Insert(digits, "\\");
        }

        return escaped;
    }

    /// <summary>Rend une ligne préparée, préfixe Journal compris.</summary>
    public static string RenderLine(PreparedLine line, bool discord)
    {
        var prefix = "";
        if (line.Time is not null)
            prefix += $"[{line.Time}] ";
        if (line.ChannelLabel is not null)
            prefix += $"[{Escape(line.ChannelLabel, discord)}] ";

        // Pour les jets, « > » passe devant le préfixe Journal.
        switch (line.Kind)
        {
            case PreparedLineKind.Roll:
                return $"> {prefix}**{Escape(line.DisplayName!, discord)}** — {Escape(line.Text, discord)}";
            case PreparedLineKind.Random:
                return $"> {prefix}{Escape(line.Text, discord)}";
        }

        var body = line.Kind switch
        {
            PreparedLineKind.PlaceChange => $"— {Escape(line.Text, discord)} —",
            PreparedLineKind.Speech => $"**{Escape(line.DisplayName!, discord)}** : {Escape(line.Text, discord)}",
            PreparedLineKind.Emote => $"**{Escape(line.DisplayName!, discord)}**{LineTextPreparer.EmoteSeparator(line.Text)}{Escape(line.Text, discord)}",
            PreparedLineKind.StandardEmote => $"_{Escape(line.Text, discord)}_",
            PreparedLineKind.Plain => Escape(line.Text, discord, protectLineStart: true),
            _ => Escape(line.Text, discord),
        };
        return prefix + body;
    }
}
