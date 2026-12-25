using System.IO;
using System.Threading.Tasks;

namespace SceneLog.Repository;

/// <summary>Écrit dans un fichier temporaire puis remplace la destination atomiquement.</summary>
/// <remarks>Sous Windows, <see cref="File.Replace"/> reste possible avec un lecteur concurrent en FileShare.ReadWrite | FileShare.Delete, contrairement à File.Move avec écrasement.</remarks>
public static class AtomicFile
{
    /// <summary>Écrit le contenu atomiquement et crée le répertoire parent si nécessaire.</summary>
    public static async Task WriteAllTextAsync(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = path + ".tmp";
        await File.WriteAllTextAsync(tempPath, content);
        if (File.Exists(path))
            File.Replace(tempPath, path, null);
        else
            File.Move(tempPath, path);
    }
}
