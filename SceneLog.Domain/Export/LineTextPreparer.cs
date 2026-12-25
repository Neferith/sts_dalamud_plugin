using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Ligne résolue avant l'échappement et la mise en forme propres à chaque consommateur.
/// Contient la classification, le nom affiché et le texte prêt à composer.
/// </summary>
/// <param name="Kind">Sorte de ligne.</param>
/// <param name="DisplayName">Nom affiché (alias compris), null = pas de nom séparé.</param>
/// <param name="Text">Texte prêt à composer (retours à la ligne → espaces, alias remplacés, préfixe « Nom — » plié le cas échéant).</param>
public sealed record ResolvedLineText(PreparedLineKind Kind, string? DisplayName, string Text);

/// <summary>
/// Règle de texte partagée par l'export et la fenêtre de lecture. Classifie les lignes,
/// convertit les retours à la ligne, remplace les alias et plie le préfixe « Nom — » des
/// lignes « Vous… » en le testant sur le texte d'origine.
/// </summary>
public static class LineTextPreparer
{
    /// <summary>Classe une ligne selon le canal, le locuteur et le type de jet.</summary>
    public static PreparedLineKind Classify(SceneChannel channel, Speaker? speaker, bool isRoll)
    {
        if (isRoll)
        {
            if (channel == SceneChannel.Random)
                return PreparedLineKind.Random;
            // Pas de nom vide pour un jet sans locuteur.
            return speaker is null ? PreparedLineKind.Random : PreparedLineKind.Roll;
        }
        if (channel == SceneChannel.StandardEmote)
            return PreparedLineKind.StandardEmote;
        if (speaker is null)
            return PreparedLineKind.Plain;
        if (channel == SceneChannel.Emote)
            return PreparedLineKind.Emote;
        return PreparedLineKind.Speech;
    }

    /// <summary>
    /// Résout le nom affiché et le texte d'une ligne. Teste le nom sur le texte d'origine,
    /// remplace les alias, puis ajoute le préfixe « Nom — » pour éviter un second
    /// remplacement dans un alias.
    /// </summary>
    public static ResolvedLineText Resolve(
        Scene scene,
        SceneChannel channel,
        Speaker? speaker,
        string text,
        bool isRoll,
        AliasReplacer replacer,
        bool includeWorld)
    {
        var kind = Classify(channel, speaker, isRoll);
        var resolved = text.Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
        string? displayName;

        if (kind is PreparedLineKind.StandardEmote or PreparedLineKind.Random)
        {
            displayName = null;
            var needsPrefix = speaker is not null
                && !resolved.Contains(speaker.Name, StringComparison.Ordinal);
            resolved = replacer.Apply(resolved, speaker);
            if (needsPrefix)
                resolved = $"{ResolveDisplayName(scene, speaker, includeWorld)} — {resolved}";
        }
        else
        {
            displayName = ResolveDisplayName(scene, speaker, includeWorld);
            resolved = replacer.Apply(resolved, speaker);
        }

        return new ResolvedLineText(kind, displayName, resolved);
    }

    /// <summary>Nom affiché : alias s'il existe, sinon « Nom@Monde » si l'option le demande, sinon « Nom ».</summary>
    public static string? ResolveDisplayName(Scene scene, Speaker? speaker, bool includeWorld)
    {
        if (speaker is null)
            return null;
        if (scene.Aliases.TryGetValue(speaker.Key, out var alias))
            return alias;
        if (includeWorld && speaker.World is not null)
            return $"{speaker.Name}@{speaker.World}";
        return speaker.Name;
    }

    /// <summary>Sépare le nom et le texte d'une emote par un espace si le texte n'en commence pas déjà par un.</summary>
    public static string EmoteSeparator(string text)
        => text.StartsWith(' ') ? "" : " ";
}
