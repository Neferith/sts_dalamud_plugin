using FluentAssertions;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;
using STS.Admin.ViewModels;
using Xunit;

namespace Sts.Api.Tests.Admin;

/// <summary>Tests des écrans caractéristiques, types d'action et actions, sans interface.</summary>
public class ReferenceViewModelsTests
{
    private readonly FakeApi _api = new();

    /// <summary>L'identifiant vient du nom si on ne le donne pas, pour l'élément comme pour ses valeurs.</summary>
    [Fact]
    public async Task Creation_IdentifiantsDepuisLesNoms()
    {
        var screen = new CharacteristicsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.OpenCreate();
        screen.Form!.Name = "Type de créature";
        screen.Form.Values[0].Name = "Créature du néant";
        screen.AddValue();
        screen.Form.Values[1].Name = "Primordial";
        await screen.SaveAsync();

        Sent<CharacteristicData>("POST /api/characteristics").Should().BeEquivalentTo(new CharacteristicData
        {
            Id = "type-de-creature",
            Name = "Type de créature",
            Values = [new() { Id = "creature-du-neant", Name = "Créature du néant" }, new() { Id = "primordial", Name = "Primordial" }],
        });
        screen.Form.Should().BeNull();
        screen.IsError.Should().BeFalse();
    }

    /// <summary>Renommer garde les identifiants : les actions et les traits pointent dessus.</summary>
    [Fact]
    public async Task Renommage_GardeLesIdentifiants()
    {
        var screen = new CharacteristicsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.OpenEdit(screen.Items[0]);
        screen.Form!.Name = "Portée";
        screen.Form.Values[1].Name = "Loin";
        await screen.SaveAsync();

        var sent = Sent<CharacteristicData>("PUT /api/characteristics/distance");
        sent.Name.Should().Be("Portée");
        sent.Values.Select(value => value.Id).Should().Equal("contact", "a_distance");
        sent.Values[1].Name.Should().Be("Loin");
    }

    /// <summary>L'ordre des valeurs est celui que verront les joueurs.</summary>
    [Fact]
    public async Task Valeurs_MonterEtRetirer()
    {
        var screen = new CharacteristicsViewModel(_api.Client);
        await screen.LoadAsync();
        screen.OpenEdit(screen.Items[0]);

        screen.MoveValueUp(1);
        screen.MoveValueUp(0);
        screen.Form!.Values.Select(value => value.Id).Should().Equal("a_distance", "contact");

        screen.RemoveValue(0);
        screen.Form.Values.Select(value => value.Id).Should().Equal("contact");
    }

    /// <summary>Annuler ne laisse aucune trace dans la liste.</summary>
    [Fact]
    public async Task Annulation_LaListeNeChangePas()
    {
        var screen = new CharacteristicsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.OpenEdit(screen.Items[0]);
        screen.Form!.Values.Clear();
        screen.Close();

        screen.Items[0].Values.Should().HaveCount(2);
        _api.Writes.Should().BeEmpty();
    }

    /// <summary>Un refus de l'API garde le formulaire ouvert, avec le motif.</summary>
    [Fact]
    public async Task Refus_GardeLeFormulaireEtDonneLeMotif()
    {
        var screen = new CharacteristicsViewModel(_api.Client);
        await screen.LoadAsync();
        _api.Refusal = "action « Attaque mêlée » : « Distance » n'a pas de valeur « contact »";

        screen.OpenEdit(screen.Items[0]);
        screen.RemoveValue(0);
        await screen.SaveAsync();

        screen.Form.Should().NotBeNull();
        screen.FormError.Should().Be(_api.Refusal);
    }

    /// <summary>Une suppression refusée s'affiche sur la page.</summary>
    [Fact]
    public async Task Suppression_Refusee_DonneLeMotif()
    {
        var screen = new ActionTypesViewModel(_api.Client);
        await screen.LoadAsync();
        _api.Refusal = "Suppression impossible";

        await screen.DeleteAsync(screen.Items[0]);

        _api.Writes.Single().Request.Should().Be("DELETE /api/action-types/attaque");
        screen.IsError.Should().BeTrue();
        screen.Message.Should().Be("Suppression impossible");
    }

