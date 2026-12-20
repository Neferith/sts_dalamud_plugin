using System.IO;
using System.Threading.Tasks;

namespace Sts.Api.Utils;

/// <summary>
/// Utilitaire d'écriture atomique de fichiers.
/// Écrit dans un fichier temporaire puis renomme atomiquement vers la destination.
/// En cas de crash en plein write, le fichier original reste intact.
/// </summary>
public static class AtomicFile
{
    /// <summary>
    /// Écrit le contenu dans le fichier de manière atomique (synchrone).
    /// Crée le répertoire parent si nécessaire.
    /// </summary>
    /// <param name="path">Chemin du fichier cible.</param>
    /// <param name="content">Contenu à écrire.</param>
    public static void WriteAllText(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, content);
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>
    /// Écrit le contenu dans le fichier de manière atomique (asynchrone).
    /// Crée le répertoire parent si nécessaire.
    /// </summary>
    /// <param name="path">Chemin du fichier cible.</param>
    /// <param name="content">Contenu à écrire.</param>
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
