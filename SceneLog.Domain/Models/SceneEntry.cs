namespace SceneLog.Domain.Models;

/// <summary>
/// Une ligne brute enregistrée dans une scène. Immuable : une ligne enregistrée
/// n'est jamais modifiée, le nettoyage est une vue calculée.
/// </summary>
/// <param name="Id">Identifiant croissant, unique dans la scène.</param>
/// <param name="At">Horodatage du message.</param>
/// <param name="Channel">Canal du message.</param>
/// <param name="ChannelIndex">Index du canal (linkshell 1-8), null si sans objet.</param>
/// <param name="Speaker">Locuteur, null si indeterminé (ex. /random).</param>
/// <param name="Text">Texte brut du message.</param>
public sealed record SceneEntry(
    int Id,
    DateTimeOffset At,
    SceneChannel Channel,
    int? ChannelIndex,
    Speaker? Speaker,
    string Text);
