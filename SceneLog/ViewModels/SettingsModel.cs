using SceneLog.Domain.Models;
using SceneLog.Resources;
using System.Collections.Generic;

namespace SceneLog.ViewModels;

/// <summary>Case à cocher d'un canal dans les réglages (lot 8.2).</summary>
/// <param name="Channel">Canal concerné.</param>
/// <param name="Label">Libellé affiché.</param>
public sealed record ChannelCheckbox(SceneChannel Channel, string Label);

/// <summary>Groupe de canaux des réglages, affiché en colonne.</summary>
/// <param name="Title">Sous-titre du groupe (#B9B9C2).</param>
/// <param name="Channels">Cases du groupe.</param>
public sealed record ChannelGroup(string Title, IReadOnlyList<ChannelCheckbox> Channels);

/// <summary>
/// Groupes de canaux des réglages (lot 8.2), en trois colonnes : « Autour de vous »,
/// « Groupes », « Privé ». TOUT canal de <see cref="SceneChannel"/> sauf PlaceChange
/// doit figurer dans un groupe, une seule fois — un canal ajouté à l'enum sans être
/// ajouté ici fait échouer SettingsModelTests. Logique pure, testable sans ImGui.
/// </summary>
public static class SettingsModel
{
    /// <summary>Les trois groupes de canaux, dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<ChannelGroup> ChannelGroups { get; } =
    [
        new ChannelGroup(Strings.GroupAroundLabel,
        [
            new ChannelCheckbox(SceneChannel.Say, Strings.ChannelLabel(SceneChannel.Say)),
            new ChannelCheckbox(SceneChannel.Emote, Strings.ChannelLabel(SceneChannel.Emote)),
            new ChannelCheckbox(SceneChannel.StandardEmote, Strings.ChannelLabel(SceneChannel.StandardEmote)),
            new ChannelCheckbox(SceneChannel.Yell, Strings.ChannelLabel(SceneChannel.Yell)),
            new ChannelCheckbox(SceneChannel.Shout, Strings.ChannelLabel(SceneChannel.Shout)),
            new ChannelCheckbox(SceneChannel.Random, Strings.ChannelLabel(SceneChannel.Random)),
        ]),
        new ChannelGroup(Strings.GroupGroupsLabel,
        [
            new ChannelCheckbox(SceneChannel.Party, Strings.ChannelLabel(SceneChannel.Party)),
            new ChannelCheckbox(SceneChannel.Alliance, Strings.ChannelLabel(SceneChannel.Alliance)),
            new ChannelCheckbox(SceneChannel.FreeCompany, Strings.ChannelLabel(SceneChannel.FreeCompany)),
            new ChannelCheckbox(SceneChannel.Linkshell, Strings.LinkshellShortLabel),
            new ChannelCheckbox(SceneChannel.CrossLinkshell, Strings.CrossLinkshellShortLabel),
        ]),
        new ChannelGroup(Strings.GroupPrivateLabel,
        [
            new ChannelCheckbox(SceneChannel.TellIncoming, Strings.ChannelLabel(SceneChannel.TellIncoming)),
            new ChannelCheckbox(SceneChannel.TellOutgoing, Strings.ChannelLabel(SceneChannel.TellOutgoing)),
        ]),
    ];
}
