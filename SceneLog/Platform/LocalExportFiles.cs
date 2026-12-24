using System;
using System.IO;

namespace SceneLog.Platform;

/// <summary>
/// <see cref="IExportFiles"/> adossé à System.IO. Aucun type Dalamud : l'implémentation
/// est directe, le disque réel est le seul effet de bord.
/// </summary>
public sealed class LocalExportFiles : IExportFiles
{
    /// <inheritdoc/>
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public bool DirectoryExists(string path) => Directory.Exists(path);

    /// <inheritdoc/>
    public string DocumentsDirectory => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
}
