using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Une ligne visible de la vue nettoyée.</summary>
/// <param name="SourceIds">Ids des entrées d'origine (plusieurs si recollée), dans l'ordre.</param>
/// <param name="At">Horodatage du premier morceau.</param>
/// <param name="Channel">Canal du premier morceau.</param>
/// <param name="Speaker">Locuteur du premier morceau, null s'il est indeterminé.</param>
/// <param name="DisplayName">Nom affiché : alias s'il existe, sinon Name, sinon chaîne vide.</param>
/// <param name="Text">Texte nettoyé.</param>
/// <param name="IsRoll">Indique un jet (Random ou texte commençant par « [STS] »).</param>
/// <param name="IsShortened">Indique qu'au moins un message a été raccourci par le nettoyage HRP.</param>
public sealed record SceneLine(
    IReadOnlyList<int> SourceIds,
    DateTimeOffset At,
    SceneChannel Channel,
    Speaker? Speaker,
    string DisplayName,
    string Text,
    bool IsRoll,
    bool IsShortened = false);
