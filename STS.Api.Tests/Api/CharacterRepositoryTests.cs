using FluentAssertions;
using Sts.Api.Repositories;
using Sts.Domain.Character;
using Xunit;

namespace Sts.Api.Tests.Api;

/// <summary>Tests de l'enregistrement des fiches, sur un vrai fichier.</summary>
public sealed class CharacterRepositoryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sts-fiches-").FullName;

    private string FilePath => Path.Combine(_folder, "characters.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Une fiche renvoyée par une version 25.5 garde ses avoirs et ses quantités, jusque dans le fichier.</summary>
    [Fact]
    public async Task Enregistrement_ParUneAncienneVersion_GardeLesNouveauxChamps()
    {
        var id = Guid.NewGuid();
        var repository = new CharacterRepository(FilePath);
        await repository.SaveAsync(Sheet(id, "Aldric", credits: 7, quantity: 3));

        await repository.SaveAsync(Sheet(id, "Aldric Vauquelin", credits: null, quantity: null, format: null));

        var saved = await ReadAgainAsync(id);
        saved.Name.Should().Be("Aldric Vauquelin");
        saved.Credits.Should().Be(7);
        saved.Inventory[0].Quantity.Should().Be(3);
    }

    /// <summary>Le format est écrit avec la fiche : la version qui la relit et la renvoie n'a rien à faire de plus.</summary>
    [Fact]
    public async Task Enregistrement_EcritLeFormat()
    {
        var id = Guid.NewGuid();
        await new CharacterRepository(FilePath).SaveAsync(Sheet(id, "Aldric", credits: null, quantity: null, format: null));

        (await ReadAgainAsync(id)).Format.Should().Be(Character.CurrentFormat);
    }

    /// <summary>Tomber à 0 est une valeur, pas un oubli.</summary>
    [Fact]
    public async Task Enregistrement_RemiseAZero()
    {
        var id = Guid.NewGuid();
        var repository = new CharacterRepository(FilePath);
        await repository.SaveAsync(Sheet(id, "Aldric", credits: 7, quantity: 3));

        await repository.SaveAsync(Sheet(id, "Aldric", credits: 0, quantity: 0));

        var saved = await ReadAgainAsync(id);
        saved.CompanyCredits.Should().Be(0);
        saved.Inventory[0].Quantity.Should().Be(0);
    }

    private static Character Sheet(Guid id, string name, int? credits, int? quantity, int? format = 26) => new()
    {
        Format = format,
        Id = id,
        Name = name,
        CompanyCredits = credits,
        Inventory = [new CharacterItem { Id = "potion", Name = "Potion", Quantity = quantity }],
    };

    private async Task<Character> ReadAgainAsync(Guid id)
        => (await new CharacterRepository(FilePath).GetByIdAsync(id))!;
}
