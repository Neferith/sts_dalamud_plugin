namespace SceneLog.Platform;

/// <summary>
/// Accès au système de fichiers pour l'export, sans type Dalamud : existence
/// d'un fichier ou d'un dossier, dossier Documents. Permet de tester la logique
/// d'enregistrement sans toucher au disque réel.
/// </summary>
public interface IExportFiles
{
    /// <summary>Le fichier existe-t-il ?</summary>
    bool FileExists(string path);

    /// <summary>Le dossier existe-t-il ?</summary>
    bool DirectoryExists(string path);

    /// <summary>Dossier Documents de l'utilisateur (repli du dossier de départ).</summary>
    string DocumentsDirectory { get; }
}
