namespace SceneLog.Domain.Cleaning;

/// <summary>Raison pour laquelle une entrée est masquée dans la vue nettoyée.</summary>
public enum HiddenReason
{
    /// <summary>Choix manuel de masquage.</summary>
    Manual,
    /// <summary>Participant exclu.</summary>
    ExcludedSpeaker,
    /// <summary>Canal exclu de la scène.</summary>
    ExcludedChannel,
    /// <summary>Hors personnage (HRP).</summary>
    OutOfCharacter,
    /// <summary>Jet masqué car l'option « garder les jets » est désactivée.</summary>
    RollsDisabled,

    /// <summary>Changement de lieu sans aucune ligne visible après lui (avant le suivant ou la fin).</summary>
    OrphanPlaceChange,

    /// <summary>Changement de lieu dont le lieu est déjà le dernier affiché.</summary>
    DuplicatePlaceChange,
}
