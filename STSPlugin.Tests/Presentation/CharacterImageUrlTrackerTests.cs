using FluentAssertions;
using STSPlugin.Presentation;
using System;
using System.Collections.Generic;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de détection des changements d'URL de portrait.</summary>
public sealed class CharacterImageUrlTrackerTests
{
    /// <summary>La première liste ne demande aucune invalidation.</summary>
    [Fact]
    public void Update_PremiereListe_NInvalideAucunPortrait()
    {
        var tracker = new CharacterImageUrlTracker();
        var id = Guid.NewGuid();

        var result = tracker.Update(new Dictionary<Guid, string?> { [id] = "old" });

        result.Should().BeEmpty();
    }

    /// <summary>Une URL modifiée rend l'identifiant de la fiche concernée.</summary>
    [Fact]
    public void Update_UrlChangee_RetourneIdentifiant()
    {
        var tracker = new CharacterImageUrlTracker();
        var id = Guid.NewGuid();
        tracker.Update(new Dictionary<Guid, string?> { [id] = "old" });

        var result = tracker.Update(new Dictionary<Guid, string?> { [id] = "new" });

        result.Should().Equal(id);
    }

    /// <summary>Une URL inchangée ne demande pas d'invalidation.</summary>
    [Fact]
    public void Update_MemeUrl_NInvalidePas()
    {
        var tracker = new CharacterImageUrlTracker();
        var id = Guid.NewGuid();
        tracker.Update(new Dictionary<Guid, string?> { [id] = "same" });

        var result = tracker.Update(new Dictionary<Guid, string?> { [id] = "same" });

        result.Should().BeEmpty();
    }

    /// <summary>Les transitions depuis ou vers null sont détectées.</summary>
    [Theory]
    [InlineData(null, "new")]
    [InlineData("old", null)]
    public void Update_TransitionNull_RetourneIdentifiant(string? before, string? after)
    {
        var tracker = new CharacterImageUrlTracker();
        var id = Guid.NewGuid();
        tracker.Update(new Dictionary<Guid, string?> { [id] = before });

        var result = tracker.Update(new Dictionary<Guid, string?> { [id] = after });

        result.Should().Equal(id);
    }

    /// <summary>Une fiche nouvellement apparue n'a pas d'ancienne URL à invalider.</summary>
    [Fact]
    public void Update_NouvelleFiche_NInvalidePas()
    {
        var tracker = new CharacterImageUrlTracker();
        var existingId = Guid.NewGuid();
        var newId = Guid.NewGuid();
        tracker.Update(new Dictionary<Guid, string?> { [existingId] = "same" });

        var result = tracker.Update(new Dictionary<Guid, string?>
        {
            [existingId] = "same",
            [newId] = "new",
        });

        result.Should().BeEmpty();
    }

    /// <summary>Un retrait invalide le cache avant une éventuelle réapparition.</summary>
    [Fact]
    public void Update_RetraitPuisReapparition_InvalidateAuRetrait()
    {
        var tracker = new CharacterImageUrlTracker();
        var id = Guid.NewGuid();
        tracker.Update(new Dictionary<Guid, string?> { [id] = "old" });

        var removed = tracker.Update(new Dictionary<Guid, string?>());

        removed.Should().Equal(id);
        tracker.Update(new Dictionary<Guid, string?> { [id] = "new" })
            .Should().BeEmpty();
    }
}
