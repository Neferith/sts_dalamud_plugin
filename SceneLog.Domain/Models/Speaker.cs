using System.Text.Json.Serialization;

namespace SceneLog.Domain.Models;

/// <summary>
/// Personne ayant parlé dans une scène. Sa <see cref="Key"/> vaut « Nom@Monde »,
/// ou « Nom » si le monde est inconnu.
/// </summary>
/// <param name="Name">Nom du personnage.</param>
/// <param name="World">Monde du personnage, null s'il est inconnu.</param>
public sealed record Speaker(string Name, string? World)
{
    /// <summary>Clé « Nom@Monde » ou « Nom » si le monde est inconnu, jamais écrite dans le JSON.</summary>
    [JsonIgnore]
    public string Key => World is null ? Name : $"{Name}@{World}";

    /// <summary>
    /// Compare les personnes pour le choix des participants : même nom, et même monde
    /// sauf si l'un est inconnu. Ne modifie ni <see cref="Key"/> ni l'égalité du record.
    /// </summary>
    /// <param name="other">Autre personne, null = pas de correspondance.</param>
    public bool Matches(Speaker? other)
    {
        if (other is null)
            return false;
        if (!string.Equals(Name, other.Name, StringComparison.Ordinal))
            return false;
        return World is null || other.World is null
            || string.Equals(World, other.World, StringComparison.Ordinal);
    }
}
