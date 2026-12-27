using System.Collections.Generic;
using System.Linq;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;

namespace Sts.Domain;

/// <summary>Valeur possible d'une caractéristique (ex : « Mêlée »).</summary>
/// <param name="Id">Identifiant, inchangé si la valeur est renommée.</param>
/// <param name="Name">Nom affiché.</param>
public sealed record CharacteristicValue(string Id, string Name);

/// <summary>Caractéristique d'un jet et ses valeurs possibles (ex : « Type d'attaque »).</summary>
/// <param name="Id">Identifiant, inchangé si la caractéristique est renommée.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Values">Valeurs possibles.</param>
public sealed record ActionCharacteristic(string Id, string Name, IReadOnlyList<CharacteristicValue> Values);

/// <summary>Caractéristique utilisée par un type d'action.</summary>
/// <param name="CharacteristicId">Identifiant de la caractéristique.</param>
/// <param name="DefaultValueId">Valeur prise quand l'action n'en précise pas, ou null s'il faut la demander.</param>
public sealed record ActionTypeCharacteristic(string CharacteristicId, string? DefaultValueId = null);

/// <summary>Type d'action (ex : « Attaque »).</summary>
/// <param name="Id">Identifiant, inchangé si le type est renommé.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Characteristics">Caractéristiques qui décrivent ses jets.</param>
/// <param name="Requirements">Prérequis matériels de toutes ses actions.</param>
public sealed record ActionType(
    string Id,
    string Name,
    IReadOnlyList<ActionTypeCharacteristic> Characteristics,
    IReadOnlyList<ActionRequirementType> Requirements);

/// <summary>
/// Types d'action et caractéristiques déclarés dans l'admin. Le code n'en connaît aucun :
/// il compare des identifiants.
/// </summary>
/// <param name="Characteristics">Toutes les caractéristiques.</param>
/// <param name="Types">Tous les types d'action.</param>
public sealed record ActionCatalog(
    IReadOnlyList<ActionCharacteristic> Characteristics,
    IReadOnlyList<ActionType> Types)
{
    /// <summary>Lit les types et les caractéristiques déclarés dans les données.</summary>
    /// <param name="data">Données de référence.</param>
    /// <returns>Le catalogue.</returns>
    public static ActionCatalog From(DataModel data)
        => new(
            data.Characteristics
                .Select(item => new ActionCharacteristic(
                    item.Id,
                    item.Name,
                    item.Values.Select(value => new CharacteristicValue(value.Id, value.Name)).ToList()))
                .ToList(),
            data.ActionTypes
                .Select(type => new ActionType(
                    type.Id,
                    type.Name,
                    type.Characteristics
                        .Select(used => new ActionTypeCharacteristic(used.Id, used.DefaultValue)).ToList(),
                    type.Requirements.Select(ActionDetailsReader.ReadRequirement).ToList()))
                .ToList());

    /// <summary>Cherche un type d'action.</summary>
    /// <param name="typeId">Identifiant du type.</param>
    /// <returns>Le type, ou null s'il n'existe pas.</returns>
    public ActionType? FindType(string? typeId)
        => Types.FirstOrDefault(type => type.Id == typeId);

    /// <summary>Ajoute à un jet les valeurs par défaut de son type.</summary>
    /// <param name="details">Jet à compléter.</param>
    /// <returns>Le jet, où il ne manque que les valeurs à demander.</returns>
    public ActionDetails Complete(ActionDetails details)
    {
        var values = new Dictionary<string, string>(details.Values);
        foreach (var used in FindType(details.TypeId)?.Characteristics ?? [])
            if (used.DefaultValueId is not null)
                values.TryAdd(used.CharacteristicId, used.DefaultValueId);

        return details with { Values = values };
    }

    /// <summary>Contrôle les précisions d'une action ou une condition d'effet, telles qu'écrites dans les données.</summary>
    /// <param name="details">Précisions ou condition à contrôler.</param>
    /// <returns>Le premier problème trouvé, ou null.</returns>
    public string? FindProblem(ActionDetailsData details)
        => details.UnknownFields is { Count: > 0 } unknown
            ? $"champ inconnu « {unknown.Keys.First()} »"
            : FindProblem(details.Type, details.Values ?? []);

    /// <summary>Contrôle qu'un jet ou une condition n'utilise que ce qui est déclaré.</summary>
    /// <param name="typeId">Type visé, ou null pour une condition qui les accepte tous.</param>
    /// <param name="values">Identifiant de la valeur, par identifiant de caractéristique.</param>
    /// <returns>Le premier problème trouvé, ou null.</returns>
    public string? FindProblem(string? typeId, IReadOnlyDictionary<string, string> values)
    {
        var type = FindType(typeId);
        if (typeId is not null && type is null) return $"type inconnu « {typeId} »";

        foreach (var (characteristicId, valueId) in values)
        {
            var characteristic = Characteristics.FirstOrDefault(known => known.Id == characteristicId);
            if (characteristic is null)
                return $"caractéristique inconnue « {characteristicId} »";
            if (type is not null && type.Characteristics.All(used => used.CharacteristicId != characteristicId))
                return $"« {type.Name} » n'a pas de caractéristique « {characteristic.Name} »";
            if (characteristic.Values.All(value => value.Id != valueId))
                return $"« {characteristic.Name} » n'a pas de valeur « {valueId} »";
        }

        return null;
    }
}
