namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Groupe de morceaux recollés ou entrée seule. Le texte est joint et nettoyé des
/// marqueurs pour un groupe multiple.
/// </summary>
/// <param name="Parts">Morceaux dans l'ordre, un ou plusieurs.</param>
/// <param name="Text">Texte de la ligne : brut pour un morceau seul, joint pour une chaîne.</param>
public sealed record RejoinGroup(IReadOnlyList<CleaningEntry> Parts, string Text);
