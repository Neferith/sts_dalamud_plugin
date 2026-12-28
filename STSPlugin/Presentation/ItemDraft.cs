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

    /// <summary>Indique qu'on compte les exemplaires de l'objet.</summary>
    public bool IsCounted { get; set; }

    /// <summary>Nombre d'exemplaires saisi.</summary>
    public int Count { get; set; } = 1;

    /// <summary>Quantité réellement enregistrée : aucune pour une arme ou un objet unique.</summary>
    public int? Quantity => IsCounted && Category == ItemCategory.Item ? Count : null;

    /// <summary>Indique que l'objet peut être ajouté.</summary>
    public bool CanAdd => !string.IsNullOrWhiteSpace(Name);

    /// <summary>Compétence réellement liée : aucune pour un objet.</summary>
    public string? LinkedAbilityId => Category == ItemCategory.Weapon ? WeaponAbilityId : null;
}
