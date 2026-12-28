using System;
using System.Text.Json.Serialization;

namespace Sts.Domain.Character;

/// <summary>Catégorie d'un objet d'inventaire.</summary>
public enum ItemCategory
{
    /// <summary>Arme — peut être équipée, liée à une compétence d'arme.</summary>
    Weapon,
    /// <summary>Objet divers — purement descriptif.</summary>
    Item,
}

/// <summary>
/// Objet dans l'inventaire d'un personnage.
/// Créé librement par le joueur, stocké sur le personnage.
/// </summary>
public class CharacterItem
{
    /// <summary>Identifiant unique (guid).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Nom de l'objet.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description libre (RP, apparence, provenance...).</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Plus grande quantité d'un objet compté.</summary>
    public const int MaxQuantity = 999;

    /// <summary>
    /// Nombre d'exemplaires restants. Null pour un objet qui ne se compte pas, ou si la version qui envoie la fiche
    /// ne connaît pas ce champ : voir <see cref="CharacterMerge"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Quantity { get; set; } = null;

    /// <summary>Indique un objet dont on compte les exemplaires. Une arme, jamais.</summary>
    [JsonIgnore]
    public bool IsCounted => Category == ItemCategory.Item && Quantity is not null;

    /// <summary>Nom suivi de la quantité : « Potion de soin ×3 ».</summary>
    [JsonIgnore]
    public string NameWithQuantity => IsCounted ? FormattableString.Invariant($"{Name} ×{Quantity}") : Name;

    /// <summary>Ajoute ou retire des exemplaires, de 0 à <see cref="MaxQuantity"/>. Un objet non compté part de 1.</summary>
    /// <param name="delta">Exemplaires ajoutés, ou retirés si le nombre est négatif. 0 commence seulement à compter.</param>
    public void ChangeQuantity(int delta) => Quantity = Math.Clamp((Quantity ?? 1) + delta, 0, MaxQuantity);

    /// <summary>Catégorie de l'objet.</summary>
    public ItemCategory Category { get; set; } = ItemCategory.Item;

    /// <summary>
    /// Identifiant de la compétence d'arme liée.
    /// Null si l'objet n'est pas une arme ou si aucune compétence n'est associée.
    /// Si le personnage n'a pas cette compétence (niveau 0), le palier d'attaque passe à 8.
    /// </summary>
    public string? LinkedAbilityId { get; set; } = null;

    /// <summary>
    /// Indique si l'arme est actuellement équipée dans un slot (main ou secondaire).
    /// Sans effet pour les objets de catégorie Item.
    /// </summary>
    public bool IsEquipped { get; set; } = false;

    /// <summary>
    /// Identifiant d'icône FFXIV.
    /// Arme par défaut : 20034 (pistolet). Objet par défaut : 21001.
    /// </summary>
    public uint IconId { get; set; } = 21001;

    /// <summary>Ordre d'affichage dans la grille. Modifiable par drag &amp; drop.</summary>
    public int SortIndex { get; set; } = 0;
}
