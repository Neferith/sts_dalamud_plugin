using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Players;
using Xunit;

namespace SceneLog.Tests.Players;

/// <summary>
/// Tests du filtrage pur des candidats (équipe, personnages autour) : jamais soi-même,
/// jamais de doublon avec les personnes déjà choisies, tri et recherche.
/// </summary>
public sealed class PlayerCatalogTests
{
    private static readonly Speaker Local = new("Lia Corven", "Cerberus");
    private static readonly Speaker Chosen = new("Aria Volte", "Ragnarok");

    private static PlayerCandidate Cand(string name, string? world, float? distance = null)
        => new(name, world, distance);

    // ---------------------------------------------------------------- Personnages autour

    [Fact]
    public void FilterNearby_ExcludesLocalPlayer()
    {
        var candidates = new[]
        {
            Cand("Lia Corven", "Cerberus", 0f),
            Cand("Aria Volte", "Ragnarok", 12f),
        };

        var result = PlayerCatalog.FilterNearby(candidates, Local, [], "");

        result.Should().ContainSingle().Which.Name.Should().Be("Aria Volte");
    }

    [Fact]
    public void FilterNearby_ExcludesLocalPlayer_EvenWithUnknownWorld()
    {
        var candidates = new[] { Cand("Lia Corven", null, 0f) };

        PlayerCatalog.FilterNearby(candidates, Local, [], "").Should().BeEmpty();
    }

    [Fact]
    public void FilterNearby_ExcludesAlreadyChosen()
    {
        var candidates = new[]
        {
            Cand("Aria Volte", "Ragnarok", 12f),
            Cand("Bob Inconnu", "Lich", 5f),
        };

        var result = PlayerCatalog.FilterNearby(candidates, Local, [Chosen], "");

        result.Should().ContainSingle().Which.Name.Should().Be("Bob Inconnu");
    }

    [Fact]
    public void FilterNearby_ExcludesChosenByNameOnly_WhenWorldUnknown()
    {
        var candidates = new[] { Cand("Aria Volte", null, 12f) };

        PlayerCatalog.FilterNearby(candidates, Local, [Chosen], "").Should().BeEmpty();
    }

    [Fact]
    public void FilterNearby_SortsByDistance_ThenName()
    {
        var candidates = new[]
        {
            Cand("Zed", "Lich", 30f),
            Cand("Bob", "Lich", 10f),
            Cand("Alice", "Lich", 10f),
            Cand("SansDistance", "Lich", null),
        };

        var result = PlayerCatalog.FilterNearby(candidates, Local, [], "");

        result.Select(c => c.Name).Should().Equal("Alice", "Bob", "Zed", "SansDistance");
    }

    [Fact]
    public void FilterNearby_QueryFiltersByName_CaseInsensitive()
    {
        var candidates = new[]
        {
            Cand("Aria Volte", "Ragnarok", 12f),
            Cand("Bob Inconnu", "Lich", 5f),
        };

        var result = PlayerCatalog.FilterNearby(candidates, Local, [], "aria");

        result.Should().ContainSingle().Which.Name.Should().Be("Aria Volte");
    }

    [Fact]
    public void FilterNearby_BlankQuery_KeepsEverything()
    {
        var candidates = new[] { Cand("Aria Volte", "Ragnarok", 12f) };

        PlayerCatalog.FilterNearby(candidates, Local, [], "   ").Should().HaveCount(1);
    }

    // ---------------------------------------------------------------- Équipe

    [Fact]
    public void FilterParty_ExcludesLocalAndChosen_SortsByName()
    {
        var candidates = new[]
        {
            Cand("Lia Corven", "Cerberus"),
            Cand("Aria Volte", "Ragnarok"),
            Cand("Zoe", "Lich"),
            Cand("Bob", "Lich"),
        };

        var result = PlayerCatalog.FilterParty(candidates, Local, [Chosen], "");

        result.Select(c => c.Name).Should().Equal("Bob", "Zoe");
    }

    [Fact]
    public void FilterParty_QueryFiltersByName()
    {
        var candidates = new[]
        {
            Cand("Aria Volte", "Ragnarok"),
            Cand("Bob", "Lich"),
        };

        var result = PlayerCatalog.FilterParty(candidates, Local, [], "bob");

        result.Should().ContainSingle().Which.Name.Should().Be("Bob");
    }

    [Fact]
    public void FilterParty_Query_SansAccentsNiCasse()
    {
        var candidates = new[]
        {
            Cand("Élodie Brasseur", "Lich"),
            Cand("Bob", "Lich"),
        };

        PlayerCatalog.FilterParty(candidates, Local, [], "elodie")
            .Should().ContainSingle().Which.Name.Should().Be("Élodie Brasseur");
        PlayerCatalog.FilterNearby(candidates, Local, [], "ÉLODIE")
            .Should().ContainSingle().Which.Name.Should().Be("Élodie Brasseur");
    }

    [Fact]
    public void FilterParty_Query_SurLeMondeAussi()
    {
        var candidates = new[]
        {
            Cand("Élodie Brasseur", "Lich"),
            Cand("Bob", "Ragnarok"),
        };

        PlayerCatalog.FilterParty(candidates, Local, [], "ragnarok")
            .Should().ContainSingle().Which.Name.Should().Be("Bob");
    }
}
