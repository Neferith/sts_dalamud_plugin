using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Ligne résolue par la règle de texte partagée (lot 8.3) : classification, nom
/// affiché et texte prêt à composer — AVANT l'échappement propre à chaque format
/// et AVANT la mise en forme de la fenêtre de lecture.
/// </summary>
/// <param name="Kind">Sorte de ligne.</param>
/// <param name="DisplayName">Nom affiché (alias compris), null = pas de nom séparé.</param>
/// <param name="Text">Texte prêt à composer (retours à la ligne → espaces, alias remplacés, préfixe « Nom — » plié le cas échéant).</param>
public sealed record ResolvedLineText(PreparedLineKind Kind, string? DisplayName, string Text);

/// <summary>
/// Règle de texte d'une ligne, PARTAGÉE par l'export (<see cref="ExportPreparer"/>)
/// et la fenêtre de lecture (lot 8.3) — extraite d'ExportPreparer sans la recopier :
/// une seule implémentation, les exports ne changent pas. Classification des lignes,
/// retours à la ligne convertis en espaces, préfixe « DisplayName — » des lignes
/// « Vous… » (testé sur le texte d'ORIGINE, avant l'alias), remplacement des alias
/// via <see cref="AliasReplacer"/>, nom affiché (alias compris).
/// </summary>
public static class LineTextPreparer
{
    /// <summary>
    /// Classe une ligne : jet /random ou jet sans locuteur → <see cref="PreparedLineKind.Random"/>,
    /// jet STS → <see cref="PreparedLineKind.Roll"/>, émote standard →
    /// <see cref="PreparedLineKind.StandardEmote"/>, locuteur null →
    /// <see cref="PreparedLineKind.Plain"/>, émote personnalisée →
    /// <see cref="PreparedLineKind.Emote"/>, sinon parole → <see cref="PreparedLineKind.Speech"/>.
    /// </summary>
    public static PreparedLineKind Classify(SceneChannel channel, Speaker? speaker, bool isRoll)
    {
        if (isRoll)
        {
            if (channel == SceneChannel.Random)
                return PreparedLineKind.Random;
            // Jet sans locuteur : pas de nom vide.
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
    /// Résout le nom affiché et le texte d'une ligne. ORDRE (inchangé depuis le
    /// lot 7.1 ) : tester la présence du nom sur le texte D'ORIGINE, remplacer les
    /// alias dans le texte, PUIS ajouter le préfixe « Nom — » (un alias contenant le
    /// nom d'un autre ne doit pas être remplacé à nouveau). Rien à préfixer si le
    /// locuteur est null.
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

    /// <summary>
    /// Séparateur entre le nom et le texte d'une emote : chaîne vide si le texte
    /// commence déjà par une espace (TextSanitizer la retire à la capture), une
    /// espace sinon. Chaque format ajoute ensuite son texte, échappé à sa façon.
    /// </summary>
    public static string EmoteSeparator(string text)
        => text.StartsWith(' ') ? "" : " ";
}
