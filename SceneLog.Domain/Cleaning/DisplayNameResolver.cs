using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Résolution du nom affiché d'un locuteur.</summary>
public static class DisplayNameResolver
{
    /// <summary>
    /// Nom affiché : alias s'il existe pour <see cref="Speaker.Key"/>, sinon
    /// <see cref="Speaker.Name"/>, sinon chaîne vide si le locuteur est null.
    /// </summary>
    public static string Resolve(Scene scene, Speaker? speaker)
    {
        if (speaker is null)
            return string.Empty;

        if (scene.Aliases.TryGetValue(speaker.Key, out var alias))
            return alias;

        return speaker.Name;
    }
}
