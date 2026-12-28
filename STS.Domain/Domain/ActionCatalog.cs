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
/// <param name="PerEvent">Vrai si elle se choisit au début de l'event, pour tous ses jets (ex : « Milieu »).</param>
public sealed record ActionCharacteristic(
    string Id, string Name, IReadOnlyList<CharacteristicValue> Values, bool PerEvent = false);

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
    /// <summary>Caractéristiques à choisir au début de l'event.</summary>
    public IEnumerable<ActionCharacteristic> EventCharacteristics
        => Characteristics.Where(characteristic => characteristic.PerEvent);

    /// <summary>Lit les types et les caractéristiques déclarés dans les données.</summary>
    /// <param name="data">Données de référence.</param>
    /// <returns>Le catalogue.</returns>
    public static ActionCatalog From(DataModel data)
        => new(
            data.Characteristics
                .Select(item => new ActionCharacteristic(
                    item.Id,
                    item.Name,
                    item.Values.Select(value => new CharacteristicValue(value.Id, value.Name)).ToList(),
                    item.PerEvent))
                .ToList(),
            data.ActionTypes
                .Select(type => new ActionType(
                    type.Id,
                    type.Name,
                    type.Characteristics
                        .Select(used => new ActionTypeCharacteristic(used.Id, used.DefaultValue)).ToList(),
                    ActionDetailsReader.ReadRequirements(type.Requirements).ToList()))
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

    /// <summary>Donne les jets qu'une action peut décrire. S'il y en a plusieurs, le joueur doit choisir.</summary>
    /// <param name="action">Action à lancer.</param>
    /// <returns>Un élément par jet, où plus rien ne manque. Vide si l'action ne décrit aucun jet connu.</returns>
    public IReadOnlyList<ActionDetails> PossibleRolls(RollAction action)
        => action.ResolveDetails().SelectMany(details => Expand(Complete(details))).ToList();

    /// <summary>Précise le jet d'une action, sans la modifier.</summary>
    /// <param name="action">Action d'origine.</param>
    /// <param name="details">Jet choisi.</param>
    /// <returns>Une copie de l'action, avec ce jet et les prérequis de son type.</returns>
    public RollAction Specify(RollAction action, ActionDetails details)
        => new()
        {
            Id = action.Id,
            Name = action.Name,
            Contexts = action.Contexts,
            Details = details,
            Requirements = action.Requirements.Union(FindType(details.TypeId)?.Requirements ?? []).ToList(),
            IsPredefined = action.IsPredefined,
        };

    /// <summary>Décrit un jet, sans répéter les valeurs par défaut.</summary>
    /// <param name="details">Jet à décrire.</param>
    /// <returns>Le type puis les valeurs (ex : « Attaque · Mêlée »).</returns>
    public string Describe(ActionDetails details)
    {
        var type = FindType(details.TypeId);
        var values = (type?.Characteristics ?? [])
            .Where(used => details.Values.TryGetValue(used.CharacteristicId, out var value) && value != used.DefaultValueId)
            .Select(used => ValueName(used.CharacteristicId, details.Values[used.CharacteristicId]));

        return string.Join(" · ", values.Prepend(type?.Name ?? details.TypeId));
    }

    /// <summary>Décrit les jets que vise un effet.</summary>
    /// <param name="condition">Jets visés, ou null pour tous.</param>
    /// <returns>Le type puis chaque valeur demandée (ex : « Défense · Aérienne »), ou « Tous les jets ».</returns>
    public string Describe(ActionCondition? condition)
    {
        var values = (condition?.Values ?? new Dictionary<string, string>()).Select(asked => ValueName(asked.Key, asked.Value));
        var parts = condition?.TypeId is { } typeId ? values.Prepend(FindType(typeId)?.Name ?? typeId) : values;
        var text = string.Join(" · ", parts);
        return text.Length == 0 ? "Tous les jets" : text;
    }

    /// <summary>Cherche une caractéristique.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <returns>La caractéristique, ou null si elle n'existe pas.</returns>
    public ActionCharacteristic? FindCharacteristic(string characteristicId)
        => Characteristics.FirstOrDefault(known => known.Id == characteristicId);

    /// <summary>Donne le nom d'une valeur.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur.</param>
    /// <returns>Le nom affiché, ou l'identifiant si la valeur n'existe plus.</returns>
    public string ValueName(string characteristicId, string valueId)
        => FindCharacteristic(characteristicId)?.Values.FirstOrDefault(value => value.Id == valueId)?.Name ?? valueId;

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
            var characteristic = FindCharacteristic(characteristicId);
            if (characteristic is null)
                return $"caractéristique inconnue « {characteristicId} »";
            if (type is not null
                && !characteristic.PerEvent
                && type.Characteristics.All(used => used.CharacteristicId != characteristicId))
                return $"« {type.Name} » n'a pas de caractéristique « {characteristic.Name} »";
            if (characteristic.Values.All(value => value.Id != valueId))
                return $"« {characteristic.Name} » n'a pas de valeur « {valueId} »";
        }

        return null;
    }

    private IEnumerable<ActionDetails> Expand(ActionDetails details)
    {
        IEnumerable<ActionDetails> rolls = [details];
        foreach (var used in FindType(details.TypeId)?.Characteristics ?? [])
        {
            var values = FindCharacteristic(used.CharacteristicId)?.Values ?? [];
            if (values.Count > 0 && !details.Values.ContainsKey(used.CharacteristicId))
                rolls = rolls.SelectMany(roll => values.Select(value => roll.With(used.CharacteristicId, value.Id)));
        }

        return rolls;
    }
}
