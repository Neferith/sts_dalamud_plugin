using FluentAssertions;
using SceneLog.Chat;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Chat;

/// <summary>
/// Tests du mapping pur des messages de chat (aucun type Dalamud), avec les structures
/// issues des relevés en jeu. Noms inventés, jamais ceux des relevés.
/// </summary>
public sealed class ChatMessageMapperTests
{
    // Joueur local inventé.
    private static readonly LocalPlayerDescriptor Local = new("Lia Corven", "Cerberus", "Cerberus");

    private static ChatPayloadDescriptor Text(string text)
        => new(ChatPayloadKind.Text, Text: text);

    private static ChatPayloadDescriptor Player(string name, string? world)
        => new(ChatPayloadKind.Player, PlayerName: name, World: world);

    private static ChatPayloadDescriptor Icon(ChatIconKind icon)
        => new(ChatPayloadKind.Icon, Icon: icon);

    private static ChatMessageDescriptor Message(
        string chatType,
        IReadOnlyList<ChatPayloadDescriptor> sender,
        IReadOnlyList<ChatPayloadDescriptor> message,
        bool sourceIsLocalPlayer = false)
        => new(chatType, sourceIsLocalPlayer, sender, message, Local);

    // ---------------------------------------------------------------- Canaux (plan § 3)

    [Theory]
    [InlineData("Say", SceneChannel.Say)]
    [InlineData("CustomEmote", SceneChannel.Emote)]
    [InlineData("StandardEmote", SceneChannel.StandardEmote)]
    [InlineData("Yell", SceneChannel.Yell)]
    [InlineData("Shout", SceneChannel.Shout)]
    [InlineData("Party", SceneChannel.Party)]
    [InlineData("CrossParty", SceneChannel.Party)]
    [InlineData("RandomNumber", SceneChannel.Random)]
    [InlineData("Alliance", SceneChannel.Alliance)]
    [InlineData("FreeCompany", SceneChannel.FreeCompany)]
    [InlineData("TellIncoming", SceneChannel.TellIncoming)]
    [InlineData("TellOutgoing", SceneChannel.TellOutgoing)]
    public void MapChannel_StandardChannels(string name, SceneChannel expected)
    {
        var mapped = ChatMessageMapper.MapChannel(name);

        mapped.Should().NotBeNull();
        mapped!.Value.Channel.Should().Be(expected);
        mapped.Value.Index.Should().BeNull();
    }

    [Theory]
    [InlineData("Ls1", 1)]
    [InlineData("Ls2", 2)]
    [InlineData("Ls3", 3)]
    [InlineData("Ls4", 4)]
    [InlineData("Ls5", 5)]
    [InlineData("Ls6", 6)]
    [InlineData("Ls7", 7)]
    [InlineData("Ls8", 8)]
    public void MapChannel_Linkshells_OneByOne(string name, int expectedIndex)
    {
        var mapped = ChatMessageMapper.MapChannel(name);

        mapped.Should().NotBeNull();
        mapped!.Value.Channel.Should().Be(SceneChannel.Linkshell);
        mapped.Value.Index.Should().Be(expectedIndex);
    }

    // Piège connu : CrossLinkShell1 = 37 mais CrossLinkShell2..8 = 101..107.
    // Un calcul d'index (type - 37 + 1) donnerait 65 pour le 2 : d'où ce test un par un.
    [Theory]
    [InlineData("CrossLinkShell1", 1)]
    [InlineData("CrossLinkShell2", 2)]
    [InlineData("CrossLinkShell3", 3)]
    [InlineData("CrossLinkShell4", 4)]
    [InlineData("CrossLinkShell5", 5)]
    [InlineData("CrossLinkShell6", 6)]
    [InlineData("CrossLinkShell7", 7)]
    [InlineData("CrossLinkShell8", 8)]
    public void MapChannel_CrossLinkshells_OneByOne(string name, int expectedIndex)
    {
        var mapped = ChatMessageMapper.MapChannel(name);

        mapped.Should().NotBeNull();
        mapped!.Value.Channel.Should().Be(SceneChannel.CrossLinkshell);
        mapped.Value.Index.Should().Be(expectedIndex);
    }

