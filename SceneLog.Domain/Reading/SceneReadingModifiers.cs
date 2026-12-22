using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Modificateurs purs des métadonnées de lecture d'une scène (lot 6.2). Ne touchent
/// qu'à Overrides, ExcludedSpeakers, ExcludedChannels, Aliases et Cleaning :
/// entries.jsonl n'est jamais modifié. Appliqués dans l'action d'un use case.
/// </summary>
public static class SceneReadingModifiers
{
    /// <summary>
    /// Garde-fou de scène active, à appeler SOUS le verrou de l'enregistreur : la scène
    /// a pu changer (autre scène, scène terminée) entre le choix du chemin et l'écriture.
    /// </summary>
    /// <exception cref="SceneRefusedException">Si la scène ne correspond plus ou est terminée.</exception>
    public static void EnsureActiveScene(Scene scene, Guid sceneId)
    {
        if (scene.Id != sceneId || scene.Status == SceneStatus.Finished)
            throw new SceneRefusedException(sceneId, "Cette scène a changé entre-temps : recharge la vue.");
    }

    /// <summary>Applique un choix manuel à TOUS les Ids (tous les SourceIds d'une ligne recollée).</summary>
    public static void SetOverride(Scene scene, IReadOnlyList<int> ids, EntryOverride choice)
    {
        foreach (var id in ids)
            scene.Overrides[id] = choice;
    }

    /// <summary>Retire les choix manuels (« revenir au choix automatique »).</summary>
    public static void RemoveOverrides(Scene scene, IReadOnlyList<int> ids)
    {
        foreach (var id in ids)
            scene.Overrides.Remove(id);
    }

    /// <summary>Exclut ou réintègre une personne à la lecture (clé = Speaker.Key).</summary>
    public static void SetExcludedSpeaker(Scene scene, string key, bool excluded)
    {
        if (excluded)
            scene.ExcludedSpeakers.Add(key);
        else
            scene.ExcludedSpeakers.Remove(key);
    }

    /// <summary>Définit un alias (clé = Speaker.Key). Vide ou blanc = alias retiré.</summary>
    public static void SetAlias(Scene scene, string key, string? alias)
    {
        if (string.IsNullOrWhiteSpace(alias))
            scene.Aliases.Remove(key);
        else
            scene.Aliases[key] = alias.Trim();
    }

    /// <summary>Masque ou réaffiche un canal à la lecture.</summary>
    public static void SetExcludedChannel(Scene scene, SceneChannel channel, bool excluded)
    {
        if (excluded)
            scene.ExcludedChannels.Add(channel);
        else
            scene.ExcludedChannels.Remove(channel);
    }

    /// <summary>Définit l'option « garder les jets » de la scène.</summary>
    public static void SetKeepRolls(Scene scene, bool keep) => scene.Cleaning.KeepRolls = keep;

    /// <summary>Définit l'option « masquer les messages entre parenthèses » de la scène.</summary>
    public static void SetCleanSimpleParentheses(Scene scene, bool clean) => scene.Cleaning.CleanSimpleParentheses = clean;
}
