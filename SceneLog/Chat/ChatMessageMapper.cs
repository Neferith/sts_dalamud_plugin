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

/// <summary>
/// Payload extrait de façon synchrone dans le handler de chat (IChatMessage est réutilisé
/// par Dalamud : jamais conservé). Aucun type Dalamud : testable unitairement.
/// </summary>
/// <param name="Kind">Type de payload.</param>
/// <param name="Text">Texte du TextPayload, "" sinon.</param>
/// <param name="PlayerName">Nom du PlayerPayload, null sinon.</param>
/// <param name="World">Monde du PlayerPayload (nom extrait), null si inconnu ou sans objet.</param>
/// <param name="Icon">Icône de l'IconPayload, None sinon.</param>
public sealed record ChatPayloadDescriptor(
    ChatPayloadKind Kind,
    string Text = "",
    string? PlayerName = null,
    string? World = null,
    ChatIconKind Icon = ChatIconKind.None);

/// <summary>Joueur local, extrait sur le fil du jeu (IPlayerState).</summary>
/// <param name="Name">Nom du personnage (CharacterName).</param>
/// <param name="HomeWorld">Monde d'origine, null si inconnu.</param>
/// <param name="CurrentWorld">Monde courant, null si inconnu.</param>
public sealed record LocalPlayerDescriptor(string Name, string? HomeWorld, string? CurrentWorld);

/// <summary>Message de chat extrait, prêt pour le mapping pur.</summary>
/// <param name="ChatTypeName">Nom du type de chat (message.LogKind.ToString()).</param>
/// <param name="SourceIsLocalPlayer">SourceKind == LocalPlayer.</param>
/// <param name="Sender">Payloads de l'expéditeur affiché.</param>
/// <param name="Message">Payloads du message.</param>
/// <param name="LocalPlayer">Joueur local.</param>
public sealed record ChatMessageDescriptor(
    string ChatTypeName,
    bool SourceIsLocalPlayer,
    IReadOnlyList<ChatPayloadDescriptor> Sender,
    IReadOnlyList<ChatPayloadDescriptor> Message,
    LocalPlayerDescriptor LocalPlayer);

/// <summary>Résultat du mapping : l'entrée à transmettre à l'enregistreur.</summary>
/// <param name="Channel">Canal de la scène.</param>
/// <param name="ChannelIndex">Index du canal (linkshells), null si sans objet.</param>
/// <param name="Speaker">Locuteur, null si indéterminé.</param>
/// <param name="Text">Texte nettoyé (TextSanitizer).</param>
/// <param name="IsLocal">
/// True si le locuteur est le joueur local (le mapper le sait : SourceKind, TellOutgoing,
/// comparaison du nom du Sender après nettoyage). Transmis à la capture, jamais réécrit
/// sur disque, jamais recomparé dans l'enregistreur.
/// </param>
public sealed record MappedChatMessage(SceneChannel Channel, int? ChannelIndex, Speaker? Speaker, string Text, bool IsLocal);

/// <summary>
/// Mapping pur d'un message de chat vers une entrée de scène : canal, locuteur, texte.
/// Aucun type Dalamud — les règles d'identité issues des relevés en jeu y sont testées
/// unitairement. Le service <see cref="ChatCaptureService"/> fait l'extraction Dalamud.
/// </summary>
public static class ChatMessageMapper
{
    // Table de correspondance, explicite nom par nom : aucun calcul d'index —
    // CrossLinkShell1 vaut 37 mais CrossLinkShell2 à 8 valent 101 à 107.
    // Source unique pour MapChannel et KnownChannelNames (validation au démarrage).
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

    /// <summary>
    /// Noms de types de chat reconnus par <see cref="MapChannel"/>. Utilisés au démarrage
    /// pour vérifier que chaque nom existe encore dans XivChatType (Dalamud).
    /// </summary>
    public static IReadOnlyCollection<string> KnownChannelNames => Channels.Keys;

    /// <summary>
    /// Canal du plan (§ 3), par nom du type de chat (message.LogKind.ToString()).
    /// Null si ce type de chat est ignoré.
    /// </summary>
    public static (SceneChannel Channel, int? Index)? MapChannel(string xivChatTypeName)
        => Channels.TryGetValue(xivChatTypeName, out var mapped) ? mapped : null;

    /// <summary>
    /// Mappe un message extrait vers une entrée de scène. Null si le canal est ignoré
    /// ou si le texte est vide après nettoyage.
    /// </summary>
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

    /// <summary>
    /// Locuteur et flag « joueur local », dans l'ordre (règles issues des relevés solo
    /// et à plusieurs) : TellOutgoing → joueur local (le Sender affiché est le
    /// destinataire) ; Random → joueur local si SourceKind = LocalPlayer, sinon premier
    /// PlayerPayload de Message (null s'il n'y en a pas) ; PlayerPayload dans Sender ;
    /// sinon nom du Sender (textes avant l'icône CrossWorld éventuelle, nettoyés) :
    /// joueur local si le nom correspond (comparé après nettoyage), StandardEmote →
    /// monde du Sender s'il est porté par l'icône CrossWorld, sinon PlayerPayload de
    /// Message au même nom ; enfin nom + monde du Sender, ou CurrentWorld en dernier
    /// recours. Le flag IsLocal est posé ICI, une seule fois : l'enregistreur ne
    /// recompara jamais les noms.
    /// </summary>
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
            // Le Sender porte le monde (icône CrossWorld) : il fait foi, même si Message
            // contient un PlayerPayload.
            if (senderWorld is not null)
                return (new Speaker(senderName, senderWorld), false);

            var match = message.Message.FirstOrDefault(p =>
                p.Kind == ChatPayloadKind.Player && p.PlayerName == senderName);
            if (match is not null)
                return (new Speaker(match.PlayerName!, match.World), false);
        }

        // Monde du Sender s'il est connu (icône CrossWorld), sinon monde courant en dernier recours.
        return (new Speaker(senderName, senderWorld ?? local.CurrentWorld), false);
    }

    private static Speaker LocalSpeaker(LocalPlayerDescriptor local) => new(local.Name, local.HomeWorld);

    private static ChatPayloadDescriptor? FirstPlayer(IReadOnlyList<ChatPayloadDescriptor> payloads)
        => payloads.FirstOrDefault(p => p.Kind == ChatPayloadKind.Player);

    /// <summary>
    /// Nom et monde de l'expéditeur lus dans le Sender : textes avant l'icône CrossWorld
    /// éventuelle = nom, textes après = monde. Nettoyés (symbole d'équipe \uE0E1, \uE091…
    /// retiré). Monde null si absent.
    /// </summary>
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

    /// <summary>
    /// Texte du message, payload par payload : TextPayload → son texte ; icône CrossWorld →
    /// « @ » à sa place (sinon nom et monde seraient collés) ; autres icônes et PlayerPayload →
    /// rien (le nom est porté par le TextPayload voisin).
    /// </summary>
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
