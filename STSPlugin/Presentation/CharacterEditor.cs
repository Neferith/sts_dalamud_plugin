using Sts.Domain.Character;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace STSPlugin.Presentation;

/// <summary>Applique une modification sur une copie puis remplace la fiche sur le fil principal.</summary>
public sealed class CharacterEditor
{
    private readonly CharacterStore _store;
    private readonly Action<Action> _runOnMainThread;
    private readonly object _sync = new();
    private bool _isBusy;

    /// <summary>Initialise l'éditeur avec son store et son dispatcher principal.</summary>
    /// <param name="store">Store des personnages.</param>
    /// <param name="runOnMainThread">Dispatcher des completions sur le fil principal.</param>
    public CharacterEditor(CharacterStore store, Action<Action> runOnMainThread)
    {
        _store = store;
        _runOnMainThread = runOnMainThread;
    }

    /// <summary>Indique qu'une opération est en cours.</summary>
    public bool IsBusy
    {
        get
        {
            lock (_sync)
                return _isBusy;
        }
    }

    /// <summary>Identifiant de la fiche portant la dernière erreur.</summary>
    public Guid? ErrorCharacterId { get; private set; }

    /// <summary>Dernière erreur de modification.</summary>
    public string? Error { get; private set; }

    /// <summary>Démarre une opération sur une copie de la fiche.</summary>
    /// <param name="characterId">Identifiant de la fiche à modifier.</param>
    /// <param name="operation">Opération recevant la copie et rendant null ou un motif de refus.</param>
    /// <param name="onSuccess">Appelé sur le fil principal une fois la fiche remplacée.</param>
    /// <returns>True si l'opération est acceptée, false sinon.</returns>
    public bool TryRun(Guid characterId, Func<Character, Task<string?>> operation, Action? onSuccess = null)
    {
        Character copy;
        lock (_sync)
        {
            if (_isBusy)
                return false;

            var original = _store.All.FirstOrDefault(c => c.Id == characterId);
            if (original is null)
                return false;

            copy = CharacterCopier.Copy(original);
            ErrorCharacterId = null;
            Error = null;
            _isBusy = true;
        }

        _ = Task.Run(async () =>
        {
            string? error = null;
            try
            {
                error = await operation(copy);
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }

            _runOnMainThread(() =>
            {
                try
                {
                    if (error is null)
                    {
                        _store.Replace(copy);
                        onSuccess?.Invoke();
                    }
                    else
                    {
                        ErrorCharacterId = characterId;
                        Error = error;
                    }
                }
                finally
                {
                    lock (_sync)
                        _isBusy = false;
                }
            });
        });
        return true;
    }

    /// <summary>Efface la dernière erreur.</summary>
    public void ClearError()
    {
        ErrorCharacterId = null;
        Error = null;
    }
}
