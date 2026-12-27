using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;
using Sts.Infrastructure.Data.Entities;
using Sts.Infrastructure.DataSources;
using Xunit;

namespace Sts.Api.Tests.Reference;

/// <summary>Tests de l'enregistrement des données de référence dans une vraie base SQLite.</summary>
public sealed class SqliteReferenceDataSourceTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    /// <summary>Une migration oubliée empêcherait l'API de démarrer.</summary>
    [Fact]
    public void Migrations_DecriventTousLesModeles()
    {
        using var db = _database.Migrate().Open();

        db.Database.HasPendingModelChanges().Should().BeFalse();
    }

    /// <summary>Les règles du site, déjà en production, traversent la migration.</summary>
    [Fact]
    public void Migration_BaseExistante_GardeLesReglesDuSite()
    {
        using (var db = _database.Open())
        {
            db.GetService<IMigrator>().Migrate("InitRules");
            db.Sections.Add(new SectionEntity { Id = "s", Title = "Combat", Order = 1 });
            db.SaveChanges();
        }

        _database.Migrate();

        using var migrated = _database.Open();
        migrated.Sections.Should().ContainSingle().Which.Title.Should().Be("Combat");
        _database.Load().IsComplete().Should().BeFalse();
    }

    /// <summary>Tout le fichier livré ressort à l'identique, ordre compris.</summary>
    [Fact]
    public async Task Save_FichierLivre_RessortIdentique()
    {
        await _database.Migrate().FillAsync();

        ReferenceJson.Serialize(_database.Load()).Should().Be(TemporaryDatabase.ReferenceText);
    }

    /// <summary>Remplacer un élément garde sa place, en ajouter un le met à la fin.</summary>
    [Fact]
    public async Task Save_RemplaceSurPlaceEtAjouteALaFin()
    {
        await _database.Migrate().FillAsync();
        var before = TemporaryDatabase.ReferenceData.Traits;
        var edited = before[3];
        edited.Effects = [new() { Type = "BonusRerolls", Value = 9 }];

        await using (var db = _database.Open())
            await new SqliteReferenceDataSource(db).SaveAsync(new()
            {
                Traits = [edited, new() { Id = "nouveau", Name = "Nouveau", Category = "Job" }],
            });

        var after = _database.Load().Traits;
        after.Select(trait => trait.Id).Should().Equal([.. before.Select(trait => trait.Id), "nouveau"]);
        after[3].Effects.Should().ContainSingle().Which.Value.Should().Be(9);
    }

    /// <summary>Une seule erreur annule tout ce qui était demandé.</summary>
    [Fact]
    public async Task Save_UneErreur_NEcritRien()
    {
        _database.Migrate();
        await using var db = _database.Open();

        var save = () => new SqliteReferenceDataSource(db).SaveAsync(new()
        {
            Jobs = [new() { Id = "sage", Name = "Sage" }],
            Abilities = [new() { Id = "arc", Name = null! }],
        });

        await save.Should().ThrowAsync<DbUpdateException>();
        _database.Load().Jobs.Should().BeEmpty();
    }

    /// <summary>La suppression ne touche que l'élément demandé.</summary>
    [Fact]
    public async Task Delete_RetireUnSeulElement()
    {
        await _database.Migrate().FillAsync();

        await using (var db = _database.Open())
            await new SqliteReferenceDataSource(db).DeleteAsync<TraitData>("archer-inconnu");
        await using (var db = _database.Open())
            await new SqliteReferenceDataSource(db).DeleteAsync<TraitData>("parieur");

        var expected = TemporaryDatabase.ReferenceData.Traits.Select(trait => trait.Id).Where(id => id != "parieur");
        _database.Load().Traits.Select(trait => trait.Id).Should().Equal(expected);
    }
}
