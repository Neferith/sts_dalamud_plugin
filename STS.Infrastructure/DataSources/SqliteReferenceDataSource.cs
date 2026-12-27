using Microsoft.EntityFrameworkCore;
using Sts.Domain.Content.DataSources;
using Sts.Domain.DataSource;
using Sts.Infrastructure.Data;

namespace Sts.Infrastructure.DataSources;

/// <summary>Implémentation SQLite de <see cref="IReferenceDataSource"/> via EF Core.</summary>
public sealed class SqliteReferenceDataSource(StsDbContext db) : IReferenceDataSource
{
    /// <inheritdoc/>
    public DataModel Load() => new()
    {
        Characteristics = LoadAll<CharacteristicData>(),
        ActionTypes = LoadAll<ActionTypeData>(),
        Actions = LoadAll<ActionData>(),
        Traits = LoadAll<TraitData>(),
        Jobs = LoadAll<JobData>(),
        Abilities = LoadAll<AbilityData>(),
    };

    /// <inheritdoc/>
    public async Task SaveAsync(DataModel changes)
    {
        await AddOrReplaceAsync(changes.Characteristics);
        await AddOrReplaceAsync(changes.ActionTypes);
        await AddOrReplaceAsync(changes.Actions);
        await AddOrReplaceAsync(changes.Traits);
        await AddOrReplaceAsync(changes.Jobs);
        await AddOrReplaceAsync(changes.Abilities);

        // Un seul enregistrement, donc une seule transaction.
        await db.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public Task DeleteAsync<T>(string id) where T : class, IHasId
        => db.Set<T>().Where(item => item.Id == id).ExecuteDeleteAsync();

    private List<T> LoadAll<T>() where T : class
        => db.Set<T>()
            .AsNoTracking()
            .OrderBy(item => EF.Property<int>(item, ReferenceDataConfiguration.Position))
            .ToList();

    private async Task AddOrReplaceAsync<T>(List<T> items) where T : class, IHasId
    {
        if (items.Count == 0) return;

        var last = await db.Set<T>()
            .MaxAsync(item => (int?)EF.Property<int>(item, ReferenceDataConfiguration.Position)) ?? 0;
        foreach (var item in items)
        {
            if (await db.Set<T>().FindAsync(item.Id) is { } existing)
            {
                db.Entry(existing).CurrentValues.SetValues(item);
                continue;
            }

            db.Add(item).Property<int>(ReferenceDataConfiguration.Position).CurrentValue = ++last;
        }
    }
}
