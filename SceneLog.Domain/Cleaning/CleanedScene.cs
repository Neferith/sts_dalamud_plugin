namespace SceneLog.Domain.Cleaning;

/// <summary>Résultat du nettoyage : lignes visibles et entrées masquées.</summary>
/// <param name="Lines">Lignes visibles, dans l'ordre des Id du premier morceau.</param>
/// <param name="Hidden">Entrées masquées, dans l'ordre des Id.</param>
public sealed record CleanedScene(
    IReadOnlyList<SceneLine> Lines,
    IReadOnlyList<HiddenEntry> Hidden);
