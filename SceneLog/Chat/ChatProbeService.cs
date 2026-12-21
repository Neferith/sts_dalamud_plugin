using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace SceneLog.Chat;

/// <summary>
/// Sonde temporaire (lot 0, retirée au lot 3) qui journalise la structure brute
/// des messages de chat pour préparer le mapping du lot 3. Désactivée à chaque
/// chargement ; l'abonnement au chat n'existe que lorsqu'elle est active.
/// </summary>
public sealed class ChatProbeService : IDisposable
{
    private const string LogPrefix = "[SceneLog][probe]";

    private readonly IChatGui _chatGui;
    private readonly IPlayerState _playerState;
    private readonly IPluginLog _log;
    private bool _isActive;

    /// <summary>Initialise la sonde. Celle-ci reste inactive jusqu'à <see cref="Toggle"/>.</summary>
    /// <param name="chatGui">Service de chat Dalamud.</param>
    /// <param name="playerState">État du joueur local.</param>
    /// <param name="log">Journal Dalamud.</param>
    public ChatProbeService(IChatGui chatGui, IPlayerState playerState, IPluginLog log)
    {
        _chatGui = chatGui;
        _playerState = playerState;
        _log = log;
    }

    /// <summary>Indique si la sonde est actuellement active.</summary>
    public bool IsActive => _isActive;

    /// <summary>Active ou désactive la sonde.</summary>
    public void Toggle()
    {
        if (_isActive) Deactivate();
        else Activate();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_isActive) Deactivate();
    }

    private void Activate()
    {
        _isActive = true;
        _chatGui.ChatMessageUnhandled += OnChatMessage;
        LogPlayerState();
        _log.Information("{0} Sonde activée.", LogPrefix);
    }

    private void Deactivate()
    {
        _isActive = false;
        _chatGui.ChatMessageUnhandled -= OnChatMessage;
        _log.Information("{0} Sonde désactivée.", LogPrefix);
    }

    private void LogPlayerState()
    {
        try
        {
            // Extraction synchrone immédiate.
            var characterName = _playerState.CharacterName;
            var homeWorld = _playerState.HomeWorld.ValueNullable?.Name.ExtractText();
            var currentWorld = _playerState.CurrentWorld.ValueNullable?.Name.ExtractText();

            _log.Information("{0} Joueur local : CharacterName={1} HomeWorld={2} CurrentWorld={3}",
                LogPrefix, Quote(characterName), Quote(homeWorld), Quote(currentWorld));
        }
        catch (Exception ex)
        {
            _log.Error(ex, "{0} Impossible de lire l'état du joueur.", LogPrefix);
        }
    }

    private void OnChatMessage(IChatMessage message)
    {
        try
        {
            var logKind = message.LogKind;
            if (!IsProbeChannel(logKind)) return;

            // IChatMessage est réutilisé par Dalamud : tout extraire de façon
            // synchrone ici, avant le moindre log, et ne jamais conserver l'objet.
            var timestamp = message.Timestamp;
            var sourceKind = Convert.ToString(message.SourceKind) ?? "null";
            var targetKind = Convert.ToString(message.TargetKind) ?? "null";
            var senderText = EscapePrivateUse(message.Sender.TextValue);
            var messageText = EscapePrivateUse(message.Message.TextValue);
            var senderPayloads = DumpPayloads(message.Sender);
            var messagePayloads = DumpPayloads(message.Message);

            _log.Information("{0} Type={1} ({2}) Timestamp={3} SourceKind={4} TargetKind={5}",
                LogPrefix, logKind, (int)logKind, timestamp, sourceKind, targetKind);
            _log.Information("{0}   Sender.TextValue=\"{1}\"", LogPrefix, senderText);
            foreach (var line in senderPayloads)
                _log.Information("{0}   Sender payload : {1}", LogPrefix, line);
            _log.Information("{0}   Message.TextValue=\"{1}\"", LogPrefix, messageText);
            foreach (var line in messagePayloads)
                _log.Information("{0}   Message payload : {1}", LogPrefix, line);
        }
        catch (Exception ex)
        {
            // Ne jamais laisser remonter une exception du handler, et ne pas
            // journaliser le texte du message en cas d'erreur.
            _log.Error(ex, "{0} Exception dans le handler (texte non journalisé).", LogPrefix);
        }
    }

    /// <summary>
    /// Canaux sondés : uniquement ceux du plan (§ 3). Switch explicite sur les
    /// noms, aucun calcul d'index (CrossLinkShell1 = 37, CrossLinkShell2..8 = 101..107).
    /// </summary>
    private static bool IsProbeChannel(XivChatType type) => type switch
    {
        XivChatType.Say or
        XivChatType.CustomEmote or
        XivChatType.StandardEmote or
        XivChatType.Yell or
        XivChatType.Shout or
        XivChatType.Party or
        XivChatType.CrossParty or
        XivChatType.RandomNumber or
        XivChatType.Alliance or
        XivChatType.FreeCompany or
        XivChatType.Ls1 or XivChatType.Ls2 or XivChatType.Ls3 or XivChatType.Ls4 or
        XivChatType.Ls5 or XivChatType.Ls6 or XivChatType.Ls7 or XivChatType.Ls8 or
        XivChatType.CrossLinkShell1 or XivChatType.CrossLinkShell2 or XivChatType.CrossLinkShell3 or
        XivChatType.CrossLinkShell4 or XivChatType.CrossLinkShell5 or XivChatType.CrossLinkShell6 or
        XivChatType.CrossLinkShell7 or XivChatType.CrossLinkShell8 or
        XivChatType.TellIncoming or XivChatType.TellOutgoing => true,
        _ => false,
    };

    private static List<string> DumpPayloads(SeString seString)
    {
        var lines = new List<string>();
        foreach (var payload in seString.Payloads)
            lines.Add(DescribePayload(payload));
        return lines;
    }

    private static string DescribePayload(Payload payload) => payload switch
    {
        PlayerPayload p => "PlayerPayload { PlayerName=" + Quote(p.PlayerName)
            + ", World=" + Quote(p.World.ValueNullable?.Name.ExtractText()) + " }",
        TextPayload t => "TextPayload { Text=" + Quote(t.Text) + " }",
        IconPayload i => "IconPayload { Icon=" + i.Icon + " }",
        _ => payload.Type + " " + payload,
    };

    /// <summary>Formate un texte entre guillemets, échappé, ou "null".</summary>
    private static string Quote(string? text)
        => text is null ? "null" : "\"" + EscapePrivateUse(text) + "\"";

    /// <summary>Écrit les caractères privés du jeu (U+E000–U+F8FF) sous la forme \uXXXX.</summary>
    private static string EscapePrivateUse(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c >= '\uE000' && c <= '\uF8FF')
                sb.Append("\\u").Append(((int)c).ToString("X4"));
            else
                sb.Append(c);
        }
        return sb.ToString();
    }
}
