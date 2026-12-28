using Sts.Admin.Models;
using Sts.Admin.Services;
using Sts.Domain;
using Sts.Domain.DataSource;

namespace STS.Admin.ViewModels;

/// <summary>ViewModel de la page des actions.</summary>
/// <param name="api">Client de l'API.</param>
public sealed class ActionsViewModel(ApiClient api) : ReferenceItemsViewModel<ActionData>(api, "/api/actions")
{
    private const string Weapon = nameof(ActionRequirementType.Weapon);

    /// <summary>Types d'action et caractéristiques.</summary>
    public RollDefinitions Definitions { get; private set; } = RollDefinitions.Empty;

    /// <summary>Texte cherché dans le nom et l'identifiant.</summary>
    public string Search { get; set; } = string.Empty;

    /// <summary>Type d'action à garder, vide pour tous.</summary>
    public string FilterType { get; set; } = string.Empty;

    /// <summary>Actions à afficher, par nom.</summary>
    public IReadOnlyList<ActionData> Filtered
        => Items
            .Where(action => FilterType.Length == 0 || action.Details?.Type == FilterType)
            .Where(action => Contains(action.Name) || Contains(action.Id))
            .OrderBy(action => action.Name)
            .ToList();

    /// <summary>Le type choisi demande déjà une arme.</summary>
    public bool TypeRequiresWeapon
        => Definitions.FindType(Form?.Details?.Type)?.Requirements.Contains(Weapon) == true;

    /// <summary>L'action demande une arme, quel que soit son type.</summary>
    public bool RequiresWeapon
    {
        get => Form is not null && Form.Requirements.Contains(Weapon);
        set
        {
            if (Form is not null) Form.Requirements = value ? [Weapon] : [];
        }
    }

    /// <inheritdoc/>
    public override string NameOf(ActionData item) => item.Name;

    /// <summary>Indique si une action demande une arme, par elle-même ou par son type.</summary>
    /// <param name="action">Action à examiner.</param>
    /// <returns>Vrai si une arme est requise.</returns>
    public bool NeedsWeapon(ActionData action)
        => action.Requirements.Contains(Weapon)
        || Definitions.FindType(action.Details?.Type)?.Requirements.Contains(Weapon) == true;

    /// <summary>Choisit le type de l'action.</summary>
    /// <param name="typeId">Identifiant du type.</param>
    public void ChangeType(string? typeId)
    {
        if (Form is null) return;
        Form.Details ??= new();
        Definitions.ChangeType(Form.Details, typeId);
    }

    /// <inheritdoc/>
    protected override ActionData CreateForm() => new() { Details = new() };

    /// <inheritdoc/>
    protected override async Task LoadDefinitionsAsync()
        => Definitions = new(
            await Api.GetAsync<List<ActionTypeData>>("/api/action-types") ?? [],
            await Api.GetAsync<List<CharacteristicData>>("/api/characteristics") ?? []);

    private bool Contains(string text) => text.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);
}
