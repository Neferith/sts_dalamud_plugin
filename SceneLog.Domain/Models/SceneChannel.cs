namespace SceneLog.Domain.Models;

/// <summary>Canal de chat d'une entrée de scène.</summary>
public enum SceneChannel
{
    /// <summary>Canal /say.</summary>
    Say,
    /// <summary>Emote personnalisée (/em).</summary>
    Emote,
    /// <summary>Emote standard du jeu (/salute, /wave…).</summary>
    StandardEmote,
    /// <summary>Canal /yell.</summary>
    Yell,
    /// <summary>Canal /shout.</summary>
    Shout,
    /// <summary>Canal groupe (y compris cross-party).</summary>
    Party,
    /// <summary>Canal alliance.</summary>
    Alliance,
    /// <summary>Canal compagnie libre.</summary>
    FreeCompany,
    /// <summary>Canal linkshell (Ls1 à Ls8), index dans <see cref="SceneEntry.ChannelIndex"/>.</summary>
    Linkshell,
    /// <summary>Canal linkshell inter-serveurs (CrossLinkShell1 à 8), index dans <see cref="SceneEntry.ChannelIndex"/>.</summary>
    CrossLinkshell,
    /// <summary>Tell reçu.</summary>
    TellIncoming,
    /// <summary>Tell envoyé.</summary>
    TellOutgoing,
    /// <summary>Jet de dés du jeu (/random) uniquement. Les jets STS gardent leur canal d'origine.</summary>
    Random,

    /// <summary>Changement de lieu (lot 5.4) : séparateur « — Lieu — », jamais un message.</summary>
    PlaceChange,
}
