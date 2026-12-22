using SceneLog.Domain.Export;
using SceneLog.Repository;
using System.Threading.Tasks;

namespace SceneLog.Services;

/// <summary>
/// Écriture d'un export vers un fichier (lot 7.2) : délègue à <see cref="AtomicFile"/>
/// (UTF-8 sans BOM, écriture atomique par fichier temporaire puis remplacement,
/// écrasement si la destination existe).
/// </summary>
public sealed class SceneExportWriter : ISceneExportWriter
{
    /// <inheritdoc/>
    public Task WriteAsync(string path, string content) => AtomicFile.WriteAllTextAsync(path, content);
}
