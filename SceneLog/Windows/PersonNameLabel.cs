using SceneLog.Domain.Models;
using System.Linq;

namespace SceneLog.Windows;

/// <summary>Étiquette « à qui est l'alias » du panneau de lecture (retouche 8.3).</summary>
/// <param name="Name">Le VRAI nom (jamais l'alias).</param>
/// <param name="HasHomonym">Indique qu'un homonyme (même nom, autre clé) existe dans la scène.</param>
/// <param name="World">Monde de la personne, null s'il est inconnu.</param>
public sealed record PersonNameInfo(string Name, bool HasHomonym, string? World);

/// <summary>
/// Étiquette des personnes du panneau d'options (retouche 8.3) : toujours le VRAI nom ;
/// le monde sert à distinguer les homonymes (affiché en #B9B9C2 dans la fenêtre).
/// Logique pure, testable sans ImGui.
/// </summary>
public static class PersonNameLabel
{
    /// <summary>Infos d'étiquette d'une personne : vrai nom + détection d'homonyme dans la scène.</summary>
    public static PersonNameInfo Info(Scene scene, Speaker speaker)
    {
        var hasHomonym = scene.Speakers.Any(o => o.Key != speaker.Key && o.Name == speaker.Name);
        return new PersonNameInfo(speaker.Name, hasHomonym, speaker.World);
    }
}
