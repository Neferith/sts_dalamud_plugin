namespace SceneLog.Platform;

/// <summary>Accès au système de fichiers pour l'export, sans type Dalamud ni disque réel dans les tests.</summary>
public interface IExportFiles
{
    /// <summary>Le fichier existe-t-il ?</summary>
    bool FileExists(string path);

    /// <summary>Le dossier existe-t-il ?</summary>
    bool DirectoryExists(string path);

    /// <summary>Dossier Documents de l'utilisateur (repli du dossier de départ).</summary>
    string DocumentsDirectory { get; }
}
