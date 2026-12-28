using System.Text.Json;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests de lecture des types, des actions et des conditions dans les données.</summary>
public class StructuredDataTests
{
    private const string Definitions = """
        "characteristics": [
          { "id": "distance", "name": "Distance", "values": [{ "id": "contact", "name": "Contact" }, { "id": "a_distance", "name": "À distance" }] },
          { "id": "surprise", "name": "Surprise", "values": [{ "id": "oui", "name": "Oui" }, { "id": "non", "name": "Non" }] }],
        "actionTypes": [
          { "id": "attaque", "name": "Attaque", "requirements": ["Weapon"],
            "characteristics": [{ "id": "distance" }, { "id": "surprise", "defaultValue": "non" }] },
          { "id": "discretion", "name": "Discrétion" }]
        """;

    private readonly RecordingStsLogger _logger = new();

    /// <summary>L'action garde ses valeurs et reçoit celles par défaut de son type.</summary>
    [Fact]
    public void Action_ValeursLuesEtCompletees()
    {
        var action = ReadAction("""{ "type": "attaque", "values": { "distance": "contact" } }""");

        action.Details.Should().BeEquivalentTo(Roll("attaque", ("distance", "contact"), ("surprise", "non")));
        ReadAction("""{ "type": "discretion" }""").Details.Should().BeEquivalentTo(Roll("discretion"));
        _logger.Warnings.Should().BeEmpty();
    }

    /// <summary>L'arme demandée par le type vaut pour ses actions, sans doublon avec celle de l'action.</summary>
    [Fact]
    public void Action_PrerequisDuType_Repris()
    {
        ReadAction("""{ "type": "attaque" }""").Requirements.Should().Equal(ActionRequirementType.Weapon);
        ReadAction("""{ "type": "attaque" }""", """["Weapon"]""").Requirements.Should().Equal(ActionRequirementType.Weapon);
        ReadAction("""{ "type": "discretion" }""").Requirements.Should().BeEmpty();
    }

    /// <summary>Une action au format 25.5 garde ses contextes.</summary>
    [Fact]
    public void Action_AncienFormat_GardeSesContextes()
    {
        var action = new DefaultActionRepository(new JsonDataSource(
            """{ "actions": [{ "id": "a", "name": "A", "contexts": ["defense"] }] }"""), _logger).GetById("a")!;

        action.Details.Should().BeNull();
        action.ResolveDetails().Should().BeEquivalentTo([Roll("defense")]);
        _logger.Warnings.Should().BeEmpty();
    }

    /// <summary>Une action illisible reste lançable, sans précision, et le log dit pourquoi.</summary>
    [Theory]
    [InlineData("""{ "type": "danse" }""", "danse")]
    [InlineData("""{ "type": "attaque", "values": { "distance": "lune" } }""", "lune")]
    [InlineData("""{ "type": "attaque", "values": { "distance": null } }""", "Distance")]
    [InlineData("""{ "type": "discretion", "values": { "distance": "contact" } }""", "Discrétion")]
    [InlineData("""{ "values": { "distance": "contact" } }""", "type")]
    [InlineData("""{ "type": "attaque", "cible": "groupe" }""", "cible")]
    public void Action_Illisible_SansPrecisionEtSignalee(string details, string cause)
    {
        ReadAction(details).Details.Should().BeNull();

        _logger.Warnings.Should().ContainSingle().Which.Should().Contain("action").And.Contain(cause);
    }

    /// <summary>« when » et « unless » sont lus tels quels : une valeur absente accepte tout.</summary>
    [Fact]
    public void Effet_Conditions_Lues()
    {
        var effect = ReadEffects("""
            { "type": "Successes", "value": -1,
              "when": { "type": "attaque" }, "unless": { "values": { "distance": "contact" } } }
            """).Should().ContainSingle().Subject;

        effect.Should().BeEquivalentTo(new TraitEffect(TraitEffectType.Successes, -1,
            When: Condition("attaque"),
            Unless: Condition(null, ("distance", "contact"))));
        _logger.Warnings.Should().BeEmpty();
    }

    /// <summary>Une condition illisible désactive son effet seul : sans elle, il toucherait trop de jets.</summary>
    [Theory]
    [InlineData("""{ "type": "Successes", "value": 1, "when": { "type": "danse" } }""", "danse")]
    [InlineData("""{ "type": "Successes", "value": 1, "unless": { "values": { "distance": "lune" } } }""", "lune")]
    [InlineData("""{ "type": "Successes", "value": 1, "when": { "type": "attaque", "cible": "groupe" } }""", "cible")]
    public void Effet_ConditionIllisible_DesactiveCetEffetSeul(string unreadable, string cause)
    {
        var effects = ReadEffects(unreadable + """, { "type": "Rerolls", "value": 1 }""");

        effects.Should().Equal(new TraitEffect(TraitEffectType.Rerolls, 1));
        _logger.Warnings.Should().ContainSingle().Which.Should().Contain("trait").And.Contain(cause);
    }

