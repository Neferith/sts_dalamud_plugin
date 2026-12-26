using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SceneLog.Chat;

/// <summary>Type de payload extrait d'un SeString, sans type Dalamud.</summary>
public enum ChatPayloadKind
{
    /// <summary>TextPayload : porte du texte.</summary>
    Text,
    /// <summary>PlayerPayload : porte un nom de joueur et son monde.</summary>
    Player,
    /// <summary>IconPayload : porte une icône (réduite à ce que le mapping connaît).</summary>
    Icon,
}

/// <summary>Icône d'un IconPayload, réduite à ce que le mapping connaît.</summary>
public enum ChatIconKind
{
    /// <summary>Pas d'icône connue.</summary>
    None,
    /// <summary>Icône inter-mondes (BitmapFontIcon.CrossWorld) : rendue « @ » dans le texte.</summary>
    CrossWorld,
    /// <summary>Autre icône (dé, etc.) : ignorée dans le texte.</summary>
    Other,
}

/// <summary>Payload pur extrait dans le handler, car Dalamud réutilise IChatMessage.</summary>
public sealed record ChatPayloadDescriptor(
    ChatPayloadKind Kind,
    string Text = "",
    string? PlayerName = null,
    string? World = null,
    ChatIconKind Icon = ChatIconKind.None);

/// <summary>Joueur local extrait sur le fil du jeu.</summary>
public sealed record LocalPlayerDescriptor(string Name, string? HomeWorld, string? CurrentWorld);

/// <summary>Message de chat extrait, prêt pour le mapping pur.</summary>
public sealed record ChatMessageDescriptor(
    string ChatTypeName,
    bool SourceIsLocalPlayer,
    IReadOnlyList<ChatPayloadDescriptor> Sender,
    IReadOnlyList<ChatPayloadDescriptor> Message,
    LocalPlayerDescriptor LocalPlayer);

/// <summary>Résultat du mapping pur. IsLocal est déterminé ici, sans nouvelle comparaison dans l'enregistreur.</summary>
public sealed record MappedChatMessage(SceneChannel Channel, int? ChannelIndex, Speaker? Speaker, string Text, bool IsLocal);

/// <summary>Mapping pur d'un message vers une entrée de scène, selon les règles d'identité issues des relevés en jeu.</summary>
public static class ChatMessageMapper
{
    // Index explicites : les CrossLinkShell ne suivent pas les valeurs de XivChatType.
    private static readonly Dictionary<string, (SceneChannel Channel, int? Index)> Channels =
        new()
        {
            ["Say"] = (SceneChannel.Say, null),
            ["CustomEmote"] = (SceneChannel.Emote, null),
            ["StandardEmote"] = (SceneChannel.StandardEmote, null),
            ["Yell"] = (SceneChannel.Yell, null),
            ["Shout"] = (SceneChannel.Shout, null),
            ["Party"] = (SceneChannel.Party, null),
            ["CrossParty"] = (SceneChannel.Party, null),
            ["RandomNumber"] = (SceneChannel.Random, null),
            ["Alliance"] = (SceneChannel.Alliance, null),
            ["FreeCompany"] = (SceneChannel.FreeCompany, null),
            ["Ls1"] = (SceneChannel.Linkshell, 1),
            ["Ls2"] = (SceneChannel.Linkshell, 2),
            ["Ls3"] = (SceneChannel.Linkshell, 3),
            ["Ls4"] = (SceneChannel.Linkshell, 4),
            ["Ls5"] = (SceneChannel.Linkshell, 5),
            ["Ls6"] = (SceneChannel.Linkshell, 6),
            ["Ls7"] = (SceneChannel.Linkshell, 7),
            ["Ls8"] = (SceneChannel.Linkshell, 8),
            ["CrossLinkShell1"] = (SceneChannel.CrossLinkshell, 1),
            ["CrossLinkShell2"] = (SceneChannel.CrossLinkshell, 2),
            ["CrossLinkShell3"] = (SceneChannel.CrossLinkshell, 3),
            ["CrossLinkShell4"] = (SceneChannel.CrossLinkshell, 4),
            ["CrossLinkShell5"] = (SceneChannel.CrossLinkshell, 5),
            ["CrossLinkShell6"] = (SceneChannel.CrossLinkshell, 6),
            ["CrossLinkShell7"] = (SceneChannel.CrossLinkshell, 7),
            ["CrossLinkShell8"] = (SceneChannel.CrossLinkshell, 8),
            ["TellIncoming"] = (SceneChannel.TellIncoming, null),
            ["TellOutgoing"] = (SceneChannel.TellOutgoing, null),
        };

    /// <summary>Noms de types de chat à valider dans XivChatType au démarrage.</summary>
    public static IReadOnlyCollection<string> KnownChannelNames => Channels.Keys;

