using System.IO;
using System.Threading.Tasks;

namespace SceneLog.Repository;

/// <summary>
/// Utilitaire d'écriture atomique de fichiers : écrit dans un fichier temporaire
/// puis renomme vers la destination. En cas de crash en plein write, le fichier
/// original reste intact. Comportement reprise de STS.Api, sans référencer le projet.
/// </summary>
public static class AtomicFile
{
    /// <summary>Écrit le contenu dans le fichier de manière atomique. Crée le répertoire parent si nécessaire.</summary>
    /// <param name="path">Chemin du fichier cible.</param>
    /// <param name="content">Contenu à écrire (UTF-8 sans BOM).</param>
    public static async Task WriteAllTextAsync(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = path + ".tmp";
        await File.WriteAllTextAsync(tempPath, content);
        File.Move(tempPath, path, overwrite: true);
    }
}
