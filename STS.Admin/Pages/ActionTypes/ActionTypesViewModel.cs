using Sts.Admin.Models;
using Sts.Admin.Services;
using Sts.Domain;
using Sts.Domain.DataSource;

namespace STS.Admin.ViewModels;

/// <summary>ViewModel de la page des types d'action.</summary>
/// <param name="api">Client de l'API.</param>
public sealed class ActionTypesViewModel(ApiClient api)
    : ReferenceItemsViewModel<ActionTypeData>(api, "/api/action-types")
{
    /// <summary>Caractéristiques d'un jet, pour les cocher. Celles de l'event valent pour tous les types.</summary>
    public IReadOnlyList<CharacteristicData> Characteristics { get; private set; } = [];

    /// <summary>Le type du formulaire demande une arme.</summary>
    public bool RequiresWeapon
    {
        get => Form is not null && Form.Requirements.Contains(nameof(ActionRequirementType.Weapon));
        set
        {
            if (Form is not null) Form.Requirements = value ? [nameof(ActionRequirementType.Weapon)] : [];
        }
    }

    /// <inheritdoc/>
    public override string NameOf(ActionTypeData item) => item.Name;

    /// <summary>Cherche une caractéristique cochée.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <returns>Son réglage dans ce type, ou null si elle n'est pas cochée.</returns>
    public ActionTypeCharacteristicData? FindUsed(string characteristicId)
        => Form?.Characteristics.Find(used => used.Id == characteristicId);

    /// <summary>Coche ou décoche une caractéristique. Elles restent dans l'ordre de leur page.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="isUsed">Vrai pour la cocher.</param>
    public void Toggle(string characteristicId, bool isUsed)
    {
        if (Form is null) return;
        Form.Characteristics.RemoveAll(used => used.Id == characteristicId);
        if (!isUsed) return;

        Form.Characteristics.Add(new() { Id = characteristicId });
        var order = Characteristics.Select(item => item.Id).ToList();
        Form.Characteristics = Form.Characteristics.OrderBy(used => order.IndexOf(used.Id)).ToList();
    }

    /// <summary>Choisit la valeur par défaut d'une caractéristique cochée.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur. Vide pour la demander au joueur.</param>
    public void SetDefault(string characteristicId, string? valueId)
    {
        if (FindUsed(characteristicId) is { } used)
            used.DefaultValue = string.IsNullOrEmpty(valueId) ? null : valueId;
    }

    /// <summary>Décrit une caractéristique d'un type dans la liste.</summary>
    /// <param name="type">Type d'action.</param>
    /// <param name="used">Caractéristique utilisée.</param>
    /// <returns>Son nom, suivi de la valeur par défaut s'il y en a une.</returns>
    public string Describe(ActionTypeData type, ActionTypeCharacteristicData used)
    {
        var name = Characteristics.FirstOrDefault(item => item.Id == used.Id)?.Name ?? used.Id;
        var defaultName = new RollDefinitions([type], Characteristics).DefaultNameOf(type.Id, used.Id);
        return defaultName is null ? name : $"{name} ({defaultName} par défaut)";
    }

    /// <inheritdoc/>
    protected override async Task LoadDefinitionsAsync()
        => Characteristics = (await Api.GetAsync<List<CharacteristicData>>("/api/characteristics") ?? [])
            .Where(item => !item.PerEvent).ToList();
}
