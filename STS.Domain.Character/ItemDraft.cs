using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Sts.Domain.DataSource;

namespace Sts.Domain.Character;

/// <summary>Ce que donne un objet sur les jets, au choix du joueur.</summary>
public enum ItemEffectKind
{
    /// <summary>Rien.</summary>
    None,

    /// <summary>Des réussites en plus, ou en moins.</summary>
    Successes,

    /// <summary>L'avantage.</summary>
    Advantage,

    /// <summary>Un reroll par event.</summary>
    Reroll,
}

/// <summary>Saisie d'un objet, nouveau ou à modifier. Le plugin et le site suivent les mêmes règles.</summary>
public sealed class ItemDraft
{
    /// <summary>Plus grand nombre de réussites que donne ou retire un objet.</summary>
    public const int MaxSuccesses = 3;

    private const string AnyValueLabel = "Peu importe";
    private const string AllRollsLabel = "Tous les jets";

    private readonly string _id = Guid.NewGuid().ToString();
    private readonly Dictionary<string, string> _values = [];

    /// <summary>Effets de l'objet que ce formulaire ne sait pas montrer. Gardés tant que le joueur n'en choisit pas un autre.</summary>
    private readonly List<TraitEffectData>? _otherEffects;

    private int _count = 1;
    private int _successes = 1;

    /// <summary>Prépare un nouvel objet.</summary>
    /// <param name="category">Arme ou objet.</param>
    public ItemDraft(ItemCategory category)
    {
        Category = category;
        IsNew = true;
    }

    /// <summary>Prépare la modification d'un objet, qui n'est pas touché.</summary>
    /// <param name="item">Objet de la fiche.</param>
    public ItemDraft(CharacterItem item)
    {
        _id = item.Id;
        Category = item.Category;
        Name = item.Name;
        Description = item.Description;
        WeaponAbilityId = item.LinkedAbilityId;
        IsCounted = item.IsCounted;
        Count = item.Quantity ?? 1;
        if (item.Effects is not { Count: > 0 } effects) return;

        LoadEffect(effects[0]);
        if (!IsSame(effects, CreateEffects()))
        {
            _otherEffects = effects;
            SelectType(null);
            EffectKind = null;
        }
    }

    /// <summary>Indique un nouvel objet.</summary>
    public bool IsNew { get; }

    /// <summary>Arme ou objet. Ne change pas une fois la saisie commencée.</summary>
    public ItemCategory Category { get; }

    /// <summary>Nom.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Compétence d'arme liée, ou null.</summary>
    public string? WeaponAbilityId { get; set; }

    /// <summary>Indique qu'on compte les exemplaires. Sans effet sur une arme.</summary>
    public bool IsCounted { get; set; }

    /// <summary>Nombre d'exemplaires, de 0 à <see cref="CharacterItem.MaxQuantity"/>.</summary>
    public int Count { get => _count; set => _count = Math.Clamp(value, 0, CharacterItem.MaxQuantity); }

    /// <summary>Indique que l'objet peut avoir un effet : compté, il n'agit pas tout seul.</summary>
    public bool CanHaveEffect => Category == ItemCategory.Weapon || !IsCounted;

    /// <summary>Ce que donne l'objet, ou null si son effet vient d'une autre version et reste tel quel.</summary>
    public ItemEffectKind? EffectKind { get; set; } = ItemEffectKind.None;

    /// <summary>Indique qu'il reste à choisir les jets visés.</summary>
    public bool HasTarget => CanHaveEffect && EffectKind is not (null or ItemEffectKind.None);

    /// <summary>Réussites données, ou retirées si le nombre est négatif. Jamais 0 : il est sauté.</summary>
    public int Successes
    {
        get => _successes;
        set => _successes = value == 0 ? -Math.Sign(_successes) : Math.Clamp(value, -MaxSuccesses, MaxSuccesses);
    }

    /// <summary>Type d'action visé, ou null pour tous les jets.</summary>
    public string? TypeId { get; private set; }

    /// <summary>Indique que l'objet peut être enregistré.</summary>
    public bool CanSave => !string.IsNullOrWhiteSpace(Name);

