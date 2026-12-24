using SceneLog.Platform;

namespace SceneLog.Tests.Fakes;

/// <summary>Système de fichiers factice : existence configurable, vérifications enregistrées.</summary>
public sealed class FakeExportFiles : IExportFiles
{
    /// <summary>Fichiers qui « existent ».</summary>
    public HashSet<string> ExistingFiles { get; } = new();

    /// <summary>Dossiers qui « existent ».</summary>
    public HashSet<string> ExistingDirectories { get; } = new();

    /// <summary>Chemins passés à <see cref="FileExists"/> (pour vérifier l'ordre extension/existence).</summary>
    public List<string> FileExistsChecks { get; } = new();

    /// <summary>Dossier Documents simulé.</summary>
    public string DocumentsDirectory { get; set; } = "/documents";

    /// <inheritdoc/>
    public bool FileExists(string path)
    {
        FileExistsChecks.Add(path);
        return ExistingFiles.Contains(path);
    }

    /// <inheritdoc/>
    public bool DirectoryExists(string path) => ExistingDirectories.Contains(path);
}
