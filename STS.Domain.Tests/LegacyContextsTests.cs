using FluentAssertions;
using Sts.Domain;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests de la traduction des contextes de la version 25.5.</summary>
public class LegacyContextsTests
{
    /// <summary>Chaque contexte traduisible donne un jet.</summary>
    [Theory]
    [InlineData("attaque_melee", "attaque", "distance", "contact")]
    [InlineData("attaque_distance", "attaque", "distance", "a_distance")]
    [InlineData("attaque_non_melee", "attaque", "distance", "a_distance")]
    [InlineData("attaque_non_distance", "attaque", "distance", "contact")]
    [InlineData("attaque_magique", "attaque", "degats", "magique")]
    [InlineData("attaque_non_magique", "attaque", "degats", "physique")]
    [InlineData("attaque_surprise", "attaque", "surprise", "oui")]
    [InlineData("attaque", "attaque", "surprise", "non")]
    [InlineData("defense_physique", "defense", "degats", "physique")]
    [InlineData("defense_magique", "defense", "degats", "magique")]
    [InlineData("defense_non_melee", "defense", "distance", "a_distance")]
    [InlineData("defense_non_distance", "defense", "distance", "contact")]
    [InlineData("defense_non_magique", "defense", "degats", "physique")]
    [InlineData("connaissance_vie", "connaissance", "sujet", "vie")]
    [InlineData("connaissance_technologie", "connaissance", "sujet", "technologie")]
    [InlineData("connaissance_monde", "connaissance", "sujet", "monde")]
    [InlineData("connaissance_arcane", "connaissance", "sujet", "arcane")]
    [InlineData("etherologie", "connaissance", "sujet", "etherologie")]
    public void Translate_ContexteAvecValeur(string context, string typeId, string characteristic, string value)
    {
        var roll = LegacyContexts.Translate([context]).Should().ContainSingle().Subject;

        roll.TypeId.Should().Be(typeId);
        roll.Values.Should().Contain(characteristic, value);
    }

    /// <summary>Un contexte sans précision ne donne que son type.</summary>
    [Theory]
    [InlineData("defense", "defense")]
    [InlineData("discretion", "discretion")]
    [InlineData("intimidation", "intimidation")]
    [InlineData("marchandage", "marchandage")]
    [InlineData("alchimie", "alchimie")]
    [InlineData("magitek", "magitek")]
    [InlineData("deguisement", "representation")]
    public void Translate_ContexteSansValeur(string context, string typeId)
        => LegacyContexts.Translate([context]).Should().BeEquivalentTo([Roll(typeId)]);

    /// <summary>Milieux, contextes reportés avec les jobs et textes inconnus ne sont pas des jets.</summary>
    [Theory]
    [InlineData("forestier")]
    [InlineData("noble")]
    [InlineData("attaque_mentale")]
    [InlineData("connaissance_avantage")]
    [InlineData("creature_neant")]
    [InlineData("primordial")]
    [InlineData("texte_libre")]
    public void Translate_ContexteIntraduisible_Vide(string context)
        => LegacyContexts.Translate([context]).Should().BeEmpty();

    /// <summary>Les contextes d'un même type décrivent un seul jet.</summary>
    [Fact]
    public void Translate_MemeType_ReunitLesValeurs()
        => LegacyContexts.Translate(["attaque", "attaque_magique", "attaque_distance", "attaque_surprise"])
            .Should().BeEquivalentTo(
                [Roll("attaque", ("distance", "a_distance"), ("degats", "magique"), ("surprise", "oui"))]);

    /// <summary>Une action qui compte pour les deux distances donne un jet par distance.</summary>
    [Fact]
    public void Translate_DeuxValeursPourUneCaracteristique_UnJetParValeur()
        => LegacyContexts.Translate(["defense_non_distance", "defense_non_melee", "defense_magique"])
            .Should().BeEquivalentTo(
            [
                Roll("defense", ("distance", "contact"), ("degats", "magique")),
                Roll("defense", ("distance", "a_distance"), ("degats", "magique")),
            ]);

    /// <summary>Une action personnalisée peut compter pour plusieurs types.</summary>
    [Fact]
    public void Translate_PlusieursTypes_UnJetParType()
        => LegacyContexts.Translate(["defense_magique", "primordial", "marchandage", "connaissance_vie"])
            .Should().BeEquivalentTo(
            [
                Roll("defense", ("degats", "magique")),
                Roll("marchandage"),
                Roll("connaissance", ("sujet", "vie")),
            ]);
}
