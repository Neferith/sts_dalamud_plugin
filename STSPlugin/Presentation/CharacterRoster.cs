using System;
using System.Linq;
using System.Threading.Tasks;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.User;
using STSPlugin.CharacterUseCases;

namespace STSPlugin.Presentation;

/// <summary>Recharge, crée et supprime des fiches en arrière-plan, une seule opération à la fois.</summary>
public sealed class CharacterRoster
{
    private readonly CharacterStore _store;
    private readonly Action<Action> _runOnMainThread;
    private readonly Func<IGetAllCharactersUseCase> _getAll;
    private readonly Func<ICreateCharacterUseCase> _create;
    private readonly Func<IDeleteCharacterUseCase> _delete;
    private readonly Func<SetActiveCharacterUseCase> _setActive;

    /// <summary>Initialise la liste avec ses use cases, relus à chaque appel car ils changent avec la source.</summary>
    /// <param name="store">Store des personnages.</param>
    /// <param name="runOnMainThread">Renvoi des résultats sur le fil principal.</param>
    /// <param name="getAll">Use case de lecture, qui met aussi le store à jour.</param>
    /// <param name="create">Use case de création.</param>
    /// <param name="delete">Use case de suppression.</param>
    /// <param name="setActive">Use case de choix du personnage actif.</param>
    public CharacterRoster(
        CharacterStore store,
        Action<Action> runOnMainThread,
        Func<IGetAllCharactersUseCase> getAll,
        Func<ICreateCharacterUseCase> create,
        Func<IDeleteCharacterUseCase> delete,
        Func<SetActiveCharacterUseCase> setActive)
    {
        _store = store;
        _runOnMainThread = runOnMainThread;
        _getAll = getAll;
        _create = create;
        _delete = delete;
        _setActive = setActive;
    }

    /// <summary>Indique qu'une opération est en cours. Lu et modifié sur le fil principal seulement.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>Échec du dernier rechargement, ou null.</summary>
    public string? ReloadError { get; private set; }

    /// <summary>Échec de la dernière création, ou null.</summary>
    public string? CreateError { get; private set; }

    /// <summary>Échec de la dernière suppression, ou null.</summary>
    public string? DeleteError { get; private set; }

    /// <summary>Recharge la liste des fiches.</summary>
    /// <returns>Vrai si l'opération est acceptée, faux si une autre est en cours.</returns>
    public bool Reload()
    {
        if (IsBusy)
            return false;

        ReloadError = null;
        var getAll = _getAll();
        Start(async () =>
        {
            var error = await CatchErrorAsync(getAll.ExecuteAsync);
            return () => ReloadError = error;
        });
        return true;
    }

    /// <summary>Crée une fiche au rang Novice, puis recharge la liste.</summary>
    /// <param name="name">Nom du personnage.</param>
    /// <param name="onCreated">Appelé sur le fil principal une fois la fiche créée.</param>
    /// <returns>Vrai si l'opération est acceptée, faux si une autre est en cours.</returns>
    public bool Create(string name, Action onCreated)
    {
        if (IsBusy)
            return false;

        CreateError = null;
        var create = _create();
        var getAll = _getAll();
        Start(async () =>
        {
            var createError = await CatchErrorAsync(async () =>
            {
                // Le rôle et le propriétaire sont décidés par le site à partir du compte connecté.
                var result = await create.ExecuteAsync(name, RankKey.Novice, null, UserRole.Member);
                if (result.Error == CreateCharacterError.LimitReached)
                    throw new InvalidOperationException("Limite de fiches atteinte.");
            });
            if (createError is not null)
                return () => CreateError = createError;

            var reloadError = await CatchErrorAsync(getAll.ExecuteAsync);
            return () =>
            {
                ReloadError = reloadError is null
                    ? null
                    : $"La fiche est créée, mais la liste n'a pas été rechargée. {reloadError}";
                onCreated();
            };
        });
        return true;
    }

    /// <summary>Supprime une fiche et la retire de la liste, ainsi que du personnage actif.</summary>
    /// <param name="id">Identifiant de la fiche.</param>
    /// <param name="onDeleted">Appelé sur le fil principal une fois la fiche supprimée.</param>
    /// <returns>Vrai si l'opération est acceptée, faux si une autre est en cours.</returns>
    public bool Delete(Guid id, Action onDeleted)
    {
        if (IsBusy)
            return false;

        DeleteError = null;
        var delete = _delete();
        Start(async () =>
        {
            var error = await CatchErrorAsync(() => delete.ExecuteAsync(id));
            if (error is not null)
                return () => DeleteError = error;

            return () =>
            {
                if (_store.Active?.Id == id)
                    _setActive().Execute(null);
                _store.SetAll(_store.All.Where(character => character.Id != id).ToList());
                onDeleted();
            };
        });
        return true;
    }

    /// <summary>Efface l'échec de suppression.</summary>
    public void ClearDeleteError() => DeleteError = null;

    private void Start(Func<Task<Action>> work)
    {
        IsBusy = true;
        _ = Task.Run(async () =>
        {
            var complete = await work();
            _runOnMainThread(() =>
            {
                try
                {
                    complete();
                }
                finally
                {
                    IsBusy = false;
                }
            });
        });
    }

    private static async Task<string?> CatchErrorAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}
