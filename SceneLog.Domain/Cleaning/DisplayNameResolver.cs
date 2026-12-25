using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Résolution du nom affiché d'un locuteur.</summary>
public static class DisplayNameResolver
{
    /// <summary>Nom affiché : alias par clé, sinon nom du locuteur, sinon chaîne vide.</summary>
    public static string Resolve(Scene scene, Speaker? speaker)
    {
        if (speaker is null)
            return string.Empty;

        if (scene.Aliases.TryGetValue(speaker.Key, out var alias))
            return alias;

        return speaker.Name;
    }
}
