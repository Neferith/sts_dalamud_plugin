using System.Linq;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;
using static STSPlugin.Tests.Presentation.RollRules;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du formulaire d'action personnalisée.</summary>
public sealed class CustomActionDraftTests
{
    private readonly CustomActionDraft _draft = new();

    /// <summary>Sans type choisi, aucune valeur n'est demandée et rien ne peut être créé.</summary>
    [Fact]
    public void Vide_DemandeUnNomPuisUnType()
    {
        _draft.Fields(Catalog).Should().BeEmpty();
        _draft.CreateDetails(Catalog).Should().BeNull();
        _draft.Obstacle(Catalog).Should().Be("Donnez un nom à l'action.");

        _draft.Name = "Tir";
        _draft.Obstacle(Catalog).Should().Be("Choisissez un type d'action.");

        _draft.SelectType("attaque");
        _draft.Obstacle(Catalog).Should().BeNull();
    }

    /// <summary>Une valeur par défaut est déjà choisie, les autres sont à demander au lancer.</summary>
    [Fact]
    public void Fields_SuiventLeType()
    {
        _draft.SelectType("attaque");

        var fields = _draft.Fields(Catalog);

        fields.Select(field => (field.Name, field.Preview)).Should().Equal(
            ("Type d'attaque", "À demander au lancer"), ("Surprise", "Normale"));
        fields[0].Options.Select(option => option.Label)
            .Should().Equal("À demander au lancer", "Mêlée", "À distance", "Magique");
        fields[1].Options.Select(option => option.Label).Should().Equal("Normale", "Par surprise");
    }

    /// <summary>Seules les valeurs fixées sont enregistrées.</summary>
    [Fact]
    public void CreateDetails_GardeLesValeursFixees()
    {
        _draft.SelectType("attaque");
        _draft.CreateDetails(Catalog).Should().BeEquivalentTo(Roll("attaque"));

        _draft.SelectValue("type_attaque", "magique");
        _draft.SelectValue("surprise", "oui");
        _draft.CreateDetails(Catalog)
            .Should().BeEquivalentTo(Roll("attaque", ("type_attaque", "magique"), ("surprise", "oui")));

        _draft.SelectValue("type_attaque", CustomActionDraft.AskLater);
        _draft.CreateDetails(Catalog).Should().BeEquivalentTo(Roll("attaque", ("surprise", "oui")));
    }

    /// <summary>Changer de type repart de zéro ; reprendre le même garde les choix.</summary>
    [Fact]
    public void SelectType_AutreType_OublieLesValeurs()
    {
        _draft.SelectType("attaque");
        _draft.SelectValue("type_attaque", "melee");
        _draft.SelectType("attaque");
        _draft.CreateDetails(Catalog)!.Values.Should().ContainKey("type_attaque");

        _draft.SelectType("defense");
        _draft.CreateDetails(Catalog).Should().BeEquivalentTo(Roll("defense"));
    }

    /// <summary>Un type retiré des règles pendant la saisie n'est plus proposé.</summary>
    [Fact]
    public void TypeDisparu_RedevientAChoisir()
    {
        _draft.Name = "Pas de deux";
        _draft.SelectType("danse");

        _draft.TypeName(Catalog).Should().Be("Choisir…");
        _draft.Obstacle(Catalog).Should().Be("Choisissez un type d'action.");
        _draft.CreateDetails(Catalog).Should().BeNull();
    }

    /// <summary>L'aide dit ce qui se passera au lancer.</summary>
    [Fact]
    public void Help_DitQuelsTraitsSAppliquent()
    {
        Trait[] traits = [Specialist, Gunner, Versatile];
        _draft.Help(Catalog, traits).Should().Be("Le type choisi décide des traits qui s'appliquent.");

        _draft.SelectType("attaque");
        _draft.Help(Catalog, traits).Should().Be("Vous choisirez au moment de lancer.");

        _draft.SelectValue("type_attaque", "a_distance");
        _draft.Help(Catalog, traits).Should().Be("Vos traits : Spécialiste à distance, Pistolero.");

        _draft.SelectType("discretion");
        _draft.Help(Catalog, traits).Should().Be("Aucun de vos traits ne s'applique.");
    }

    /// <summary>Un type qui demande une arme est annoncé.</summary>
    [Fact]
    public void NeedsWeapon_SuitLeType()
    {
        _draft.NeedsWeapon(Catalog).Should().BeFalse();
        _draft.SelectType("attaque");
        _draft.NeedsWeapon(Catalog).Should().BeTrue();
    }

    /// <summary>Après la création, le formulaire est vide.</summary>
    [Fact]
    public void Clear_VideTout()
    {
        _draft.Name = "Tir";
        _draft.SelectType("attaque");

        _draft.Clear();

        _draft.Name.Should().BeEmpty();
        _draft.TypeName(Catalog).Should().Be("Choisir…");
    }

    /// <summary>Une action personnalisée est décrite par ses jets, ancienne ou nouvelle.</summary>
    [Fact]
    public void Describe_ActionsNouvellesEtAnciennes()
    {
        Describe(new RollAction { Details = Roll("attaque", ("type_attaque", "a_distance")) }).Should().Be("Attaque · À distance");
        Describe(new RollAction { Contexts = ["attaque", "attaque_melee"] }).Should().Be("Attaque · Mêlée");
        Describe(new RollAction { Contexts = ["attaque", "defense"] }).Should().Be("Attaque, Défense");
        Describe(new RollAction { Contexts = ["primordial"] }).Should().Be("personnalisée");

        static string Describe(RollAction action) => CustomActionDraft.Describe(action, Catalog);
    }
}
