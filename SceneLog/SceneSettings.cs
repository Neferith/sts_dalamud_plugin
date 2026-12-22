using SceneLog.Domain.Models;
using System;
using System.Collections.Generic;

namespace SceneLog;

/// <summary>
/// Données de configuration pures, sans type Dalamud : testables unitairement.
/// <see cref="Configuration"/> y ajoute la persistance Dalamud.
/// </summary>
public class SceneSettings
{
    /// <summary>Durée du tampon en minutes. Bornée entre 0 et 60 à la lecture via <see cref="GetClampedBufferMinutes"/>.</summary>
    public int BufferMinutes { get; set; } = 10;

    /// <summary>
    /// Canaux capturés sauvegardés, <c>null</c> = jamais réglé (les défauts s'appliquent alors).
    /// Initialisée à <c>null</c> volontairement : Dalamud relit la configuration avec Newtonsoft
    /// (ObjectCreationHandling.Auto), qui AJOUTE aux collections déjà initialisées, même avec un
    /// setter — un canal décoché réapparaîtrait après rechargement. Lire via <see cref="GetEnabledChannels"/>.
    /// </summary>
    public HashSet<SceneChannel>? EnabledChannels { get; set; }

    /// <summary>Options de nettoyage appliquées aux nouvelles scènes.</summary>
    public CleaningOptions Cleaning { get; set; } = new();

    /// <summary>Rappel « prévenir les autres joueurs » déjà vu (fermé par le joueur).</summary>
    public bool ReminderSeen { get; set; }

    /// <summary>Dernier dossier d'enregistrement d'un export (lot 7.2). Null = jamais choisi.</summary>
    public string? LastExportDirectory { get; set; }

    /// <summary>Canaux capturés par défaut (plan § 3).</summary>
    public static HashSet<SceneChannel> DefaultEnabledChannels() => new()
    {
        SceneChannel.Say,
        SceneChannel.Emote,
        SceneChannel.StandardEmote,
        SceneChannel.Yell,
        SceneChannel.Party,
        SceneChannel.Random,
    };

    /// <summary>
    /// Canaux actifs : la liste sauvegardée si elle existe — même vide, une liste vide reste
    /// vide —, sinon les défauts. La liste retournée ne doit pas être modifiée.
    /// </summary>
    public HashSet<SceneChannel> GetEnabledChannels() => EnabledChannels ?? DefaultEnabledChannels();

    /// <summary>Durée du tampon bornée entre 0 et 60 minutes, pour la création du SceneRecorder.</summary>
    public int GetClampedBufferMinutes() => Math.Clamp(BufferMinutes, 0, 60);

    /// <summary>
    /// Retourne une NOUVELLE liste de canaux avec le canal activé ou désactivé — jamais
    /// de modification en place : la capture lit <see cref="GetEnabledChannels"/> à chaque
    /// message et ne doit jamais voir une liste en cours de modification. Si la liste
    /// sauvegardée est null (jamais réglé), les défauts sont matérialisés.
    /// </summary>
    public HashSet<SceneChannel> WithChannel(SceneChannel channel, bool enabled)
    {
        var updated = new HashSet<SceneChannel>(GetEnabledChannels());
        if (enabled)
            updated.Add(channel);
        else
            updated.Remove(channel);
        return updated;
    }
}