    /// <summary>Cocher, choisir une valeur par défaut, décocher.</summary>
    [Fact]
    public async Task TypeDAction_CaracteristiquesEtArme()
    {
        var screen = new ActionTypesViewModel(_api.Client);
        await screen.LoadAsync();
        screen.OpenEdit(screen.Items[0]);
        screen.RequiresWeapon.Should().BeTrue();

        screen.Toggle("sujet", true);
        screen.SetDefault("sujet", "vie");
        screen.SetDefault("degats", "");
        screen.Toggle("distance", false);
        screen.RequiresWeapon = false;
        await screen.SaveAsync();

        Sent<ActionTypeData>("PUT /api/action-types/attaque").Should().BeEquivalentTo(new ActionTypeData
        {
            Id = "attaque",
            Name = "Attaque",
            Characteristics = [new() { Id = "degats" }, new() { Id = "sujet", DefaultValue = "vie" }],
        });
    }

    /// <summary>Décocher puis recocher ne change pas l'ordre montré aux joueurs.</summary>
    [Fact]
    public async Task TypeDAction_Recocher_GardeLOrdre()
    {
        var screen = new ActionTypesViewModel(_api.Client);
        await screen.LoadAsync();
        screen.OpenEdit(screen.Items[0]);

        screen.Toggle("distance", false);
        screen.Toggle("distance", true);

        screen.Form!.Characteristics.Select(used => used.Id).Should().Equal("distance", "degats");
    }

    /// <summary>L'arme demandée par le type vaut pour l'action, sans l'écrire deux fois.</summary>
    [Fact]
    public async Task Action_NouvelleAvecType()
    {
        var screen = new ActionsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.OpenCreate();
        screen.Form!.Name = "Coup de bouclier";
        screen.ChangeType("attaque");
        screen.Definitions.CharacteristicsOf(screen.Form.Details!.Type).Should().HaveCount(2);
        screen.TypeRequiresWeapon.Should().BeTrue();
        await screen.SaveAsync();

        var sent = Sent<ActionData>("POST /api/actions");
        sent.Id.Should().Be("coup-de-bouclier");
        sent.Details!.Type.Should().Be("attaque");
        sent.Requirements.Should().BeEmpty();
    }

    /// <summary>Une action à l'ancien format garde ses contextes tant qu'on ne les retire pas.</summary>
    [Fact]
    public async Task Action_AncienFormat_GardeSesContextes()
    {
        var screen = new ActionsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.OpenEdit(screen.Items.Single(action => action.Id == "ancienne"));
        screen.Form!.Name = "Renommée";
        await screen.SaveAsync();

        var sent = Sent<ActionData>("PUT /api/actions/ancienne");
        sent.Contexts.Should().Equal("discretion");
        sent.Details.Should().BeNull();
    }

    /// <summary>La recherche et le type filtrent la liste.</summary>
    [Fact]
    public async Task Actions_Filtres()
    {
        var screen = new ActionsViewModel(_api.Client);
        await screen.LoadAsync();

        screen.Filtered.Select(action => action.Name).Should().Equal("Ancienne", "Attaque mêlée");
        screen.Search = "MÊL";
        screen.Filtered.Should().ContainSingle();
        screen.Search = "";
        screen.FilterType = "attaque";
        screen.Filtered.Single().Id.Should().Be("melee");
    }

    /// <summary>Des identifiants de production contiennent des espaces : l'adresse doit les garder.</summary>
    [Fact]
    public async Task Identifiant_AvecEspaces_AdresseComplete()
    {
        var screen = new ActionTypesViewModel(_api.Client);

        await screen.DeleteAsync(new() { Id = " deux mots ", Name = "Essai" });

        _api.Writes.Single().Request.Should().Be("DELETE /api/action-types/%20deux%20mots%20");
    }

    private T Sent<T>(string request) where T : class
    {
        _api.Writes.Should().ContainSingle();
        _api.Writes[0].Request.Should().Be(request);
        return ReferenceJson.Parse<T>(_api.Writes[0].Body);
    }
}
