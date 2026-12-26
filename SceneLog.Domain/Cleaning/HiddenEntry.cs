namespace SceneLog.Domain.Cleaning;

/// <summary>Une entrée masquée dans la vue nettoyée.</summary>
/// <param name="Id">Id de l'entrée d'origine.</param>
/// <param name="Reason">Raison du masquage.</param>
public sealed record HiddenEntry(int Id, HiddenReason Reason);
