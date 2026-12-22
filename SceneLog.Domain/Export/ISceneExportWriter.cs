namespace SceneLog.Domain.Export;

/// <summary>
/// Écriture d'un export vers un fichier (lot 7.2). Interface dans le Domain,
/// implémentation dans le plugin : UTF-8 sans BOM, écriture atomique, écrasement
/// si le fichier existe.
/// </summary>
public interface ISceneExportWriter
{
    /// <summary>Écrit le contenu dans le fichier cible, atomiquement.</summary>
    /// <param name="path">Chemin complet du fichier cible.</param>
    /// <param name="content">Contenu à écrire (UTF-8 sans BOM).</param>
    Task WriteAsync(string path, string content);
}
