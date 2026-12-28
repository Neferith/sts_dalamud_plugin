using Sts.Domain.DataSource;

namespace Sts.Admin.Models;

/// <summary>Types d'action et caractéristiques, pour décrire une action ou les jets visés par un trait.</summary>
/// <param name="Types">Types d'action.</param>
/// <param name="Characteristics">Caractéristiques.</param>
public sealed record RollDefinitions(
    IReadOnlyList<ActionTypeData> Types,
    IReadOnlyList<CharacteristicData> Characteristics)
{
    /// <summary>Aucune définition, avant le chargement.</summary>
    public static RollDefinitions Empty { get; } = new([], []);

    /// <summary>Cherche un type d'action.</summary>
    /// <param name="typeId">Identifiant du type.</param>
    /// <returns>Le type, ou null.</returns>
    public ActionTypeData? FindType(string? typeId) => Types.FirstOrDefault(type => type.Id == typeId);

    /// <summary>Rend les caractéristiques à proposer.</summary>
    /// <param name="typeId">Type choisi, ou null pour une condition qui les accepte tous.</param>
    /// <returns>Celles du type, ou toutes sans type.</returns>
    public IReadOnlyList<CharacteristicData> CharacteristicsOf(string? typeId)
        => typeId is null
            ? Characteristics
            : (FindType(typeId)?.Characteristics ?? [])
                .Select(used => FindCharacteristic(used.Id))
                .OfType<CharacteristicData>()
                .ToList();

    /// <summary>Rend le nom de la valeur par défaut d'une caractéristique pour un type.</summary>
    /// <param name="typeId">Type choisi.</param>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <returns>Le nom, ou null si la valeur est à demander.</returns>
    public string? DefaultNameOf(string? typeId, string characteristicId)
        => FindType(typeId)?.Characteristics.Find(used => used.Id == characteristicId)?.DefaultValue is { } valueId
            ? ValueName(characteristicId, valueId)
            : null;

    /// <summary>Rend les caractéristiques à proposer pour choisir les jets d'un effet : celles du type, et celles de l'event.</summary>
    /// <param name="typeId">Type choisi, ou null pour tous.</param>
    /// <returns>Les caractéristiques, celles de l'event à la fin.</returns>
    public IReadOnlyList<CharacteristicData> CriteriaOf(string? typeId)
        => [.. CharacteristicsOf(typeId).Where(item => !item.PerEvent), .. Characteristics.Where(item => item.PerEvent)];

    /// <summary>Change le type, et retire les valeurs que le nouveau n'a pas.</summary>
    /// <param name="criteria">Description à modifier.</param>
    /// <param name="typeId">Nouveau type. Vide pour aucun.</param>
    public void ChangeType(ActionDetailsData criteria, string? typeId)
    {
        criteria.Type = string.IsNullOrEmpty(typeId) ? null : typeId;
        var known = CriteriaOf(criteria.Type).Select(item => item.Id).ToHashSet();
        criteria.Values = (criteria.Values ?? [])
            .Where(value => known.Contains(value.Key))
            .ToDictionary(value => value.Key, value => value.Value);
    }

    /// <summary>Choisit la valeur d'une caractéristique.</summary>
    /// <param name="criteria">Description à modifier.</param>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur. Vide pour ne rien préciser.</param>
    public static void SetValue(ActionDetailsData criteria, string characteristicId, string? valueId)
    {
        criteria.Values ??= [];
        if (string.IsNullOrEmpty(valueId)) criteria.Values.Remove(characteristicId);
        else criteria.Values[characteristicId] = valueId;
    }

    /// <summary>Décrit une action ou une condition.</summary>
    /// <param name="criteria">Description à lire.</param>
    /// <returns>Le type puis les valeurs (ex : « Attaque · Mêlée »).</returns>
    public string Describe(ActionDetailsData criteria)
    {
        var parts = (criteria.Values ?? []).Select(value => ValueName(value.Key, value.Value)).ToList();
        if (criteria.Type is not null) parts.Insert(0, FindType(criteria.Type)?.Name ?? criteria.Type);
        return parts.Count == 0 ? "n'importe quelle action" : string.Join(" · ", parts);
    }

    /// <summary>Décrit les jets touchés par un effet de trait.</summary>
    /// <param name="effect">Effet à lire.</param>
    /// <returns>Les jets visés, puis l'exception s'il y en a une.</returns>
    public string DescribeTarget(TraitEffectData effect)
    {
        if (effect is { When: null, Unless: null, Context: not null }) return $"ancien contexte « {effect.Context} »";

        var target = effect.When is null ? "tous les jets" : Describe(effect.When);
        return effect.Unless is null ? target : $"{target}, sauf {Describe(effect.Unless)}";
    }

    private CharacteristicData? FindCharacteristic(string id) => Characteristics.FirstOrDefault(item => item.Id == id);

    private string ValueName(string characteristicId, string valueId)
        => FindCharacteristic(characteristicId)?.Values.Find(value => value.Id == valueId)?.Name ?? valueId;
}
