using System;
using System.Threading.Tasks;

namespace STSPlugin.Presentation;

/// <summary>Exécute un travail en arrière-plan, un seul à la fois. À utiliser sur le fil principal.</summary>
public sealed class BackgroundOperation
{
    private readonly Action<Action> _runOnMainThread;

    /// <summary>Crée l'opération.</summary>
    /// <param name="runOnMainThread">Renvoi du résultat sur le fil principal.</param>
    public BackgroundOperation(Action<Action> runOnMainThread)
    {
        _runOnMainThread = runOnMainThread;
    }

    /// <summary>Indique qu'un travail est en cours.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>Exception du dernier travail, ou null.</summary>
    public string? Error { get; private set; }

    /// <summary>Démarre un travail.</summary>
    /// <param name="work">Travail en arrière-plan, qui rend l'action à faire sur le fil principal.</param>
    /// <returns>Vrai si le travail est accepté, faux si un autre est en cours.</returns>
    public bool TryRun(Func<Task<Action>> work)
    {
        if (IsBusy)
            return false;

        IsBusy = true;
        Error = null;
        _ = Task.Run(async () =>
        {
            Action complete;
            try
            {
                complete = await work();
            }
            catch (Exception ex)
            {
                complete = () => Error = ex.Message;
            }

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
        return true;
    }
}
