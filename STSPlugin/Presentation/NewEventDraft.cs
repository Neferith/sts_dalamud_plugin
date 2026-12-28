using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Dice;

namespace STSPlugin.Presentation;

/// <summary>Question posée au début d'un event (ex : « Milieu »).</summary>
/// <param name="CharacteristicId">Identifiant de la caractéristique.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Options">Valeurs et libellés, « Aucun » d'abord.</param>
/// <param name="SelectedId">Valeur choisie, ou null.</param>
public sealed record EventChoice(
    string CharacteristicId, string Name, IReadOnlyList<(string? Id, string Label)> Options, string? SelectedId)
{
    /// <summary>Libellé de la valeur choisie.</summary>
    public string SelectedLabel => Options.First(option => option.Id == SelectedId).Label;
}

/// <summary>Préparation d'un nouvel event.</summary>
/// <param name="catalog">Caractéristiques des règles.</param>
/// <param name="rank">Rang du personnage.</param>
/// <param name="traits">Traits du personnage, avant tout choix.</param>
public sealed class NewEventDraft(ActionCatalog catalog, Rank rank, IReadOnlyList<Trait> traits)
{
    private readonly Dictionary<string, string> _values = [];

    /// <summary>Valeurs choisies, par caractéristique.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Questions à poser, dans l'ordre des règles.</summary>
    public IReadOnlyList<EventChoice> Choices
        => catalog.EventCharacteristics
            .Select(characteristic => new EventChoice(
                characteristic.Id,
                characteristic.Name,
                [(null, "Aucun"), .. characteristic.Values.Select(value => ((string?)value.Id, value.Name))],
                _values.GetValueOrDefault(characteristic.Id)))
            .ToList();

    /// <summary>Conséquences du nouvel event, avec les rerolls qu'il donne.</summary>
    public string Detail
    {
        get
        {
            var active = EventConditions.Apply(traits, catalog, _values);
            var bonuses = active
                .Zip(EventConditions.Apply(traits, catalog, new Dictionary<string, string>()))
                .Select(pair => (pair.First.Name, Rerolls: Total(pair.First) - Total(pair.Second)))
                .Where(bonus => bonus.Rerolls > 0)
                .Select(bonus => FormattableString.Invariant($"+{bonus.Rerolls} {bonus.Name}"))
                .ToList();
            var origin = bonuses.Count == 0 ? string.Empty : $" ({string.Join(", ", bonuses)})";
            return FormattableString.Invariant($"Vos rerolls repassent à {RerollRules.Total(rank, active)}{origin}")
                + " et le jet affiché s'efface. L'historique reste.";
        }
    }

    /// <summary>Répond à une question.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Valeur choisie, ou null pour aucune.</param>
    public void Select(string characteristicId, string? valueId)
    {
        if (valueId is null)
            _values.Remove(characteristicId);
        else
            _values[characteristicId] = valueId;
    }

    private int Total(Trait trait) => RerollRules.Total(rank, [trait]);
}
