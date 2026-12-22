using System.Text;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Rendu partagé des formats « Markdown like » (Markdown et Discord, lot 7.1) :
/// échappement et rendu des lignes préparées. Discord diffère par les crochets
/// (non échappés) et l'insertion d'U+200B après chaque « @ ».
/// </summary>
internal static class MarkdownRender
{
    /// <summary>
    /// Échappe un texte pour Markdown/Discord : \ ` _ &lt; &gt; ~ | et [ ] (sauf Discord),
    /// étoiles gardées si leur nombre est pair sinon échappées, U+200B après chaque @
    /// (Discord uniquement). <paramref name="protectLineStart"/> empêche une ligne sans
    /// locuteur de devenir un titre, une liste ou une citation (#, -, +, « 1. » en tête ;
    /// « &gt; » est déjà échappé).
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

        // « * » suivi d'une espace (liste) : protéger seulement si les étoiles sont
        // gardées (nombre pair) — sinon la première est déjà échappée.
        if (text.Length > 1 && text[0] == '*' && text[1] == ' ' && !escapeStars)
            return "\\*" + escaped[1..];

        // « 1. » ou « 1) » en tête : échapper le point ou la parenthèse. Les chiffres
        // ne sont pas échappés, les positions correspondent entre texte et échappé.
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

        // « > » n'est une citation qu'EN DÉBUT DE LIGNE : pour les jets, il passe
        // DEVANT le préfixe Journal (« > [20:48] [Dé] … »), en Markdown comme en Discord.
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
            PreparedLineKind.Emote => $"**{Escape(line.DisplayName!, discord)}**{EmoteText(line.Text, discord)}",
            PreparedLineKind.StandardEmote => $"_{Escape(line.Text, discord)}_",
            PreparedLineKind.Plain => Escape(line.Text, discord, protectLineStart: true),
            _ => Escape(line.Text, discord),
        };
        return prefix + body;
    }

    /// <summary>Texte d'emote : une espace sépare le nom du texte si le texte n'en commence pas par une.</summary>
    private static string EmoteText(string text, bool discord)
        => text.StartsWith(' ') ? Escape(text, discord) : " " + Escape(text, discord);
}
