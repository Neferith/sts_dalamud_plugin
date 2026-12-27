using FluentAssertions;
using Sts.Domain.Content.UseCases;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests.Reference;

/// <summary>Tests de l'import des données de référence.</summary>
public class ImportReferenceDataUseCaseTests
{
    /// <summary>L'essai annonce tout et n'écrit rien.</summary>
    [Fact]
    public async Task Essai_AnnonceSansEcrire()
    {
        var source = new FakeReferenceDataSource(new());

        var report = await new ImportReferenceDataUseCase(source).ExecuteAsync(ReferenceTestData.Build(), checkOnly: true);

        report.Added.Should().HaveCount(7);
        source.Writes.Should().Be(0);
    }

    /// <summary>Le premier import remplit la base, le second n'a rien à faire.</summary>
    [Fact]
    public async Task Import_BaseVidePuisRelance()
    {
        var source = new FakeReferenceDataSource(new());
        var import = new ImportReferenceDataUseCase(source);

        await import.ExecuteAsync(ReferenceTestData.Build(), checkOnly: false);
        var again = await import.ExecuteAsync(ReferenceTestData.Build(), checkOnly: false);

        source.Load().Should().BeEquivalentTo(ReferenceTestData.Build());
        again.Should().BeEquivalentTo(new ReferenceImportReport([], [], [], []));
        source.Writes.Should().Be(1);
    }

    /// <summary>Un élément modifié dans l'admin est annoncé avec ses champs avant d'être remplacé.</summary>
    [Fact]
    public async Task Import_ElementModifie_AnnonceLesChampsPuisRemplace()
    {
        var edited = ReferenceTestData.Build();
        edited.Traits[0].Name = "Archer d'élite";
        edited.Traits[0].Effects[0].Value = 3;
        var source = new FakeReferenceDataSource(edited);

        var report = await new ImportReferenceDataUseCase(source).ExecuteAsync(ReferenceTestData.Build(), checkOnly: false);

        report.Replaced.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new ReferenceImportItem("trait", "Archer", ["name", "effects"]));
        report.Added.Should().BeEmpty();
        source.Load().Should().BeEquivalentTo(ReferenceTestData.Build());
    }

    /// <summary>Ce qui n'est que dans la base est signalé, jamais supprimé.</summary>
    [Fact]
    public async Task Import_ElementAbsentDuFichier_SignaleEtConserve()
    {
        var data = ReferenceTestData.Build();
        data.Jobs.Add(new() { Id = "maison", Name = "Job maison" });
        var source = new FakeReferenceDataSource(data);

        var report = await new ImportReferenceDataUseCase(source).ExecuteAsync(ReferenceTestData.Build(), checkOnly: false);

        report.OnlyInDatabase.Should().ContainSingle().Which.Name.Should().Be("Job maison");
        source.Load().Jobs.Should().Contain(job => job.Id == "maison");
    }

    /// <summary>Un fichier invalide laisse la base intacte.</summary>
    [Fact]
    public async Task Import_FichierInvalide_NEcritRien()
    {
        var source = new FakeReferenceDataSource(new());
        var file = ReferenceTestData.Build();
        file.ActionTypes.Clear();

        var report = await new ImportReferenceDataUseCase(source).ExecuteAsync(file, checkOnly: false);

        report.Problems.Should().Contain("trait « Archer » : type inconnu « attaque »");
        source.Writes.Should().Be(0);
    }

    /// <summary>Un identifiant en double dans le fichier est une erreur, pas un remplacement.</summary>
    [Fact]
    public async Task Import_DoublonDansLeFichier_Refuse()
    {
        var file = ReferenceTestData.Build();
        file.Jobs.Add(new() { Id = "barde", Name = "Bis" });

        var report = await new ImportReferenceDataUseCase(new FakeReferenceDataSource(new())).ExecuteAsync(file, checkOnly: true);

        report.Problems.Should().Equal("job « Bis » : identifiant « barde » en double");
    }
}
