using SceneLog.Platform;

namespace SceneLog.Tests.Fakes;

/// <summary>Journal factice : enregistre les avertissements et erreurs, sans rien écrire.</summary>
public sealed class FakeSceneLogLogger : ISceneLogLogger
{
    /// <summary>Avertissements enregistrés.</summary>
    public List<string> Warnings { get; } = new();

    /// <summary>Erreurs enregistrées (exception et message).</summary>
    public List<(Exception Exception, string Message)> Errors { get; } = new();

    /// <inheritdoc/>
    public void Warning(string message) => Warnings.Add(message);

    /// <inheritdoc/>
    public void Error(Exception exception, string message) => Errors.Add((exception, message));
}
