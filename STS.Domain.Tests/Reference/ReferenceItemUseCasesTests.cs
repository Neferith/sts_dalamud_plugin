using FluentAssertions;
using Sts.Domain.Content.UseCases;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests.Reference;

/// <summary>Tests de création, de modification et de suppression d'un élément de référence.</summary>
public class ReferenceItemUseCasesTests
{
    private readonly FakeReferenceDataSource _source = new(ReferenceTestData.Build());

    /// <summary>Un élément valide est ajouté seul.</summary>
    [Fact]
    public async Task Create_Valide_Ajoute()
    {
        var result = await new CreateReferenceItemUseCase<JobData>(_source).ExecuteAsync(new() { Id = "sage", Name = "Sage" });

        result.Status.Should().Be(ReferenceChangeStatus.Done);
        _source.Load().Jobs.Select(job => job.Id).Should().Equal("barde", "sage");
    }

    /// <summary>Un identifiant déjà pris n'écrase rien.</summary>
    [Fact]
    public async Task Create_IdentifiantPris_Refuse()
    {
        var result = await new CreateReferenceItemUseCase<JobData>(_source).ExecuteAsync(new() { Id = "barde", Name = "Autre" });

        result.Status.Should().Be(ReferenceChangeStatus.Duplicate);
        _source.Writes.Should().Be(0);
    }

    /// <summary>Un élément incohérent n'est pas écrit, et le motif est rendu.</summary>
    [Fact]
    public async Task Create_Incoherent_RefuseAvecLeMotif()
    {
        var result = await new CreateReferenceItemUseCase<ActionData>(_source).ExecuteAsync(new()
        {
            Id = "ombre",
            Name = "Se cacher",
            Details = new() { Type = "discretion", Values = new() { ["distance"] = "contact" } },
        });

        result.Status.Should().Be(ReferenceChangeStatus.Refused);
        result.Problems.Should().Equal("action « Se cacher » : « Discrétion » n'a pas de caractéristique « Distance »");
        _source.Writes.Should().Be(0);
    }

    /// <summary>L'identifiant vient de l'adresse, pas du corps de la requête.</summary>
    [Fact]
    public async Task Update_Valide_RemplaceSansChangerLIdentifiant()
    {
        var result = await new UpdateReferenceItemUseCase<JobData>(_source)
            .ExecuteAsync("barde", new() { Id = "autre", Name = "Barde royal" });

        result.Status.Should().Be(ReferenceChangeStatus.Done);
        _source.Load().Jobs.Should().ContainSingle().Which.Should().BeEquivalentTo(new JobData { Id = "barde", Name = "Barde royal" });
    }

    /// <summary>Un élément absent n'est pas créé par une modification.</summary>
    [Fact]
    public async Task Update_Absent_Introuvable()
    {
        var result = await new UpdateReferenceItemUseCase<JobData>(_source).ExecuteAsync("mage", new() { Name = "Mage" });

        result.Status.Should().Be(ReferenceChangeStatus.NotFound);
        _source.Writes.Should().Be(0);
    }

    /// <summary>Retirer une valeur encore utilisée est refusé, avec les éléments concernés.</summary>
    [Fact]
    public async Task Update_RetireUneValeurUtilisee_Refuse()
    {
        var distance = _source.Load().Characteristics[0];
        distance.Values.RemoveAll(value => value.Id == "contact");

        var result = await new UpdateReferenceItemUseCase<CharacteristicData>(_source).ExecuteAsync("distance", distance);

        result.Status.Should().Be(ReferenceChangeStatus.Refused);
        result.Problems.Should().Equal("action « Attaque mêlée » : « Distance » n'a pas de valeur « contact »");
        _source.Writes.Should().Be(0);
    }

    /// <summary>Retirer une caractéristique d'un type est refusé tant qu'elle sert.</summary>
    [Fact]
    public async Task Update_RetireUneCaracteristiqueUtilisee_Refuse()
    {
        var result = await new UpdateReferenceItemUseCase<ActionTypeData>(_source)
            .ExecuteAsync("attaque", new() { Name = "Attaque" });

        result.Problems.Should().Equal(
            "action « Attaque mêlée » : « Attaque » n'a pas de caractéristique « Distance »",
            "trait « Archer » : « Attaque » n'a pas de caractéristique « Distance »");
    }

    /// <summary>Renommer ne casse aucun lien.</summary>
    [Fact]
    public async Task Update_Renomme_Accepte()
    {
        var type = _source.Load().ActionTypes[0];
        type.Name = "Assaut";

        var result = await new UpdateReferenceItemUseCase<ActionTypeData>(_source).ExecuteAsync("attaque", type);

        result.Status.Should().Be(ReferenceChangeStatus.Done);
    }

    /// <summary>Un type utilisé ne se supprime pas.</summary>
    [Fact]
    public async Task Delete_Utilise_RefuseEtDitParQuoi()
    {
        var result = await new DeleteReferenceItemUseCase<ActionTypeData>(_source).ExecuteAsync("attaque");

        result.Status.Should().Be(ReferenceChangeStatus.Refused);
        result.Problems.Should().Equal(
            "action « Attaque mêlée » : type inconnu « attaque »",
            "trait « Archer » : type inconnu « attaque »");
        _source.Writes.Should().Be(0);
    }

    /// <summary>Un élément libre se supprime, un absent est signalé.</summary>
    [Fact]
    public async Task Delete_LibrePuisAbsent()
    {
        var delete = new DeleteReferenceItemUseCase<ActionTypeData>(_source);

        (await delete.ExecuteAsync("discretion")).Status.Should().Be(ReferenceChangeStatus.Done);
        (await delete.ExecuteAsync("discretion")).Status.Should().Be(ReferenceChangeStatus.NotFound);
        _source.Load().ActionTypes.Select(type => type.Id).Should().Equal("attaque");
    }

    /// <summary>Un problème déjà en base n'empêche pas de modifier autre chose.</summary>
    [Fact]
    public async Task Update_ProblemeDejaPresent_NeBloquePasLeReste()
    {
        var data = ReferenceTestData.Build();
        data.Traits[0].Category = "Ancienne";
        var source = new FakeReferenceDataSource(data);

        var result = await new UpdateReferenceItemUseCase<JobData>(source).ExecuteAsync("barde", new() { Name = "Barde royal" });

        result.Status.Should().Be(ReferenceChangeStatus.Done);
    }
}
