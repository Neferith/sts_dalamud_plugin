using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>Exporteur de scène pur, sans I/O ni fenêtre.</summary>
public interface ISceneExporter
{
    /// <summary>Extension de fichier, sans le point (« md », « html », « txt »).</summary>
    string FileExtension { get; }

    /// <summary>Exporte la scène nettoyée depuis ses lignes visibles.</summary>
    /// <param name="scene">Scène (titre, lieu, alias, options).</param>
    /// <param name="cleaned">Résultat du nettoyage — seules <see cref="CleanedScene.Lines"/> sont lues.</param>
    /// <param name="options">Style et options d'export.</param>
    string Export(Scene scene, CleanedScene cleaned, ExportOptions options);

    /// <summary>
    /// Exporte un résultat déjà préparé pour éviter une double préparation lorsque
    /// l'appelant utilise aussi le titre remplacé. L'en-tête dépend de <see cref="PreparedExport.Date"/>.
    /// </summary>
    string ExportPrepared(PreparedExport prepared);
}
