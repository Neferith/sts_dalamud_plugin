using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Ligne affichée par la vue lecture (lot 6.1). Une ligne visible vient de
/// <see cref="SceneLine"/> (texte nettoyé) ; une ligne masquée montre le texte BRUT
/// de l'entrée et sa raison.
/// </summary>
/// <param name="PositionId">Id de positionnement : premier SourceId d'une ligne visible, Id d'une entrée masquée.</param>
/// <param name="IsHidden">Indique une ligne masquée (grisée).</param>
/// <param name="Reason">Raison du masquage, null si visible.</param>
/// <param name="At">Horodatage (heure locale à l'affichage).</param>
/// <param name="Channel">Canal de l'entrée.</param>
/// <param name="DisplayName">Nom affiché, "" si sans objet (jamais de nom vide affiché).</param>
/// <param name="Text">Texte nettoyé (ligne visible) ou brut (ligne masquée).</param>
/// <param name="IsPlaceChange">Indique un séparateur de lieu (« — Lieu — »).</param>
/// <param name="SourceIds">Ids des entrées d'origine (tous, pour une ligne recollée — lot 6.2).</param>
/// <param name="Speaker">Locuteur (lot 6.2 : clé pour masquer la personne, renommer).</param>
public sealed record SceneDisplayRow(
    int PositionId,
    bool IsHidden,
    HiddenReason? Reason,
    DateTimeOffset At,
    SceneChannel Channel,
    string DisplayName,
    string Text,
    bool IsPlaceChange,
    IReadOnlyList<int> SourceIds,
    Speaker? Speaker);
