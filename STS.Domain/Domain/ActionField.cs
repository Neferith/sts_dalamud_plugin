using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>Valeur de caractéristique à choisir dans un formulaire.</summary>
/// <param name="CharacteristicId">Identifiant de la caractéristique.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Selected">Identifiant de la valeur choisie, ou <see cref="Unset"/>.</param>
/// <param name="Preview">Nom du choix actuel.</param>
/// <param name="Options">Choix proposés.</param>
public sealed record ActionField(
    string CharacteristicId,
    string Name,
    string Selected,
    string Preview,
    IReadOnlyList<(string Value, string Label)> Options)
{
    /// <summary>Choix d'un champ laissé ouvert.</summary>
    public const string Unset = "";

    /// <summary>Prépare le choix d'une valeur.</summary>
    /// <param name="characteristic">Caractéristique des règles.</param>
    /// <param name="selected">Identifiant de la valeur choisie, ou null.</param>
    /// <param name="unsetLabel">Libellé du choix ouvert, proposé en premier, ou null s'il faut une valeur.</param>
    /// <returns>Le champ. Une valeur disparue des règles garde son identifiant comme nom.</returns>
    public static ActionField Create(ActionCharacteristic characteristic, string? selected, string? unsetLabel)
    {
        List<(string Value, string Label)> options = [.. characteristic.Values.Select(value => (value.Id, value.Name))];
        if (unsetLabel is not null) options.Insert(0, (Unset, unsetLabel));

        var chosen = selected ?? Unset;
        var preview = options.FirstOrDefault(option => option.Value == chosen).Label ?? chosen;
        return new ActionField(characteristic.Id, characteristic.Name, chosen, preview, options);
    }
}
