using SceneLog.Domain.Export;
using SceneLog.Repository;
using System.Threading.Tasks;

namespace SceneLog.Services;

/// <summary>Écrit un export par <see cref="AtomicFile"/>, en UTF-8 sans BOM et avec remplacement atomique.</summary>
public sealed class SceneExportWriter : ISceneExportWriter
{
    /// <inheritdoc/>
    public Task WriteAsync(string path, string content) => AtomicFile.WriteAllTextAsync(path, content);
}