    [Theory]
    [InlineData("Damage")]
    [InlineData("SystemMessage")]
    [InlineData("999")]
    [InlineData("")]
    public void MapChannel_UnknownType_ReturnsNull(string name)
    {
        ChatMessageMapper.MapChannel(name).Should().BeNull();
    }

    // ---------------------------------------------------------------- Identité (relevés à plusieurs)

    [Fact]
    public void Say_PlayerPayloadInSender_SpeakerFromPayload()
    {
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Player("Aria Volte", "Ragnarok")],
            [Text("Bonsoir.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
        mapped.Channel.Should().Be(SceneChannel.Say);
        mapped.Text.Should().Be("Bonsoir.");
    }

    [Fact]
    public void Say_LocalPlayer_TextPayloadOnly_SpeakerIsLocalPlayer()
    {
        // Relevé solo : le joueur local n'a pas de PlayerPayload, un seul TextPayload.
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Text("Lia Corven")],
            [Text("Bonjour !")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
    }

    [Fact]
    public void Party_LocalPlayer_TeamSymbolBeforeName_ComparedAfterCleaning()
    {
        // Relevé à plusieurs : en équipe, le nom du joueur local est précédé d'un symbole.
        var mapped = ChatMessageMapper.Map(Message("Party",
            [Text("\uE0E1"), Text("Lia Corven")],
            [Text("On y va ?")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
        mapped.Channel.Should().Be(SceneChannel.Party);
    }

    [Fact]
    public void Party_OtherPlayer_PlayerPayloadThenSymbol_SpeakerFromPayload()
    {
        var mapped = ChatMessageMapper.Map(Message("Party",
            [Player("Aria Volte", "Ragnarok"), Text("\uE091"), Text("Aria Volte")],
            [Text("Je suis prête.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
    }

    [Fact]
    public void CustomEmote_PlayerPayloadInSender_SpeakerFromPayload()
    {
        var mapped = ChatMessageMapper.Map(Message("CustomEmote",
            [Player("Aria Volte", "Ragnarok")],
            [Text(" pose son arme.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
        mapped.Channel.Should().Be(SceneChannel.Emote);
    }

    [Fact]
    public void TellIncoming_PlayerPayloadInSender_SpeakerFromPayload()
    {
        var mapped = ChatMessageMapper.Map(Message("TellIncoming",
            [Player("Aria Volte", "Ragnarok")],
            [Text("Tu es là ?")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
        mapped.Channel.Should().Be(SceneChannel.TellIncoming);
    }

    [Fact]
    public void TellOutgoing_SenderIsRecipient_SpeakerIsLocalPlayer()
    {
        // Le Sender affiché est le destinataire : le locuteur est le joueur local.
        var mapped = ChatMessageMapper.Map(Message("TellOutgoing",
            [Player("Aria Volte", "Ragnarok")],
            [Text("J'arrive.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
        mapped.Channel.Should().Be(SceneChannel.TellOutgoing);
    }

    [Fact]
    public void StandardEmote_OtherPlayer_SenderTextOnly_PlayerPayloadTakenFromMessage()
    {
        // Relevé à plusieurs : Sender = TextPayload seul ; le PlayerPayload est dans Message.
        var mapped = ChatMessageMapper.Map(Message("StandardEmote",
            [Text("Aria Volte")],
            [Player("Aria Volte", "Ragnarok"), Text("Aria Volte"), Text(" vous caresse.")]) );

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
        mapped.Channel.Should().Be(SceneChannel.StandardEmote);
        mapped.Text.Should().Be("Aria Volte vous caresse.");
    }

    [Fact]
    public void StandardEmote_LocalPlayer_SpeakerIsLocalPlayer()
    {
        var mapped = ChatMessageMapper.Map(Message("StandardEmote",
            [Text("Lia Corven")],
            [Text("Vous affichez un sourire vicieux.")]) );

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
        mapped.Text.Should().Be("Vous affichez un sourire vicieux.");
    }

    [Fact]
    public void Random_LocalPlayer_SourceKindLocalPlayer_SpeakerIsLocalPlayer()
    {
        // Relevé solo : Sender vide, SourceKind = LocalPlayer.
        var mapped = ChatMessageMapper.Map(Message("RandomNumber",
            [],
            [Text("Vous jetez les dés et obtenez 832!")],
            sourceIsLocalPlayer: true));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
        mapped.Channel.Should().Be(SceneChannel.Random);
    }

    [Fact]
    public void Random_OtherPlayer_FirstPlayerPayloadOfMessage()
    {
        // Relevé à plusieurs : SourceKind = OtherPlayer, Sender vide.
        var mapped = ChatMessageMapper.Map(Message("RandomNumber",
            [],
            [
                Player("Aria Volte", "Ragnarok"),
                Text("Aria Volte"),
                Text(" jette les dés et obtient "),
                Icon(ChatIconKind.Other), // icône de dé
                Text("648"),
                Text("!"),
            ]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Ragnarok"));
        mapped.Text.Should().Be("Aria Volte jette les dés et obtient 648!");
    }

    [Fact]
    public void Random_OtherPlayer_WithoutPlayerPayload_SpeakerIsNull()
    {
        var mapped = ChatMessageMapper.Map(Message("RandomNumber",
            [],
            [Text("Quelqu'un jette les dés et obtient 12!")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().BeNull();
    }

    [Fact]
    public void UnknownSender_EmptySender_SpeakerIsNull()
    {
        var mapped = ChatMessageMapper.Map(Message("Say", [], [Text("Bonjour.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().BeNull();
    }

    // ---------------------------------------------------------------- Retouche 2 : Sender avec icône CrossWorld

    [Fact]
    public void Sender_CrossWorldIcon_StandardEmote_WithPlayerPayloadInMessage_SenderWorldWins()
    {
        // Nom = textes avant l'icône, monde = texte après. Le monde du Sender fait foi,
        // même si Message porte un PlayerPayload.
        var mapped = ChatMessageMapper.Map(Message("StandardEmote",
            [Text("Aria Volte"), Icon(ChatIconKind.CrossWorld), Text("Lich")],
            [Player("Aria Volte", "Ragnarok"), Text("Aria Volte"), Text(" vous caresse.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Lich"));
    }

    [Fact]
    public void Sender_CrossWorldIcon_StandardEmote_WithoutPlayerPayloadInMessage()
    {
        var mapped = ChatMessageMapper.Map(Message("StandardEmote",
            [Text("Aria Volte"), Icon(ChatIconKind.CrossWorld), Text("Lich")],
            [Text("Aria Volte"), Text(" vous caresse.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Lich"));
        mapped.Text.Should().Be("Aria Volte vous caresse.");
    }

    [Fact]
    public void Sender_CrossWorldIcon_SayChannel_FallbackUsesSenderWorld()
    {
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Text("Aria Volte"), Icon(ChatIconKind.CrossWorld), Text("Lich")],
            [Text("Bonjour.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Aria Volte", "Lich"));
    }

    [Fact]
    public void Sender_CrossWorldIcon_LocalPlayer_NameComparedAfterCleaning_LocalWins()
    {
        // Le nom avant l'icône (nettoyé du symbole d'équipe) est comparé au joueur local ;
        // c'est l'identité locale (HomeWorld) qui fait foi, pas le monde du Sender.
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Text("\uE0E1"), Text("Lia Corven"), Icon(ChatIconKind.CrossWorld), Text("Lich")],
            [Text("Bonjour.")]));

        mapped.Should().NotBeNull();
        mapped!.Speaker.Should().Be(new Speaker("Lia Corven", "Cerberus"));
    }

    // ---------------------------------------------------------------- Retouche 4 : noms connus de MapChannel

    [Fact]
    public void KnownChannelNames_Unique_AndAllMapped()
    {
        ChatMessageMapper.KnownChannelNames.Should().OnlyHaveUniqueItems();
        ChatMessageMapper.KnownChannelNames.Should().HaveCount(28);
        ChatMessageMapper.KnownChannelNames.Should().AllSatisfy(n =>
            ChatMessageMapper.MapChannel(n).Should().NotBeNull());
    }

    // ---------------------------------------------------------------- Texte

    [Fact]
    public void Text_CrossWorldIcon_WritesAtSign()
    {
        // Règle C : « @ » à la place de l'icône CrossWorld, sinon nom et monde sont collés.
        // NON OBSERVÉ en jeu : à tester.
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Player("Aria Volte", "Ragnarok")],
            [Text("Aria Volte"), Icon(ChatIconKind.CrossWorld), Text("Ragnarok"), Text(" bonjour")]));

        mapped.Should().NotBeNull();
        mapped!.Text.Should().Be("Aria Volte@Ragnarok bonjour");
    }

    [Fact]
    public void Text_AutoTranslateMarkers_RemovedBySanitizer()
    {
        // Relevé solo : marqueurs d'auto-traduction \uE040 / \uE041 dans le texte.
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Player("Aria Volte", "Ragnarok")],
            [Text("\uE040 Bonjour ! \uE041")]));

        mapped.Should().NotBeNull();
        mapped!.Text.Should().Be("Bonjour !");
    }

    [Fact]
    public void Text_EmptyAfterCleaning_ReturnsNull()
    {
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Player("Aria Volte", "Ragnarok")],
            [Text("\uE040\uE041")]));

        mapped.Should().BeNull();
    }

    [Fact]
    public void Map_UnknownChannel_ReturnsNull()
    {
        var mapped = ChatMessageMapper.Map(Message("Damage",
            [Player("Aria Volte", "Ragnarok")],
            [Text("123")]));

        mapped.Should().BeNull();
    }

    // ---------------------------------------------------------------- IsLocal (lot 5.3)

    [Fact]
    public void IsLocal_SayLocalPlayer_IsTrue()
    {
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Text("Lia Corven")],
            [Text("Bonjour !")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeTrue();
    }

    [Fact]
    public void IsLocal_SayOtherPlayer_IsFalse()
    {
        var mapped = ChatMessageMapper.Map(Message("Say",
            [Player("Aria Volte", "Ragnarok")],
            [Text("Bonsoir.")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeFalse();
    }

    [Fact]
    public void IsLocal_PartyLocalPlayer_WithTeamSymbol_IsTrue()
    {
        var mapped = ChatMessageMapper.Map(Message("Party",
            [Text("\uE0E1"), Text("Lia Corven")],
            [Text("On y va ?")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeTrue();
    }

    [Fact]
    public void IsLocal_TellOutgoing_IsTrue()
    {
        var mapped = ChatMessageMapper.Map(Message("TellOutgoing",
            [Player("Aria Volte", "Ragnarok")],
            [Text("J'arrive.")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeTrue();
    }

    [Fact]
    public void IsLocal_TellIncoming_IsFalse()
    {
        var mapped = ChatMessageMapper.Map(Message("TellIncoming",
            [Player("Aria Volte", "Ragnarok")],
            [Text("Tu es là ?")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeFalse();
    }

    [Fact]
    public void IsLocal_StandardEmoteLocalPlayer_IsTrue()
    {
        var mapped = ChatMessageMapper.Map(Message("StandardEmote",
            [Text("Lia Corven")],
            [Text("Vous affichez un sourire vicieux.")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeTrue();
    }

    [Fact]
    public void IsLocal_RandomLocalPlayer_IsTrue()
    {
        var mapped = ChatMessageMapper.Map(Message("RandomNumber",
            [],
            [Text("Vous jetez les dés et obtenez 832!")],
            sourceIsLocalPlayer: true));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeTrue();
    }

    [Fact]
    public void IsLocal_RandomOtherPlayer_IsFalse()
    {
        var mapped = ChatMessageMapper.Map(Message("RandomNumber",
            [],
            [Player("Aria Volte", "Ragnarok"), Text("Aria Volte"), Text(" jette les dés.")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeFalse();
    }

    [Fact]
    public void IsLocal_UnknownSender_IsFalse()
    {
        var mapped = ChatMessageMapper.Map(Message("Say", [], [Text("Bonjour.")]));

        mapped.Should().NotBeNull();
        mapped!.IsLocal.Should().BeFalse();
    }
}