    /// <summary>Canal correspondant au type de chat, null s'il est ignoré.</summary>
    public static (SceneChannel Channel, int? Index)? MapChannel(string xivChatTypeName)
        => Channels.TryGetValue(xivChatTypeName, out var mapped) ? mapped : null;

    /// <summary>Mappe un message, ou retourne null si le canal est ignoré ou le texte vide.</summary>
    public static MappedChatMessage? Map(ChatMessageDescriptor message)
    {
        var channel = MapChannel(message.ChatTypeName);
        if (channel is null)
            return null;

        var text = TextSanitizer.Sanitize(BuildText(message.Message));
        if (text.Length == 0)
            return null;

        var (speaker, isLocal) = ResolveSpeaker(channel.Value.Channel, message);

        return new MappedChatMessage(
            channel.Value.Channel,
            channel.Value.Index,
            speaker,
            text,
            isLocal);
    }

    /// <summary>Locuteur et indicateur local selon les relevés en jeu.</summary>
    /// <remarks>TellOutgoing désigne le joueur local ; Random utilise SourceKind puis le premier joueur du message. Le Sender est ensuite prioritaire et IsLocal est déterminé ici, une seule fois.</remarks>
    private static (Speaker? Speaker, bool IsLocal) ResolveSpeaker(SceneChannel channel, ChatMessageDescriptor message)
    {
        var local = message.LocalPlayer;

        if (channel == SceneChannel.TellOutgoing)
            return (LocalSpeaker(local), true);

        if (channel == SceneChannel.Random)
        {
            if (message.SourceIsLocalPlayer)
                return (LocalSpeaker(local), true);

            var randomPlayer = FirstPlayer(message.Message);
            return randomPlayer is null
                ? (null, false)
                : (new Speaker(randomPlayer.PlayerName!, randomPlayer.World), false);
        }

        var senderPlayer = FirstPlayer(message.Sender);
        if (senderPlayer is not null)
            return (new Speaker(senderPlayer.PlayerName!, senderPlayer.World), false);

        var (senderName, senderWorld) = SenderIdentity(message.Sender);
        if (senderName.Length == 0)
            return (null, false);

        if (senderName == local.Name)
            return (LocalSpeaker(local), true);

        if (channel == SceneChannel.StandardEmote)
        {
            // Pour StandardEmote, le monde du Sender fait foi avant le PlayerPayload du message.
            if (senderWorld is not null)
                return (new Speaker(senderName, senderWorld), false);

            var match = message.Message.FirstOrDefault(p =>
                p.Kind == ChatPayloadKind.Player && p.PlayerName == senderName);
            if (match is not null)
                return (new Speaker(match.PlayerName!, match.World), false);
        }

        // Repli sur le monde courant si le Sender ne porte pas de monde.
        return (new Speaker(senderName, senderWorld ?? local.CurrentWorld), false);
    }

    private static Speaker LocalSpeaker(LocalPlayerDescriptor local) => new(local.Name, local.HomeWorld);

    private static ChatPayloadDescriptor? FirstPlayer(IReadOnlyList<ChatPayloadDescriptor> payloads)
        => payloads.FirstOrDefault(p => p.Kind == ChatPayloadKind.Player);

    /// <summary>Le texte avant l'icône CrossWorld forme le nom, celui d'après le monde ; les deux sont nettoyés.</summary>
    private static (string Name, string? World) SenderIdentity(IReadOnlyList<ChatPayloadDescriptor> sender)
    {
        var name = new StringBuilder();
        var world = new StringBuilder();
        var afterIcon = false;

        foreach (var p in sender)
        {
            if (p.Kind == ChatPayloadKind.Icon && p.Icon == ChatIconKind.CrossWorld)
            {
                afterIcon = true;
                continue;
            }

            if (p.Kind != ChatPayloadKind.Text)
                continue;

            (afterIcon ? world : name).Append(p.Text);
        }

        var cleanedName = TextSanitizer.Sanitize(name.ToString());
        var cleanedWorld = TextSanitizer.Sanitize(world.ToString());
        return (cleanedName, cleanedWorld.Length > 0 ? cleanedWorld : null);
    }

    /// <summary>CrossWorld devient « @ » pour séparer nom et monde ; les autres icônes et PlayerPayload sont ignorés.</summary>
    private static string BuildText(IReadOnlyList<ChatPayloadDescriptor> message)
    {
        var sb = new StringBuilder();
        foreach (var p in message)
        {
            switch (p.Kind)
            {
                case ChatPayloadKind.Text:
                    sb.Append(p.Text);
                    break;
                case ChatPayloadKind.Icon:
                    if (p.Icon == ChatIconKind.CrossWorld)
                        sb.Append('@');
                    break;
            }
        }

        return sb.ToString();
    }
}
