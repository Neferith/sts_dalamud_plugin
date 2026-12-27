using Sts.Admin.Services;
using Sts.Admin.Utils;
using Sts.Domain.DataSource;

namespace STS.Admin.ViewModels;

/// <summary>ViewModel de la page des caractéristiques de jet.</summary>
/// <param name="api">Client de l'API.</param>
public sealed class CharacteristicsViewModel(ApiClient api)
    : ReferenceItemsViewModel<CharacteristicData>(api, "/api/characteristics")
{
    /// <inheritdoc/>
    public override string NameOf(CharacteristicData item) => item.Name;

    /// <summary>Ajoute une valeur vide à la fin.</summary>
    public void AddValue() => Form?.Values.Add(new());

    /// <summary>Retire une valeur.</summary>
    /// <param name="index">Place de la valeur.</param>
    public void RemoveValue(int index) => Form?.Values.RemoveAt(index);

    /// <summary>Avance une valeur d'une place. Sans effet sur la première.</summary>
    /// <param name="index">Place de la valeur.</param>
    public void MoveValueUp(int index)
    {
        if (Form is null || index == 0) return;
        (Form.Values[index - 1], Form.Values[index]) = (Form.Values[index], Form.Values[index - 1]);
    }

    /// <inheritdoc/>
    protected override CharacteristicData CreateForm() => new() { Values = [new()] };

    /// <summary>Une valeur déjà enregistrée garde son identifiant : les actions et les traits pointent dessus.</summary>
    protected override void PrepareToSave(CharacteristicData form)
    {
        foreach (var value in form.Values.Where(value => value.Id.Length == 0))
            value.Id = SlugUtils.GenerateSlug(value.Name);
    }
}
