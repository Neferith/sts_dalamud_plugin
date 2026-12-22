namespace SceneLog.Players;

/// <summary>
/// Candidat à ajouter aux participants d'une scène : copie pure (nom, monde, distance),
/// sans aucune référence aux objets du jeu. Rien n'est sauvegardé tant que la personne
/// n'est pas choisie.
/// </summary>
/// <param name="Name">Nom du personnage.</param>
/// <param name="World">Monde d'origine, null si inconnu.</param>
/// <param name="Distance">Distance au joueur local, null si inconnue (équipe).</param>
public sealed record PlayerCandidate(string Name, string? World, float? Distance);
