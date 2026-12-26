namespace SceneLog.Domain.Export;

/// <summary>
/// Ne conserve que le résultat de la dernière génération commencée. Les résultats
/// périmés sont jetés, y compris les erreurs ; classe pure sans Dalamud ni ImGui.
/// </summary>
/// <typeparam name="T">Type du résultat.</typeparam>
public sealed class LatestResult<T> where T : class
{
    private int _version;

    /// <summary>Version de la dernière génération commencée (garde les erreurs périmées).</summary>
    public int Version => _version;

    /// <summary>Dernier résultat appliqué, null tant qu'aucun n'a été appliqué.</summary>
    public T? Current { get; private set; }

    /// <summary>Commence une nouvelle génération et retourne son numéro de version.</summary>
    public int Begin() => ++_version;

    /// <summary>
    /// Applique un résultat seulement s'il appartient à la dernière génération.
    /// Un résultat null est applicable comme les autres.
    /// </summary>
    /// <returns>Vrai si le résultat a été appliqué, faux s'il est périmé (jeté).</returns>
    public bool TryApply(int version, T? result)
    {
        if (version != _version)
            return false;
        Current = result;
        return true;
    }
}
