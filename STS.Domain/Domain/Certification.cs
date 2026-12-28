using System;

namespace Sts.Domain;

/// <summary>
/// Certification accordée par un officier à un personnage.
/// Peut donner un passif (trait d'origine ou connaissance) et/ou accorder
/// des points gratuits sur une arme.
/// </summary>
public class Certification
{
    /// <summary>Identifiant unique de cette certification (guid).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Nom affiché (ex : "Machiniste — Arme à feu", "Enfant des bois").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Identifiant du passif donné : trait d'origine ou connaissance. Null si elle n'en donne pas.
    /// Le nom date de la 25.5, qui enregistre les mêmes fiches.
    /// </summary>
    public string? LinkedOriginTraitId { get; set; } = null;

    /// <summary>
    /// Identifiant de la compétence d'arme sur laquelle cette certification
    /// accorde des points gratuits.
    /// Null si cette certification ne concerne pas une arme.
    /// </summary>
    public string? LinkedAbilityId { get; set; } = null;

    /// <summary>
    /// Nombre de points gratuits accordés sur la compétence liée.
    /// 0 si cette certification ne concerne pas une arme.
    /// </summary>
    public int FreePoints { get; set; } = 0;

    /// <summary>Compose le nom d'une connaissance certifiée.</summary>
    /// <param name="topic">Nom du sujet.</param>
    /// <param name="detail">Sous-sujet auquel elle se limite, ou null.</param>
    /// <returns>« Histoire » ou « Histoire (Eorzea) ».</returns>
    public static string KnowledgeName(string topic, string? detail)
        => string.IsNullOrWhiteSpace(detail) ? topic : $"{topic} ({detail.Trim()})";
}
