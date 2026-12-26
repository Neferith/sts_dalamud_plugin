using System;
using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des actions cochées.</summary>
public sealed class QuickbarSelectionTests
{
    private static readonly string[] All = ["attaque", "defense", "discretion"];

    /// <summary>Vérifie qu'une sélection vide affiche toutes les actions.</summary>
    [Fact]
    public void IsSelected_SelectionVide_ToutEstCoche()
        => All.Should().OnlyContain(id => QuickbarSelection.IsSelected(Array.Empty<string>(), All, id));

    /// <summary>Vérifie qu'une sélection remplie ne coche que ses actions.</summary>
    [Fact]
    public void IsSelected_SelectionRemplie_CocheSesActions()
    {
        QuickbarSelection.IsSelected(["defense"], All, "defense").Should().BeTrue();
        QuickbarSelection.IsSelected(["defense"], All, "attaque").Should().BeFalse();
    }

    /// <summary>Vérifie qu'une sélection sans aucune action existante vaut une sélection vide.</summary>
    [Fact]
    public void IsSelected_IdentifiantsInconnusSeulement_ToutEstCoche()
        => QuickbarSelection.IsSelected(["disparue"], All, "attaque").Should().BeTrue();

    /// <summary>Vérifie que décocher une première case garde toutes les autres.</summary>
    [Fact]
    public void Toggle_PremiereCaseDecochee_GardeLesAutres()
        => QuickbarSelection.Toggle([], All, "defense").Should().Equal("attaque", "discretion");

    /// <summary>Vérifie que cocher suit l'ordre des actions, pas celui des clics.</summary>
    [Fact]
    public void Toggle_CaseCochee_SuitLOrdreDesActions()
        => QuickbarSelection.Toggle(["discretion"], All, "attaque").Should().Equal("attaque", "discretion");

    /// <summary>Vérifie que tout recocher revient à une sélection vide.</summary>
    [Fact]
    public void Toggle_ToutRecoche_RevientAVide()
        => QuickbarSelection.Toggle(["attaque", "discretion"], All, "defense").Should().BeEmpty();

    /// <summary>Vérifie que les identifiants disparus sont oubliés.</summary>
    [Fact]
    public void Toggle_IdentifiantInconnu_EstOublie()
        => QuickbarSelection.Toggle(["disparue", "attaque"], All, "defense").Should().Equal("attaque", "defense");

    /// <summary>Vérifie que la dernière case cochée ne peut pas être décochée.</summary>
    [Fact]
    public void Toggle_DerniereCase_EstProtegee()
    {
        QuickbarSelection.CanToggle(["defense"], All, "defense").Should().BeFalse();
        QuickbarSelection.Toggle(["defense"], All, "defense").Should().Equal("defense");
    }

    /// <summary>Vérifie que les autres cases restent libres, même avec un identifiant disparu.</summary>
    [Fact]
    public void CanToggle_AutresCases_RestentLibres()
    {
        QuickbarSelection.CanToggle(["defense"], All, "attaque").Should().BeTrue();
        QuickbarSelection.CanToggle(["attaque", "defense"], All, "defense").Should().BeTrue();
        QuickbarSelection.CanToggle([], All, "defense").Should().BeTrue();
        QuickbarSelection.CanToggle(["disparue", "defense"], All, "defense").Should().BeFalse();
    }

    /// <summary>Vérifie qu'une action unique reste protégée quand la sélection est vide.</summary>
    [Fact]
    public void CanToggle_UneSeuleActionExistante_EstProtegee()
        => QuickbarSelection.CanToggle([], ["attaque"], "attaque").Should().BeFalse();
}
