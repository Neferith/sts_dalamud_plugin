using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// État de travail mutable d'une entrée dans le pipeline de nettoyage.
/// Ne fait que porter l'état : la scène et les entrées d'origine ne sont jamais modifiées.
/// </summary>
public sealed class CleaningEntry
{
    /// <summary>Initialise l'état de travail d'une entrée.</summary>
    /// <param name="entry">Entrée d'origine (immuable).</param>
    /// <param name="isRoll">Indique un jet.</param>
    public CleaningEntry(SceneEntry entry, bool isRoll)
    {
        Entry = entry;
        Text = entry.Text;
        IsRoll = isRoll;
    }

    /// <summary>Entrée d'origine, immuable.</summary>
    public SceneEntry Entry { get; }

    /// <summary>Texte courant (nettoyé par les étapes). Initialisé au texte brut.</summary>
    public string Text { get; set; }

    /// <summary>Indique un jet (Random ou « [STS] »).</summary>
    public bool IsRoll { get; }

    /// <summary>Indique que l'entrée est masquée.</summary>
    public bool IsHidden { get; private set; }

    /// <summary>Raison du masquage, null si visible.</summary>
    public HiddenReason? Reason { get; private set; }

    /// <summary>
    /// Choix manuel « Show » : garde le texte brut, saute les étapes de masquage
    /// automatique (participants exclus, canaux exclus, jets, HRP),
    /// mais la ligne peut être recollée.
    /// </summary>
    public bool ForceShow { get; set; }

    /// <summary>
    /// Segments du texte brut à retirer (HRP), en positions relatives au texte d'origine.
    /// </summary>
    public List<(int Start, int Length)> Removals { get; } = [];

    /// <summary>Masque l'entrée avec une raison.</summary>
    public void Hide(HiddenReason reason)
    {
        IsHidden = true;
        Reason = reason;
    }
}
