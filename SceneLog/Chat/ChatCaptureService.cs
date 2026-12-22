using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.Chat;

/// <summary>
/// Capture les messages de chat et les transmet à l'enregistreur. Abonné à
/// <see cref="IChatGui.ChatMessageUnhandled"/> (ignore ce qu'un autre plugin a masqué),
/// désabonné au <see cref="Dispose"/>. Extraction 100 % synchrone dans le handler :
/// IChatMessage est réutilisé par Dalamud, rien n'est conservé ni passé à une tâche.
/// Aucune I/O. Les règles de mapping vivent dans <see cref="ChatMessageMapper"/>,
/// sans type Dalamud et testées unitairement. Une exception du handler ne remonte
/// jamais et ne journalise pas le texte du message.
/// </summary>
public sealed class ChatCaptureService : IDisposable
{
    private readonly IChatGui _chatGui;
    private readonly IPlayerState _playerState;
    private readonly SceneRecorder _recorder;
    private readonly Func<IReadOnlyCollection<SceneChannel>> _enabledChannels;
    private readonly Func<string?> _gamePlace;
    private readonly IPluginLog _log;

    /// <summary>Initialise la capture et s'abonne au chat.</summary>
    /// <param name="chatGui">Service de chat Dalamud.</param>
    /// <param name="playerState">État du joueur local.</param>
    /// <param name="recorder">Enregistreur destinataire des entrées.</param>
    /// <param name="enabledChannels">Canaux capturés (configuration), relu à chaque message.</param>
    /// <param name="gamePlace">Lieu du jeu (cache du plugin, mis à jour au changement de zone), relu à chaque message.</param>
    /// <param name="log">Journal Dalamud.</param>
    public ChatCaptureService(
        IChatGui chatGui,
        IPlayerState playerState,
        SceneRecorder recorder,
        Func<IReadOnlyCollection<SceneChannel>> enabledChannels,
        Func<string?> gamePlace,
        IPluginLog log)
    {
        _chatGui = chatGui;
        _playerState = playerState;
        _recorder = recorder;
        _enabledChannels = enabledChannels;
        _gamePlace = gamePlace;
        _log = log;

        _chatGui.ChatMessageUnhandled += OnChatMessage;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _chatGui.ChatMessageUnhandled -= OnChatMessage;
    }

    private void OnChatMessage(IChatMessage message)
    {
        try
        {
            // Type de chat et canaux actifs vérifiés AVANT d'extraire Sender et Message.
            var channel = ChatMessageMapper.MapChannel(message.LogKind.ToString());
            if (channel is null)
                return;

            if (!_enabledChannels().Contains(channel.Value.Channel))
                return;

            // Extraction synchrone immédiate : tout est lu ici, avant le moindre appel externe.
            var mapped = ChatMessageMapper.Map(Extract(message));
            if (mapped is null)
                return;

            // Le lieu du jeu est lu dans le cache du plugin (mis à jour au changement
            // de zone) : aucune lecture de table à chaque message.
            _recorder.Capture(mapped.Channel, mapped.ChannelIndex, mapped.Speaker, mapped.Text, mapped.IsLocal, _gamePlace());
        }
        catch (Exception ex)
        {
            // Ne jamais laisser remonter une exception du handler, et ne pas journaliser
            // le texte du message.
            _log.Error(ex, "[SceneLog] Exception dans le handler de chat (texte non journalisé).");
        }
    }

    private ChatMessageDescriptor Extract(IChatMessage message)
    {
        var local = new LocalPlayerDescriptor(
            Name: _playerState.CharacterName ?? string.Empty,
            HomeWorld: _playerState.HomeWorld.ValueNullable?.Name.ExtractText(),
            CurrentWorld: _playerState.CurrentWorld.ValueNullable?.Name.ExtractText());

        return new ChatMessageDescriptor(
            ChatTypeName: message.LogKind.ToString(),
            SourceIsLocalPlayer: message.SourceKind == XivChatRelationKind.LocalPlayer,
            Sender: ExtractPayloads(message.Sender),
            Message: ExtractPayloads(message.Message),
            LocalPlayer: local);
    }

    private static List<ChatPayloadDescriptor> ExtractPayloads(SeString seString)
    {
        var payloads = new List<ChatPayloadDescriptor>();
        foreach (var payload in seString.Payloads)
        {
            switch (payload)
            {
                case PlayerPayload player:
                    payloads.Add(new ChatPayloadDescriptor(
                        ChatPayloadKind.Player,
                        PlayerName: player.PlayerName,
                        World: player.World.ValueNullable?.Name.ExtractText()));
                    break;
                case IconPayload icon:
                    payloads.Add(new ChatPayloadDescriptor(
                        ChatPayloadKind.Icon,
                        Icon: icon.Icon == BitmapFontIcon.CrossWorld ? ChatIconKind.CrossWorld : ChatIconKind.Other));
                    break;
                case ITextProvider textProvider:
                    // Tout payload portant du texte lisible (TextPayload, AutoTranslatePayload,
                    // NewLinePayload, SeHyphenPayload…) devient un descripteur Text.
                    payloads.Add(new ChatPayloadDescriptor(ChatPayloadKind.Text, Text: textProvider.Text ?? string.Empty));
                    break;
                // Autres payloads : ignorés.
            }
        }

        return payloads;
    }
}
