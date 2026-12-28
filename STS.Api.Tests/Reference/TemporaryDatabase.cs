using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;
using Sts.Infrastructure.Data;
using Sts.Infrastructure.DataSources;

namespace Sts.Api.Tests.Reference;

/// <summary>Vraie base SQLite dans un dossier temporaire, avec le schéma des migrations.</summary>
internal sealed class TemporaryDatabase : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sts-reference-").FullName;

    /// <summary>Chaîne de connexion. Sans pool, pour pouvoir supprimer le fichier.</summary>
    internal string ConnectionString => $"Data Source={Path.Combine(_folder, "sts.db")};Pooling=False";

    /// <summary>Fichier <c>reference.json</c> livré avec l'API.</summary>
    internal static string ReferenceFile => Path.Combine(AppContext.BaseDirectory, "reference.json");

    /// <summary>Contenu du fichier livré, sans les fins de ligne de Windows.</summary>
    internal static string ReferenceText => File.ReadAllText(ReferenceFile).ReplaceLineEndings("\n");

    /// <summary>Contenu du fichier livré.</summary>
    internal static DataModel ReferenceData => ReferenceJson.Parse(ReferenceText);

    /// <summary>Ouvre la base.</summary>
    internal StsDbContext Open()
        => new(new DbContextOptionsBuilder<StsDbContext>().UseSqlite(ConnectionString).Options);

    /// <summary>Crée le schéma.</summary>
    internal TemporaryDatabase Migrate()
    {
        using var db = Open();
        db.Database.Migrate();
        return this;
    }

    /// <summary>Remplit la base avec le fichier livré.</summary>
    internal async Task<TemporaryDatabase> FillAsync()
    {
        await using var db = Open();
        await new SqliteReferenceDataSource(db).SaveAsync(ReferenceData);
        return this;
    }

    /// <summary>Lit toutes les données avec une nouvelle connexion.</summary>
    internal DataModel Load()
    {
        using var db = Open();
        return new SqliteReferenceDataSource(db).Load();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
