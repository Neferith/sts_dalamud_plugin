using SceneLog.Domain.Models;
using System;
using System.Collections.Generic;

namespace SceneLog;

/// <summary>Données de configuration pures, persistées par <see cref="Configuration"/>.</summary>
public class SceneSettings
{
    /// <summary>Durée du tampon en minutes. Bornée entre 0 et 60 à la lecture via <see cref="GetClampedBufferMinutes"/>.</summary>
    public int BufferMinutes { get; set; } = 10;

    /// <summary>Canaux sauvegardés, null si jamais réglés. La valeur initiale null est requise : Newtonsoft ajoute aux collections déjà initialisées lors de la relecture, ce qui ferait réapparaître les canaux décochés.</summary>
    public HashSet<SceneChannel>? EnabledChannels { get; set; }

    /// <summary>Options de nettoyage appliquées aux nouvelles scènes.</summary>
    public CleaningOptions Cleaning { get; set; } = new();

    /// <summary>Rappel « prévenir les autres joueurs » déjà vu (fermé par le joueur).</summary>
    public bool ReminderSeen { get; set; }

    /// <summary>Dernier dossier d'enregistrement d'un export, null si jamais choisi.</summary>
    public string? LastExportDirectory { get; set; }

    /// <summary>Canaux capturés par défaut.</summary>
    public static HashSet<SceneChannel> DefaultEnabledChannels() => new()
    {
        SceneChannel.Say,
        SceneChannel.Emote,
        SceneChannel.StandardEmote,
        SceneChannel.Yell,
        SceneChannel.Party,
        SceneChannel.Random,
    };

    /// <summary>Canaux actifs : la liste sauvegardée, même vide, sinon les défauts. Ne pas modifier la liste retournée.</summary>
    public HashSet<SceneChannel> GetEnabledChannels() => EnabledChannels ?? DefaultEnabledChannels();

    /// <summary>Durée du tampon bornée entre 0 et 60 minutes, pour la création du SceneRecorder.</summary>
    public int GetClampedBufferMinutes() => Math.Clamp(BufferMinutes, 0, 60);

    /// <summary>Retourne une nouvelle liste, car la capture la lit à chaque message et ne doit jamais voir une modification en cours.</summary>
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
