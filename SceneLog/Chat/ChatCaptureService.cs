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

/// <summary>Capture synchrone les messages de chat sans I/O ni conservation des objets Dalamud.</summary>
/// <remarks>Les exceptions sont contenues et le texte des messages n'est jamais journalisé.</remarks>
public sealed class ChatCaptureService : IDisposable
{
    private readonly IChatGui _chatGui;
    private readonly IPlayerState _playerState;
    private readonly SceneRecorder _recorder;
    private readonly Func<IReadOnlyCollection<SceneChannel>> _enabledChannels;
    private readonly Func<string?> _gamePlace;
    private readonly IPluginLog _log;

    /// <summary>Initialise la capture et s'abonne au chat.</summary>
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
            // Filtrer les canaux ignorés évite toute extraction de payloads.
            var channel = ChatMessageMapper.MapChannel(message.LogKind.ToString());
            if (channel is null)
                return;

            if (!_enabledChannels().Contains(channel.Value.Channel))
                return;

            var mapped = ChatMessageMapper.Map(Extract(message));
            if (mapped is null)
                return;

            // Le cache évite une lecture de table pour chaque message.
            _recorder.Capture(mapped.Channel, mapped.ChannelIndex, mapped.Speaker, mapped.Text, mapped.IsLocal, _gamePlace());
        }
        catch (Exception ex)
        {
            // Ne jamais faire remonter l'exception ni journaliser le texte du message.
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
                    // Conserver aussi les traductions, sauts de ligne et traits d'union.
                    payloads.Add(new ChatPayloadDescriptor(ChatPayloadKind.Text, Text: textProvider.Text ?? string.Empty));
                    break;
            }
        }

        return payloads;
    }
}
