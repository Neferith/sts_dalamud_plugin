namespace SceneLog.Domain.Export;

/// <summary>
/// Garde « seul le DERNIER résultat est affiché » (lot 7.2) : chaque génération
/// reprend un numéro de version ; un résultat périmé (option changée pendant la
/// génération, autre scène) est jeté. Classe pure, testée sans Dalamud ni ImGui.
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
    /// Applique un résultat SEULEMENT s'il appartient à la dernière génération commencée.
    /// Un résultat null (scène supprimée) est applicable comme les autres.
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
