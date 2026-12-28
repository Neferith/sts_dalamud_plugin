using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.Repository;
using Xunit;

namespace STSPlugin.Tests.Repository;

/// <summary>Tests des fiches enregistrées sur le PC, dans un dossier temporaire.</summary>
public sealed class LocalCharacterRepositoryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sts-fiches-").FullName;
    private readonly LocalCharacterRepository _repository;

    /// <summary>Crée un dépôt vide.</summary>
    public LocalCharacterRepositoryTests() => _repository = new LocalCharacterRepository(_folder);

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Une fiche de la 25.5 est convertie au chargement, et l'ancienne gardée à côté.</summary>
    [Fact]
    public async Task GetAll_FicheAncienne_ConvertieAvecUneCopie()
    {
        var character = new Character { Name = "Aldric", EquippedTraitIds = ["pistolero", "connaissance_arcane"] };
        await _repository.SaveAsync(character);

        var first = (await _repository.GetAllAsync()).Single();
        var second = (await _repository.GetAllAsync()).Single();

        first.EquippedTraitIds.Should().Equal("pistolero");
        first.Certifications.Should().HaveCount(3);
        second.Certifications.Select(item => item.Id).Should().Equal(first.Certifications.Select(item => item.Id));
        File.ReadAllText(Directory.GetFiles(_folder, "*.avant-26").Single()).Should().Contain("connaissance_arcane");
    }

    /// <summary>Une fiche déjà au nouveau format n'est ni réécrite, ni copiée.</summary>
    [Fact]
    public async Task GetAll_FicheActuelle_PasTouchee()
    {
        await _repository.SaveAsync(new Character { Name = "Ysolde", EquippedTraitIds = ["pistolero"] });

        (await _repository.GetAllAsync()).Should().ContainSingle();

        Directory.GetFiles(_folder).Should().ContainSingle();
    }

    /// <summary>Si la fiche convertie ne peut pas être enregistrée, elle s'affiche quand même.</summary>
    [Fact]
    public async Task GetAll_EnregistrementImpossible_RendLaFicheConvertie()
    {
        var character = new Character { Name = "Aldric", EquippedTraitIds = ["connaissance_arcane"] };
        await _repository.SaveAsync(character);
        // La copie ne peut pas s'écrire : un dossier porte déjà son nom.
        Directory.CreateDirectory(Path.Combine(_folder, $"{character.Id}.json.avant-26"));

        (await _repository.GetAllAsync()).Single().Certifications.Should().HaveCount(3);
        (await File.ReadAllTextAsync(Path.Combine(_folder, $"{character.Id}.json"))).Should().Contain("connaissance_arcane");
    }
}
