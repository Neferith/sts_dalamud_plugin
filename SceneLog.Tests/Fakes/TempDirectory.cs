namespace SceneLog.Tests.Fakes;

/// <summary>Dossier temporaire réel pour les tests de stockage, supprimé à la disposition.</summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "scenelog-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string ScenesRoot => System.IO.Path.Combine(Path, "scenes");

    public string SceneDir(Guid id) => System.IO.Path.Combine(ScenesRoot, id.ToString());

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
        catch
        {
            // Nettoyage au mieux : un échec ne doit pas masquer le résultat du test.
        }
    }
}