    /// <summary>Choisit le type d'action visé. Un autre type repart sans valeur.</summary>
    /// <param name="typeId">Identifiant du type, ou null pour tous les jets.</param>
    public void SelectType(string? typeId)
    {
        if (TypeId == typeId) return;

        TypeId = typeId;
        _values.Clear();
    }

    /// <summary>Choisit la valeur d'une caractéristique.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur, ou <see cref="ActionField.Unset"/> pour toutes.</param>
    public void SelectValue(string characteristicId, string valueId)
    {
        if (valueId == ActionField.Unset) _values.Remove(characteristicId);
        else _values[characteristicId] = valueId;
    }

    /// <summary>Donne les types d'action à proposer, « Tous les jets » en premier.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Identifiant et nom de chaque choix.</returns>
    public static IReadOnlyList<(string? Id, string Name)> Types(ActionCatalog catalog)
        => [(null, AllRollsLabel), .. catalog.Types.Select(type => ((string?)type.Id, type.Name))];

    /// <summary>Nomme le type choisi.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Son nom, ou son identifiant s'il n'existe plus.</returns>
    public string TypeName(ActionCatalog catalog)
        => TypeId is null ? AllRollsLabel : catalog.FindType(TypeId)?.Name ?? TypeId;

    /// <summary>Donne les précisions possibles pour le type choisi.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Un champ par caractéristique, avec « Peu importe ».</returns>
    public IReadOnlyList<ActionField> Fields(ActionCatalog catalog)
        => (catalog.FindType(TypeId)?.Characteristics ?? [])
            .Select(used => catalog.FindCharacteristic(used.CharacteristicId))
            .OfType<ActionCharacteristic>()
            .Select(item => ActionField.Create(item, _values.GetValueOrDefault(item.Id), AnyValueLabel))
            .ToList();

    /// <summary>Résume l'effet choisi.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Ce qu'il donne et sur quels jets, ou null sans effet.</returns>
    public string? DescribeEffect(ActionCatalog catalog)
        => CreateEffects() is { } effects
            ? string.Join(", ", effects.Select(effect => ItemEffects.Describe(effect, catalog)))
            : null;

    /// <summary>Crée l'objet saisi.</summary>
    /// <returns>Un nouvel objet, à passer à <see cref="CharacterInventory.SaveItem"/>.</returns>
    public CharacterItem Create() => new()
    {
        Id = _id,
        Name = Name.Trim(),
        Description = Description.Trim(),
        Category = Category,
        LinkedAbilityId = Category == ItemCategory.Weapon ? WeaponAbilityId : null,
        Quantity = Category == ItemCategory.Item && IsCounted ? Count : null,
        Effects = CreateEffects(),
    };

    private List<TraitEffectData>? CreateEffects()
    {
        if (!CanHaveEffect || EffectKind == ItemEffectKind.None) return null;
        if (EffectKind is null) return _otherEffects;

        var effect = EffectKind switch
        {
            ItemEffectKind.Successes => new TraitEffectData { Type = nameof(TraitEffectType.Successes), Value = Successes },
            ItemEffectKind.Reroll => new TraitEffectData { Type = nameof(TraitEffectType.Rerolls), Value = 1 },
            _ => new TraitEffectData { Type = nameof(TraitEffectType.RollMode), ForcedMode = nameof(RollMode.Avantage) },
        };
        if (TypeId is not null)
            effect.When = new ActionDetailsData
            {
                Type = TypeId,
                Values = _values.Count == 0 ? null : new Dictionary<string, string>(_values),
            };
        return [effect];
    }

    private void LoadEffect(TraitEffectData effect)
    {
        EffectKind = effect.Type switch
        {
            nameof(TraitEffectType.Successes) => ItemEffectKind.Successes,
            nameof(TraitEffectType.Rerolls) => ItemEffectKind.Reroll,
            _ => ItemEffectKind.Advantage,
        };
        if (EffectKind == ItemEffectKind.Successes) Successes = effect.Value;
        SelectType(effect.When?.Type);
        foreach (var (characteristicId, valueId) in effect.When?.Values ?? [])
            SelectValue(characteristicId, valueId);
    }

    private static bool IsSame(List<TraitEffectData> stored, List<TraitEffectData>? written)
        => JsonSerializer.Serialize(stored) == JsonSerializer.Serialize(written);
}
