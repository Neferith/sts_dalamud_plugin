namespace SceneLog.Players;

/// <summary>Candidat pur à ajouter aux participants, sans référence aux objets du jeu ni sauvegarde avant choix.</summary>
public sealed record PlayerCandidate(string Name, string? World, float? Distance);