    /// <summary>Ce qu'une version plus récente ajoute à un effet le coupe, au lieu de l'appliquer trop souvent.</summary>
    [Theory]
    [InlineData("""{ "type": "Successes", "value": 1, "siBlesse": true }""", "siBlesse")]
    [InlineData("""{ "type": "Successes", "value": 1, "trigger": "OnSuccess" }""", "OnSuccess")]
    [InlineData("""{ "type": "Soin", "value": 1 }""", "Soin")]
    [InlineData("""{ "type": "RollMode", "forcedMode": "Triple" }""", "mode")]
    public void Effet_VersionPlusRecente_Coupe(string unreadable, string cause)
    {
        ReadEffects(unreadable + """, { "type": "Rerolls", "value": 1 }""")
            .Should().Equal(new TraitEffect(TraitEffectType.Rerolls, 1));
        _logger.Warnings.Should().ContainSingle().Which.Should().Contain("trait").And.Contain(cause);
    }

    /// <summary>Un ajout sur le trait lui-même peut restreindre tous ses effets : aucun ne joue.</summary>
    [Theory]
    [InlineData("""{ "siBlesse": true, """, "siBlesse")]
    [InlineData("""{ "activation": { "mode": "Rituel", "label": "T" }, """, "Rituel")]
    [InlineData("""{ "activation": { "mode": "Stance", "label": "T", "tours": 3 }, """, "tours")]
    public void Trait_VersionPlusRecente_CoupeTousSesEffets(string start, string cause)
    {
        var trait = new DefaultTraitRepository(new JsonDataSource(
            """{ "traits": [""" + start + """ "id": "trait", "name": "T", "category": "Job", "effects": [{ "type": "Successes", "value": 1 }] }] }"""),
            _logger).GetById("trait")!;

        trait.Effects.Should().BeEmpty();
        _logger.Warnings.Should().ContainSingle().Which.Should().Contain("trait").And.Contain(cause);
    }

    /// <summary>Une catégorie ou un prérequis inconnus ne sont jamais pris pour une autre valeur.</summary>
    [Fact]
    public void ValeurInconnue_JamaisRemplacee()
    {
        var source = new JsonDataSource("""
            { "traits": [{ "id": "t", "name": "T", "category": "Alliance" }],
              "abilities": [{ "id": "c", "name": "C", "category": "Alliance", "levels": [{ "level": 1 }] }],
              "actions": [{ "id": "a", "name": "A", "contexts": ["discretion"], "requirements": ["Monture"] }] }
            """);

        var trait = new DefaultTraitRepository(source).GetById("t")!;
        trait.Category.Should().BeNull();
        trait.NeedsCertification.Should().BeFalse();
        new DefaultAbilityRepository(source).GetById("c")!.Category.Should().BeNull();
        new DefaultActionRepository(source).GetById("a")!.Requirements.Should().BeEmpty();
    }

    /// <summary>Un type inventé dans les données relie une action à un trait, sans changer le code.</summary>
    [Fact]
    public void TypeInvente_RelieUneActionAUnTrait()
    {
        var source = new JsonDataSource("""
            { "characteristics": [{ "id": "plat", "name": "Plat", "values": [{ "id": "dessert", "name": "Dessert" }] }],
              "actionTypes": [{ "id": "cuisine", "name": "Cuisine", "characteristics": [{ "id": "plat" }] }],
              "actions": [{ "id": "tarte", "name": "Tarte", "details": { "type": "cuisine", "values": { "plat": "dessert" } } }],
              "traits": [{ "id": "patissier", "name": "Pâtissier", "category": "Job", "effects": [
                { "type": "Successes", "value": 1, "when": { "type": "cuisine", "values": { "plat": "dessert" } } }] }] }
            """);

        var action = new DefaultActionRepository(source, _logger).GetById("tarte");
        var effect = new DefaultTraitRepository(source, _logger).GetById("patissier")!.Effects!.Single();

        effect.AppliesTo(action).Should().BeTrue();
        _logger.Warnings.Should().BeEmpty();
    }

    /// <summary>Un champ inconnu survit à une réécriture des données par l'API.</summary>
    [Fact]
    public void Donnees_ChampInconnu_Conserve()
    {
        var data = JsonSerializer.Deserialize<DataModel>(
            """{ "actions": [{ "id": "a", "name": "A", "details": { "type": "attaque", "cible": "groupe" } }] }""")!;

        JsonSerializer.Serialize(data).Should().Contain("\"cible\":\"groupe\"");
    }

    private RollAction ReadAction(string details, string requirements = "[]")
        => new DefaultActionRepository(new JsonDataSource(
            $$"""{ {{Definitions}}, "actions": [{ "id": "action", "name": "A", "details": {{details}}, "requirements": {{requirements}} }] }"""),
            _logger).GetById("action")!;

    private IReadOnlyList<TraitEffect> ReadEffects(string effects)
        => new DefaultTraitRepository(new JsonDataSource(
            $$"""{ {{Definitions}}, "traits": [{ "id": "trait", "name": "T", "category": "Job", "effects": [{{effects}}] }] }"""),
            _logger).GetById("trait")!.Effects!;

    private sealed class JsonDataSource(string json) : IDataSource
    {
        public DataModel Load() => JsonSerializer.Deserialize<DataModel>(json)!;
    }
}
