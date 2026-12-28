using Sts.Admin.Services;
using Sts.Admin.Utils;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;

namespace STS.Admin.ViewModels;

/// <summary>État et commandes communs aux écrans des données de référence : liste, formulaire, suppression.</summary>
/// <typeparam name="T">Sorte d'élément.</typeparam>
/// <param name="api">Client de l'API.</param>
/// <param name="route">Adresse des éléments (ex : « /api/actions »).</param>
public abstract class ReferenceItemsViewModel<T>(ApiClient api, string route) where T : class, IHasId, new()
{
    /// <summary>Client de l'API.</summary>
    protected ApiClient Api { get; } = api;

    /// <summary>Éléments chargés.</summary>
    public IReadOnlyList<T> Items { get; private set; } = [];

    /// <summary>Chargement en cours.</summary>
    public bool IsLoading { get; private set; } = true;

    /// <summary>Enregistrement en cours.</summary>
    public bool IsSaving { get; private set; }

    /// <summary>Message affiché sur la page, ou null.</summary>
    public string? Message { get; private set; }

    /// <summary>Indique si <see cref="Message"/> est une erreur.</summary>
    public bool IsError { get; private set; }

    /// <summary>Copie en cours de modification, ou null si le formulaire est fermé.</summary>
    public T? Form { get; private set; }

    /// <summary>Le formulaire crée un élément.</summary>
    public bool IsNew { get; private set; }

    /// <summary>Erreur affichée dans le formulaire, ou null.</summary>
    public string? FormError { get; private set; }

    /// <summary>Déclenché quand l'état change : le composant appelle <c>StateHasChanged</c>.</summary>
    public Action? OnStateChanged { get; set; }

    /// <summary>Nom affiché d'un élément.</summary>
    /// <param name="item">Élément.</param>
    /// <returns>Son nom.</returns>
    public abstract string NameOf(T item);

    /// <summary>Charge les éléments.</summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        Notify();
        try
        {
            await LoadDefinitionsAsync();
            Items = await Api.GetAsync<List<T>>(route) ?? [];
        }
        catch (HttpRequestException exception)
        {
            Show($"Chargement impossible : {exception.Message}", isError: true);
        }
        finally
        {
            IsLoading = false;
            Notify();
        }
    }

    /// <summary>Ouvre le formulaire vide.</summary>
    public void OpenCreate() => Open(CreateForm(), isNew: true);

    /// <summary>Ouvre le formulaire sur une copie.</summary>
    /// <param name="item">Élément à modifier.</param>
    public void OpenEdit(T item) => Open(ReferenceJson.Copy(item), isNew: false);

    /// <summary>Ferme le formulaire sans enregistrer.</summary>
    public void Close()
    {
        Form = null;
        FormError = null;
        Notify();
    }

    /// <summary>Efface le message de la page.</summary>
    public void DismissMessage()
    {
        Message = null;
        Notify();
    }

    /// <summary>Efface l'erreur du formulaire.</summary>
    public void DismissFormError()
    {
        FormError = null;
        Notify();
    }

    /// <summary>Enregistre le formulaire. Un refus le laisse ouvert, avec le motif.</summary>
    public async Task SaveAsync()
    {
        if (Form is null || IsSaving) return;

        if (string.IsNullOrWhiteSpace(Form.Id)) Form.Id = SlugUtils.GenerateSlug(NameOf(Form));
        PrepareToSave(Form);
        IsSaving = true;
        FormError = null;
        Notify();
        try
        {
            var name = NameOf(Form);
            var (_, error) = IsNew
                ? await Api.PostAsync<T>(route, Form)
                : await Api.PutAsync<T>(UrlOf(Form), Form);
            if (error is not null)
            {
                FormError = error;
                return;
            }

            Show(IsNew ? $"« {name} » créé." : $"« {name} » modifié.", isError: false);
            Form = null;
            await LoadAsync();
        }
        catch (HttpRequestException exception)
        {
            FormError = $"Enregistrement impossible : {exception.Message}";
        }
        finally
        {
            IsSaving = false;
            Notify();
        }
    }

    /// <summary>Supprime un élément.</summary>
    /// <param name="item">Élément à supprimer.</param>
    public async Task DeleteAsync(T item)
    {
        try
        {
            if (await Api.DeleteAsync(UrlOf(item)) is { } error)
            {
                Show(error, isError: true);
                return;
            }

            Show($"« {NameOf(item)} » supprimé.", isError: false);
            await LoadAsync();
        }
        catch (HttpRequestException exception)
        {
            Show($"Suppression impossible : {exception.Message}", isError: true);
        }
    }

    /// <summary>Charge ce dont l'écran a besoin en plus de sa liste.</summary>
    protected virtual Task LoadDefinitionsAsync() => Task.CompletedTask;

    /// <summary>Crée le contenu d'un formulaire vide.</summary>
    /// <returns>Le nouvel élément.</returns>
    protected virtual T CreateForm() => new();

    /// <summary>Complète le formulaire avant l'envoi.</summary>
    /// <param name="form">Élément à envoyer.</param>
    protected virtual void PrepareToSave(T form) { }

    /// <summary>Prévient le composant.</summary>
    protected void Notify() => OnStateChanged?.Invoke();

    private void Open(T form, bool isNew)
    {
        Form = form;
        IsNew = isNew;
        FormError = null;
        Notify();
    }

    private void Show(string message, bool isError)
    {
        Message = message;
        IsError = isError;
        Notify();
    }

    private string UrlOf(T item) => $"{route}/{Uri.EscapeDataString(item.Id)}";
}
