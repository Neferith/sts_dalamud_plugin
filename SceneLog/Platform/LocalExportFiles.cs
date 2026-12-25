using System;
using System.IO;

namespace SceneLog.Platform;

/// <summary>Implémentation System.IO de <see cref="IExportFiles"/>.</summary>
public sealed class LocalExportFiles : IExportFiles
{
    /// <inheritdoc/>
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public bool DirectoryExists(string path) => Directory.Exists(path);

    /// <inheritdoc/>
    public string DocumentsDirectory => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
}
