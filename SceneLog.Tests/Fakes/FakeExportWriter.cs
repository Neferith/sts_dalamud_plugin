using SceneLog.Domain.Export;

namespace SceneLog.Tests.Fakes;

/// <summary>Écriture d'export factice : enregistre les écritures, échec configurable.</summary>
public sealed class FakeExportWriter : ISceneExportWriter
{
    private readonly List<(string Path, string Content)> _writes = new();

    /// <summary>Échec simulé de l'écriture.</summary>
    public Exception? Failure { get; set; }

    /// <summary>Écritures effectuées (chemin, contenu).</summary>
    public IReadOnlyList<(string Path, string Content)> Writes
    {
        get { lock (_writes) return _writes.ToArray(); }
    }

    /// <inheritdoc/>
    public Task WriteAsync(string path, string content)
    {
        if (Failure is not null)
            return Task.FromException(Failure);
        lock (_writes) _writes.Add((path, content));
        return Task.CompletedTask;
    }
}
