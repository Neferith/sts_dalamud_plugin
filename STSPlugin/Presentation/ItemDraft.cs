using Sts.Domain.Character;

namespace STSPlugin.Presentation;

/// <summary>Saisie d'un nouvel objet d'inventaire.</summary>
public sealed class ItemDraft
{
    /// <summary>Type de l'objet.</summary>
    public ItemCategory Category { get; set; } = ItemCategory.Item;

    /// <summary>Nom.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Compétence d'arme choisie, ou null.</summary>
    public string? WeaponAbilityId { get; set; }

    /// <summary>Indique que l'objet peut être ajouté.</summary>
    public bool CanAdd => !string.IsNullOrWhiteSpace(Name);

    /// <summary>Compétence réellement liée : aucune pour un objet.</summary>
    public string? LinkedAbilityId => Category == ItemCategory.Weapon ? WeaponAbilityId : null;
}
