using System.Text.Json.Serialization;

namespace SceneLog.Domain.Models;

/// <summary>
/// Personne ayant parlé dans une scène. La <see cref="Key"/> vaut « Nom@Monde »,
/// ou « Nom » si le monde est inconnu.
/// </summary>
/// <param name="Name">Nom du personnage.</param>
/// <param name="World">Monde du personnage, null s'il est inconnu.</param>
public sealed record Speaker(string Name, string? World)
{
    /// <summary>Clé unique du locuteur : « Nom@Monde », ou « Nom » si le monde est inconnu.
    /// Recalculée à la lecture : jamais écrite dans le JSON.</summary>
    [JsonIgnore]
    public string Key => World is null ? Name : $"{Name}@{World}";
}
