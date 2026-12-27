using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace STSPlugin.Presentation;

/// <summary>Valeur à choisir dans le formulaire d'action personnalisée.</summary>
/// <param name="CharacteristicId">Identifiant de la caractéristique.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Selected">Identifiant de la valeur choisie, ou <see cref="CustomActionDraft.AskLater"/>.</param>
/// <param name="Preview">Nom de la valeur choisie.</param>
/// <param name="Options">Choix proposés.</param>
public sealed record CustomActionField(
    string CharacteristicId,
    string Name,
    string Selected,
    string Preview,
    IReadOnlyList<(string Value, string Label)> Options);

/// <summary>Action personnalisée en cours de saisie. Ses champs suivent les types déclarés dans les règles.</summary>
public sealed class CustomActionDraft
{
    /// <summary>Valeur d'un champ que le joueur choisira au moment de lancer.</summary>
    public const string AskLater = "";

    private const string AskLaterLabel = "À demander au lancer";

    private readonly Dictionary<string, string> _values = [];
    private string? _typeId;

    /// <summary>Nom saisi.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Choisit le type d'action. Un autre type repart sans valeur.</summary>
    /// <param name="typeId">Identifiant du type.</param>
    public void SelectType(string typeId)
    {
        if (_typeId == typeId) return;

        _typeId = typeId;
        _values.Clear();
    }

    /// <summary>Choisit la valeur d'une caractéristique.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur, ou <see cref="AskLater"/>.</param>
    public void SelectValue(string characteristicId, string valueId)
    {
        if (valueId == AskLater) _values.Remove(characteristicId);
        else _values[characteristicId] = valueId;
    }

    /// <summary>Vide le formulaire.</summary>
    public void Clear()
    {
        Name = string.Empty;
        _typeId = null;
        _values.Clear();
    }

    /// <summary>Donne le type choisi.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Le type, ou null s'il n'est pas choisi ou n'existe plus.</returns>
    public ActionType? SelectedType(ActionCatalog catalog) => catalog.FindType(_typeId);

    /// <summary>Nomme le type choisi.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Son nom, ou une invitation à choisir.</returns>
    public string TypeName(ActionCatalog catalog) => SelectedType(catalog)?.Name ?? "Choisir…";

    /// <summary>Indique si le type choisi demande une arme maîtrisée.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Vrai si une arme est requise.</returns>
    public bool NeedsWeapon(ActionCatalog catalog)
        => SelectedType(catalog)?.Requirements.Contains(ActionRequirementType.Weapon) == true;

    /// <summary>Donne les valeurs à choisir pour ce type.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Un champ par caractéristique, avec « À demander au lancer » si rien n'est prévu par défaut.</returns>
    public IReadOnlyList<CustomActionField> Fields(ActionCatalog catalog)
        => (SelectedType(catalog)?.Characteristics ?? [])
            .Select(used => CreateField(used, catalog.FindCharacteristic(used.CharacteristicId)))
            .OfType<CustomActionField>()
            .ToList();

    /// <summary>Donne le jet décrit.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Le type et les valeurs fixées, ou null si aucun type n'est choisi.</returns>
    public ActionDetails? CreateDetails(ActionCatalog catalog)
        => SelectedType(catalog) is { } type ? new ActionDetails(type.Id, new Dictionary<string, string>(_values)) : null;

    /// <summary>Explique ce qui empêche de créer l'action.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>La raison, ou null si tout est prêt.</returns>
    public string? Obstacle(ActionCatalog catalog)
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Donnez un nom à l'action.";
        return SelectedType(catalog) is null ? "Choisissez un type d'action." : null;
    }

    /// <summary>Explique ce qui se passera au lancer.</summary>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <param name="traits">Traits actifs du personnage.</param>
    /// <returns>Les traits qui s'appliquent, ou ce qu'il faudra choisir.</returns>
    public string Help(ActionCatalog catalog, IReadOnlyList<Trait> traits)
    {
        if (CreateDetails(catalog) is not { } details) return "Le type choisi décide des traits qui s'appliquent.";

        var action = new RollAction { Details = details };
        if (catalog.PossibleRolls(action) is not [var roll]) return "Vous choisirez au moment de lancer.";

        var ready = catalog.Specify(action, roll);
        var names = traits
            .Where(trait => trait.Effects?.Any(effect => !effect.IsPermanent && effect.AppliesTo(ready)) == true)
            .Select(trait => trait.Name)
            .ToList();
        return names.Count == 0 ? "Aucun de vos traits ne s'applique." : $"Vos traits : {string.Join(", ", names)}.";
    }

    /// <summary>Décrit une action personnalisée enregistrée.</summary>
    /// <param name="action">Action, nouvelle ou créée avec la 25.5.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Ses jets (ex : « Attaque · À distance »), ou « personnalisée » si les règles ne les connaissent pas.</returns>
    public static string Describe(RollAction action, ActionCatalog catalog)
    {
        var rolls = action.ResolveDetails();
        return rolls.Count == 0 ? "personnalisée" : string.Join(", ", rolls.Select(catalog.Describe));
    }

    private CustomActionField? CreateField(ActionTypeCharacteristic used, ActionCharacteristic? characteristic)
    {
        if (characteristic is null) return null;

        List<(string Value, string Label)> options = [.. characteristic.Values.Select(value => (value.Id, value.Name))];
        if (used.DefaultValueId is null) options.Insert(0, (AskLater, AskLaterLabel));

        var selected = _values.GetValueOrDefault(characteristic.Id) ?? used.DefaultValueId ?? AskLater;
        var preview = options.FirstOrDefault(option => option.Value == selected).Label ?? selected;
        return new CustomActionField(characteristic.Id, characteristic.Name, selected, preview, options);
    }
}
