using FluentAssertions;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests de la provenance des règles et de leur copie de secours, sur un dossier temporaire.</summary>
public sealed class CachedDataSourceTests : IDisposable
{
    private const string SiteJson = """{"actions":[{"id":"site","name":"Site"}]}""";
    private const string BundledJson = """{"actions":[{"id":"livre","name":"Livré"}]}""";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    /// <summary>Prépare le fichier livré avec le plugin.</summary>
    public CachedDataSourceTests()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(BundledPath, BundledJson);
    }

    private string BundledPath => Path.Combine(_directory, "data.json");

    private string CachePath => Path.Combine(_directory, "cache.json");

    /// <summary>Le site répond : les règles viennent du site et sont copiées.</summary>
    [Fact]
    public void Load_SiteDisponible_VientDuSiteEtGardeUneCopie()
    {
        var source = Create(() => SiteJson);
        source.Origin.Should().BeNull();

        source.Load().Actions.Should().ContainSingle().Which.Id.Should().Be("site");

        source.Origin.Should().Be(DataOrigin.Remote);
        File.ReadAllText(CachePath).Should().Be(SiteJson);
    }

    /// <summary>Le site est coupé : la dernière copie est utilisée.</summary>
    [Fact]
    public void Load_SiteCoupeAvecCopie_VientDeLaCopie()
    {
        File.WriteAllText(CachePath, SiteJson);
        var source = Create(SiteDown);

        source.Load().Actions.Should().ContainSingle().Which.Id.Should().Be("site");

        source.Origin.Should().Be(DataOrigin.DiskCache);
    }

    /// <summary>Le site est coupé sans copie : le fichier livré est utilisé.</summary>
    [Fact]
    public void Load_SiteCoupeSansCopie_VientDuFichierLivre()
    {
        var source = Create(SiteDown);

        source.Load().Actions.Should().ContainSingle().Which.Id.Should().Be("livre");

        source.Origin.Should().Be(DataOrigin.Bundled);
    }

    /// <summary>Une réponse illisible du site n'écrase pas la dernière copie.</summary>
    [Fact]
    public void Load_ReponseIllisible_GardeLaCopie()
    {
        File.WriteAllText(CachePath, SiteJson);
        var source = Create(() => "<html>maintenance</html>");

        source.Load().Actions.Should().ContainSingle().Which.Id.Should().Be("site");

        source.Origin.Should().Be(DataOrigin.DiskCache);
        File.ReadAllText(CachePath).Should().Be(SiteJson);
    }

    /// <summary>Après invalidation, la provenance suit le nouveau chargement.</summary>
    [Fact]
    public void Invalidate_OublieLaProvenance()
    {
        var isDown = true;
        var source = Create(() => isDown ? SiteDown() : SiteJson);
        source.Load();

        source.Invalidate();
        source.Origin.Should().BeNull();
        isDown = false;
        source.Load();

        source.Origin.Should().Be(DataOrigin.Remote);
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string SiteDown() => throw new HttpRequestException("Site coupé.");

    private CachedDataSource Create(Func<string> fetch)
        => new(fetch, new LocalJsonDataSource(BundledPath), CachePath, new RecordingStsLogger());
}
