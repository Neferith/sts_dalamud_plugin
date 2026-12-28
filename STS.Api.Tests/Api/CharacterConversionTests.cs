using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Sts.Api.Commands;
using Sts.Api.Repositories;
using Sts.Domain.Character;
using Xunit;

namespace Sts.Api.Tests.Api;

/// <summary>Tests de la commande <c>convert-characters</c>, sur un vrai fichier de fiches.</summary>
public sealed class CharacterConversionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sts-conversion-").FullName;
    private readonly StringWriter _output = new();
    private readonly ServiceProvider _services;

    public CharacterConversionTests()
        => _services = new ServiceCollection()
            .AddSingleton<ICharacterRepository>(new CharacterRepository(FilePath))
            .AddScoped<IConvertCharactersUseCase, ConvertCharactersUseCase>()
            .BuildServiceProvider();

    private string FilePath => Path.Combine(_folder, "characters.json");

    private string[] Backups => Directory.GetFiles(_folder, "characters-avant-conversion-*.json");

    public void Dispose()
    {
        _services.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>L'essai décrit la conversion sans rien écrire, pas même une copie.</summary>
    [Fact]
    public async Task Essai_DecritSansEcrire()
    {
        await SaveAsync("connaissance_arcane");
        var before = await File.ReadAllTextAsync(FilePath);

        (await RunAsync("--check")).Should().Be(0);

        _output.ToString().Should().Contain("Aldric : Éthérologie, Histoire, Écoles de magie").And.Contain("Essai : rien n'a été écrit.");
        (await File.ReadAllTextAsync(FilePath)).Should().Be(before);
        Backups.Should().BeEmpty();
    }

    /// <summary>La conversion garde d'abord une copie des fiches. La relancer ne change plus rien.</summary>
    [Fact]
    public async Task Conversion_GardeUneCopie_PuisRienAFaire()
    {
        await SaveAsync("connaissance_arcane");
        var before = await File.ReadAllTextAsync(FilePath);

        (await RunAsync()).Should().Be(0);

        (await File.ReadAllTextAsync(Backups.Should().ContainSingle().Subject)).Should().Be(before);
        (await new CharacterRepository(FilePath).GetAllAsync())[0].Certifications.Should().HaveCount(3);

        (await RunAsync()).Should().Be(0);
        _output.ToString().Should().Contain("Rien à convertir.");
        Backups.Should().ContainSingle();
    }

    /// <summary>Une option mal écrite ne doit pas lancer la conversion.</summary>
    [Fact]
    public async Task OptionInconnue_Refusee()
    {
        await SaveAsync("connaissance_arcane");

        (await RunAsync("--chek")).Should().Be(1);

        Backups.Should().BeEmpty();
    }

    /// <summary>L'API qui tourne relit les fiches converties par la commande, au lieu de les écraser.</summary>
    [Fact]
    public async Task ApiEnMarche_RelitLesFichesConverties()
    {
        await SaveAsync("connaissance_arcane");
        var running = new CharacterRepository(FilePath);
        (await running.GetAllAsync())[0].Certifications.Should().BeEmpty();

        await RunAsync();
        await running.SaveAsync(new Character { Name = "Ysolde" });

        var all = await new CharacterRepository(FilePath).GetAllAsync();
        all.Select(character => character.Name).Should().Equal("Aldric", "Ysolde");
        all[0].Certifications.Should().HaveCount(3);
    }

    private async Task SaveAsync(string traitId)
        => await new CharacterRepository(FilePath).SaveAsync(new Character { Name = "Aldric", EquippedTraitIds = [traitId] });

    private Task<int> RunAsync(params string[] options)
        => ConvertCharactersCommand.RunAsync(_services, [ConvertCharactersCommand.Name, .. options], FilePath, _output);
}
