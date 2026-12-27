using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sts.Api.Commands;
using Sts.Api.Services;
using Sts.Domain.Content.Models;
using Sts.Infrastructure.Data;
using Xunit;

namespace Sts.Api.Tests.Reference;

/// <summary>Tests de la commande <c>import-reference</c>, sur une vraie base.</summary>
public sealed class ImportReferenceCommandTests : IDisposable
{
    private readonly TemporaryDatabase _database = new TemporaryDatabase().Migrate();
    private readonly StringWriter _output = new();
    private readonly ServiceProvider _services;

    public ImportReferenceCommandTests()
        => _services = new ServiceCollection()
            .AddDbContext<StsDbContext>(options => options.UseSqlite(_database.ConnectionString))
            .AddReferenceData()
            .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    /// <summary>Seul le premier argument choisit la commande : l'API démarre normalement sinon.</summary>
    [Theory]
    [InlineData(true, "import-reference")]
    [InlineData(true, "import-reference", "--check")]
    [InlineData(false)]
    [InlineData(false, "--urls", "import-reference")]
    public void IsRequested_RegardeLePremierArgument(bool expected, params string[] args)
        => ImportReferenceCommand.IsRequested(args).Should().Be(expected);

    /// <summary>L'essai décrit l'import sans toucher à la base.</summary>
    [Fact]
    public async Task Essai_DecritSansEcrire()
    {
        (await RunAsync("--check")).Should().Be(0);

        _output.ToString().Should().Contain("Ajouts").And.Contain("Parieur").And.Contain("Essai : rien n'a été écrit.");
        _database.Load().Traits.Should().BeEmpty();
    }

    /// <summary>L'import remplit la base ; le relancer ne change rien.</summary>
    [Fact]
    public async Task Import_PuisRelance()
    {
        (await RunAsync()).Should().Be(0);
        _output.ToString().Should().Contain("Import terminé.");
        (await RunAsync()).Should().Be(0);

        _output.ToString().Should().Contain("Rien à importer, la base est à jour.");
        ReferenceJson.Serialize(_database.Load()).Should().Be(TemporaryDatabase.ReferenceText);
    }

    /// <summary>Une option mal écrite ne doit pas lancer un vrai import à la place d'un essai.</summary>
    [Fact]
    public async Task OptionInconnue_RefuseSansEcrire()
    {
        (await RunAsync("--chek")).Should().Be(1);

        _output.ToString().Should().Contain("Arguments non reconnus : --chek");
        _database.Load().Traits.Should().BeEmpty();
    }

    /// <summary>Un fichier absent, illisible ou incohérent laisse la base intacte.</summary>
    [Theory]
    [InlineData(null, "introuvable")]
    [InlineData("{ pas du json", "illisible")]
    [InlineData("""{ "jobs": [{ "id": "a", "name": "A", "arme": "arc" }] }""", "arme")]
    [InlineData("""{ "traits": [{ "id": "a", "name": "A", "category": "Autre" }] }""", "catégorie inconnue « Autre »")]
    public async Task MauvaisFichier_RefuseSansEcrire(string? content, string cause)
    {
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");
        if (content is not null) await File.WriteAllTextAsync(file, content);

        (await RunAsync(file)).Should().Be(1);

        File.Delete(file);
        _output.ToString().Should().Contain(cause);
        _database.Load().Jobs.Should().BeEmpty();
    }

    private Task<int> RunAsync(params string[] args)
        => ImportReferenceCommand.RunAsync(_services, [ImportReferenceCommand.Name, .. args], _output);
}
