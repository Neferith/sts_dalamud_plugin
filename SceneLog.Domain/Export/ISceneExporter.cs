using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>Exporteur de scène (lot 7.1). Domain pur : aucune I/O, aucune fenêtre.</summary>
public interface ISceneExporter
{
    /// <summary>Extension de fichier, sans le point (« md », « html », « txt »).</summary>
    string FileExtension { get; }

    /// <summary>Exporte la scène nettoyée. Seules les lignes VISIBLES sont exportées.</summary>
    /// <param name="scene">Scène (titre, lieu, alias, options).</param>
    /// <param name="cleaned">Résultat du nettoyage — seules <see cref="CleanedScene.Lines"/> sont lues.</param>
    /// <param name="options">Style et options d'export.</param>
    string Export(Scene scene, CleanedScene cleaned, ExportOptions options);

    /// <summary>
    /// Exporte un résultat DÉJÀ préparé (lot 7.2) : évite une double préparation quand
    /// l'appelant a besoin du titre remplacé (nom de fichier) et du texte. L'en-tête
    /// est déduit de <see cref="PreparedExport.Date"/> (null = pas d'en-tête).
    /// </summary>
    string ExportPrepared(PreparedExport prepared);
}
