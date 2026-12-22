using FluentAssertions;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Library;

/// <summary>Tests du filtre de bibliothèque pur : recherche, presets de dates, tri.</summary>
public sealed class SceneLibraryFilterTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private static readonly TimeZoneInfo Plus2 = TimeZoneInfo.CreateCustomTimeZone("Test+2", TimeSpan.FromHours(2), "Test+2", "Test+2");

    private static Scene MakeScene(DateTimeOffset startedAt, string title = "Scène", string place = "", params Speaker[] speakers) => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        Place = place,
        StartedAt = startedAt,
        Speakers = speakers.ToList(),
    };

    private static IReadOnlyList<Scene> Apply(
        IReadOnlyList<Scene> scenes,
        string? query = null,
        LibraryDatePreset preset = LibraryDatePreset.All,
        TimeProvider? timeProvider = null,
        TimeZoneInfo? timeZone = null)
        => SceneLibraryFilter.Apply(scenes, query, preset, timeProvider ?? new FakeTimeProvider(T0), timeZone ?? Utc);

    // ---------------------------------------------------------------- Normalisation

    [Fact]
    public void Normalize_NullOrEmpty_ReturnsEmpty()
    {
        SceneLibraryFilter.Normalize(null).Should().BeEmpty();
        SceneLibraryFilter.Normalize("").Should().BeEmpty();
    }

    [Fact]
    public void Normalize_RemovesAccentsAndLowercases()
    {
        SceneLibraryFilter.Normalize("Éléonore ÀÇÖ").Should().Be("eleonore aco");
    }

    // ---------------------------------------------------------------- Recherche

    [Fact]
    public void Matches_EmptyOrNullQuery_MatchesEverything()
    {
        var scene = MakeScene(T0, title: "Bonjour");
        SceneLibraryFilter.Matches(scene, null).Should().BeTrue();
        SceneLibraryFilter.Matches(scene, "").Should().BeTrue();
        SceneLibraryFilter.Matches(scene, "   ").Should().BeTrue();
    }

    [Fact]
    public void Matches_Title_IgnoresAccentsAndCase()
    {
        var scene = MakeScene(T0, title: "Soirée à Ul'dah");
        SceneLibraryFilter.Matches(scene, "SOIREE").Should().BeTrue();
    }

    [Fact]
    public void Matches_Place()
    {
        var scene = MakeScene(T0, place: "La Croisée");
        SceneLibraryFilter.Matches(scene, "croisee").Should().BeTrue();
    }

    [Fact]
    public void Matches_SpeakerName()
    {
        var scene = MakeScene(T0, speakers: new Speaker("Béatrice", "MondeA"));
        SceneLibraryFilter.Matches(scene, "beatrice").Should().BeTrue();
    }

    [Fact]
    public void Matches_SpeakerWorld()
    {
        var scene = MakeScene(T0, speakers: new Speaker("Béatrice", "Ragnarok"));
        SceneLibraryFilter.Matches(scene, "ragnarok").Should().BeTrue();
    }

    [Fact]
    public void Matches_AliasValue()
    {
        var scene = MakeScene(T0, speakers: new Speaker("Béatrice", "MondeA"));
        scene.Aliases["Béatrice@MondeA"] = "Lily";
        SceneLibraryFilter.Matches(scene, "lily").Should().BeTrue();
    }

    [Fact]
    public void Matches_NoMatch_ReturnsFalse()
    {
        var scene = MakeScene(T0, title: "Bonjour", speakers: new Speaker("Alice", "MondeA"));
        SceneLibraryFilter.Matches(scene, "zzz").Should().BeFalse();
    }

    // ---------------------------------------------------------------- Tri et presets de dates

    [Fact]
    public void Apply_SortsMostRecentFirst()
    {
        var old = MakeScene(T0.AddDays(-2), title: "Vieux");
        var recent = MakeScene(T0, title: "Récent");
        var middle = MakeScene(T0.AddDays(-1), title: "Milieu");

        var result = Apply([old, recent, middle]);

        result.Select(s => s.Title).Should().Equal("Récent", "Milieu", "Vieux");
    }

    [Fact]
    public void Apply_PresetAll_KeepsEverything()
    {
        var scenes = new[] { MakeScene(T0.AddYears(-5)), MakeScene(T0) };
        Apply(scenes, preset: LibraryDatePreset.All).Should().HaveCount(2);
    }

    [Fact]
    public void Apply_Last7Days_IncludesTodayAndSixPreviousDays_ExcludesSevenDaysAgo()
    {
        // « Maintenant » = 22/12 12:00 UTC. 7 jours calendaires aujourd'hui inclus : 16/12 → 22/12.
        var today = MakeScene(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));
        var sixDaysAgo = MakeScene(new DateTimeOffset(2026, 12, 16, 23, 59, 0, TimeSpan.Zero));
        var sevenDaysAgo = MakeScene(new DateTimeOffset(2026, 12, 15, 23, 59, 0, TimeSpan.Zero));

        var result = Apply([today, sixDaysAgo, sevenDaysAgo], preset: LibraryDatePreset.Last7Days);

        result.Should().HaveCount(2);
        result.Should().Contain(today).And.Contain(sixDaysAgo).And.NotContain(sevenDaysAgo);
    }

    [Fact]
    public void Apply_Last30Days_Boundary()
    {
        // 30 jours aujourd'hui inclus : 23/11 → 22/12.
        var included = MakeScene(new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.Zero));
        var excluded = MakeScene(new DateTimeOffset(2026, 11, 22, 23, 59, 0, TimeSpan.Zero));

        var result = Apply([included, excluded], preset: LibraryDatePreset.Last30Days);

        result.Should().ContainSingle().Which.Should().Be(included);
    }

    [Fact]
    public void Apply_UsesLocalCalendarDays()
    {
        // « Maintenant » = 22/12 23:30 UTC → 23/12 01:30 en UTC+2 : aujourd'hui = 23/12,
        // seuil 7 jours = 17/12 en heure locale.
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 23, 30, 0, TimeSpan.Zero));
        var localIncluded = MakeScene(new DateTimeOffset(2026, 12, 16, 23, 0, 0, TimeSpan.Zero)); // 17/12 01:00 local
        var localExcluded = MakeScene(new DateTimeOffset(2026, 12, 16, 21, 0, 0, TimeSpan.Zero)); // 16/12 23:00 local

        var result = Apply([localIncluded, localExcluded], preset: LibraryDatePreset.Last7Days, timeProvider: clock, timeZone: Plus2);

        result.Should().ContainSingle().Which.Should().Be(localIncluded);
    }

    [Fact]
    public void Apply_CombinesQueryAndPreset()
    {
        var matching = MakeScene(T0, title: "Soirée RP");
        var wrongQuery = MakeScene(T0, title: "Autre");
        var wrongDate = MakeScene(T0.AddDays(-10), title: "Soirée RP ancienne");

        var result = Apply([matching, wrongQuery, wrongDate], query: "soiree", preset: LibraryDatePreset.Last7Days);

        result.Should().ContainSingle().Which.Should().Be(matching);
    }
}
