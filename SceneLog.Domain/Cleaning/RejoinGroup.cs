namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Groupe de morceaux recollés (ou une entrée seule). Le texte est déjà joint et
/// nettoyé des marqueurs lorsque le groupe compte plusieurs morceaux.
/// </summary>
/// <param name="Parts">Morceaux dans l'ordre, un ou plusieurs.</param>
/// <param name="Text">Texte de la ligne : brut pour un morceau seul, joint pour une chaîne.</param>
public sealed record RejoinGroup(IReadOnlyList<CleaningEntry> Parts, string Text);
