using SceneLog.Domain.Models;
using System.Linq;

namespace SceneLog.Windows;

/// <summary>Nom, présence d'homonyme et monde affichés pour une personne.</summary>
public sealed record PersonNameInfo(string Name, bool HasHomonym, string? World);

/// <summary>Construit l'étiquette avec le vrai nom et le monde pour distinguer les homonymes.</summary>
public static class PersonNameLabel
{
    /// <summary>Retourne le vrai nom et détecte les homonymes dans la scène.</summary>
    public static PersonNameInfo Info(Scene scene, Speaker speaker)
    {
        var hasHomonym = scene.Speakers.Any(o => o.Key != speaker.Key && o.Name == speaker.Name);
        return new PersonNameInfo(speaker.Name, hasHomonym, speaker.World);
    }
}
