using FluentAssertions;
using Sts.Domain;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests de la traduction des contextes de la version 25.5.</summary>
public class LegacyContextsTests
{
    /// <summary>Un contexte précis donne un seul jet.</summary>
    [Theory]
    [InlineData("attaque_melee", "attaque", "type_attaque", "melee")]
    [InlineData("attaque_distance", "attaque", "type_attaque", "a_distance")]
    [InlineData("attaque_magique", "attaque", "type_attaque", "magique")]
    [InlineData("attaque_surprise", "attaque", "surprise", "oui")]
    [InlineData("attaque", "attaque", "surprise", "non")]
    [InlineData("defense_magique", "defense", "type_attaque", "magique")]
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

    /// <summary>Un contexte « non … » donne un jet par type d'attaque restant.</summary>
    [Theory]
    [InlineData("attaque_non_melee", "a_distance", "magique")]
    [InlineData("attaque_non_distance", "melee", "magique")]
    [InlineData("attaque_non_magique", "melee", "a_distance")]
    [InlineData("defense_non_melee", "a_distance", "magique")]
    [InlineData("defense_non_distance", "melee", "magique")]
    [InlineData("defense_non_magique", "melee", "a_distance")]
    [InlineData("defense_physique", "melee", "a_distance")]
    public void Translate_ContexteNegatif_UnJetParTypeRestant(string context, string first, string second)
        => AttackTypes(context).Should().BeEquivalentTo(first, second);

    /// <summary>Les contextes d'un même type décrivent un seul jet.</summary>
    [Fact]
    public void Translate_MemeType_ReunitLesValeurs()
        => LegacyContexts.Translate(["attaque", "attaque_distance", "attaque_surprise"])
            .Should().BeEquivalentTo([Roll("attaque", ("type_attaque", "a_distance"), ("surprise", "oui"))]);

    /// <summary>Une action qui compte pour deux types d'attaque donne un jet pour chacun.</summary>
    [Fact]
    public void Translate_DeuxContextesPrecis_UnJetParValeur()
        => AttackTypes("attaque_melee", "attaque_distance").Should().BeEquivalentTo("melee", "a_distance");

    /// <summary>Un contexte précis l'emporte : « non à distance » n'ajoute pas la magie à une attaque en mêlée.</summary>
    [Theory]
    [InlineData("attaque_melee", "attaque_non_distance", "melee")]
    [InlineData("defense_non_magique", "defense_magique", "magique")]
    public void Translate_ContextePrecisEtNegatif_GardeLePrecis(string first, string second, string expected)
        => AttackTypes(first, second).Should().Equal(expected);

    /// <summary>Deux contextes « non … » ne laissent que leur valeur commune.</summary>
    [Fact]
    public void Translate_DeuxContextesNegatifs_GardeLaValeurCommune()
        => AttackTypes("attaque_non_melee", "attaque_non_distance").Should().Equal("magique");

    /// <summary>Des contextes « non … » qui écartent tout ne disent rien du type d'attaque.</summary>
    [Fact]
    public void Translate_ContextesNegatifsContradictoires_TypeInconnu()
        => LegacyContexts.Translate(["defense_non_melee", "defense_non_distance", "defense_non_magique"])
            .Should().BeEquivalentTo([Roll("defense")]);

    /// <summary>Une action personnalisée peut compter pour plusieurs types.</summary>
    [Fact]
    public void Translate_PlusieursTypes_UnJetParType()
        => LegacyContexts.Translate(["defense_magique", "primordial", "marchandage", "etherologie"])
            .Should().BeEquivalentTo(
            [
                Roll("defense", ("type_attaque", "magique")),
                Roll("marchandage"),
                Roll("connaissance", ("sujet", "etherologie")),
            ]);

    /// <summary>Un ancien domaine de connaissance propose ses sujets.</summary>
    [Theory]
    [InlineData("connaissance_vie", "medecine", "biologie", "poisons", "faune", "flore")]
    [InlineData("connaissance_technologie", "machines", "reparations", "modifications", "crochetage", "piratage_magitek")]
    [InlineData("connaissance_monde", "traditions", "administration", "geographie", "criminalite", "politique")]
    [InlineData("connaissance_arcane", "etherologie", "histoire", "ecoles_de_magie")]
    public void Translate_AncienDomaine_UnJetParSujet(string context, params string[] topics)
        => LegacyContexts.Translate([context])
            .Should().BeEquivalentTo(topics.Select(topic => Roll("connaissance", ("sujet", topic))));

    /// <summary>Un jet s'écrit aussi au format de la 25.5, avec les mêmes contextes que les actions des règles d'alors.</summary>
    [Fact]
    public void From_EcritLesContextes()
    {
        LegacyContexts.From(Roll("attaque")).Should().Equal("attaque");
        LegacyContexts.From(Roll("attaque", ("type_attaque", "magique"), ("surprise", "oui")))
            .Should().BeEquivalentTo("attaque", "attaque_magique", "attaque_surprise");
        LegacyContexts.From(Roll("attaque", ("type_attaque", "melee"), ("surprise", "non")))
            .Should().BeEquivalentTo("attaque", "attaque_melee");
        LegacyContexts.From(Roll("connaissance", ("sujet", "medecine"))).Should().Equal("connaissance_vie");
        LegacyContexts.From(Roll("connaissance", ("sujet", "etherologie")))
            .Should().BeEquivalentTo("connaissance_arcane", "etherologie");
        LegacyContexts.From(Roll("connaissance", ("sujet", "arts"))).Should().BeEmpty();
        LegacyContexts.From(Roll("danse", ("lune", "pleine"))).Should().BeEmpty();
    }

    /// <summary>
    /// Une fiche enregistrée par la 25.5 perd le nouveau format, mais garde les contextes :
    /// l'action doit redevenir la même.
    /// </summary>
    [Theory]
    [InlineData("attaque", "type_attaque", "melee")]
    [InlineData("attaque", "type_attaque", "a_distance")]
    [InlineData("attaque", "type_attaque", "magique")]
    [InlineData("defense", "type_attaque", "magique")]
    [InlineData("connaissance", "sujet", "etherologie")]
    [InlineData("discretion", null, null)]
    [InlineData("representation", null, null)]
    public void From_PuisTranslate_RedonneLeMemeJet(string typeId, string? characteristic, string? value)
    {
        var values = characteristic is null ? [] : new[] { (characteristic, value!) };
        (string, string)[] defaults = typeId == "attaque" ? [("surprise", "non")] : [];

        LegacyContexts.Translate(LegacyContexts.From(Roll(typeId, values)))
            .Should().BeEquivalentTo([Roll(typeId, [.. values, .. defaults])]);
    }

    private static IEnumerable<string> AttackTypes(params string[] contexts)
        => LegacyContexts.Translate(contexts).Select(roll => roll.Values["type_attaque"]);
}
