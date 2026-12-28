using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;

namespace STS.Domain.Tests.Reference;

/// <summary>Petit jeu de données de référence valide.</summary>
internal static class ReferenceTestData
{
    /// <summary>Construit un nouveau jeu, que le test peut modifier.</summary>
    internal static DataModel Build() => ReferenceJson.Parse("""
        {
          "characteristics": [{ "id": "distance", "name": "Distance",
            "values": [{ "id": "contact", "name": "Contact" }, { "id": "a_distance", "name": "À distance" }] }],
          "actionTypes": [
            { "id": "attaque", "name": "Attaque", "requirements": ["Weapon"], "characteristics": [{ "id": "distance" }] },
            { "id": "discretion", "name": "Discrétion" }],
          "actions": [{ "id": "melee", "name": "Attaque mêlée", "contexts": ["attaque_melee"],
            "details": { "type": "attaque", "values": { "distance": "contact" } } }],
          "abilities": [{ "id": "arc", "name": "Arc", "category": "Weapon",
            "levels": [{ "level": 1, "description": "Base", "usageLimit": { "count": 1, "per": "Combat" } }] }],
          "jobs": [{ "id": "barde", "name": "Barde", "primaryWeaponId": "arc" }],
          "traits": [{ "id": "archer", "name": "Archer", "category": "Job", "requiredJobIds": ["barde"],
            "usageLimit": { "count": 1, "per": "Event" }, "activation": { "mode": "Stance", "label": "Archer" }, "effects": [{ "type": "Successes", "value": 1,
              "when": { "type": "attaque", "values": { "distance": "a_distance" } } }] }]
        }
        """);
}

/// <summary>Source en mémoire. Chaque lecture rend une copie, comme une vraie base.</summary>
internal sealed class FakeReferenceDataSource(DataModel data) : IReferenceDataSource
{
    private string _json = ReferenceJson.Serialize(data);

    /// <summary>Nombre d'écritures demandées.</summary>
    internal int Writes { get; private set; }

    public DataModel Load() => ReferenceJson.Parse(_json);

    public Task SaveAsync(DataModel changes)
    {
        var data = Load();
        Upsert(data.Characteristics, changes.Characteristics);
        Upsert(data.ActionTypes, changes.ActionTypes);
        Upsert(data.Actions, changes.Actions);
        Upsert(data.Traits, changes.Traits);
        Upsert(data.Jobs, changes.Jobs);
        Upsert(data.Abilities, changes.Abilities);
        return WriteAsync(data);
    }

    public Task DeleteAsync<T>(string id) where T : class, IHasId
    {
        var data = Load();
        data.ListOf<T>().RemoveAll(item => item.Id == id);
        return WriteAsync(data);
    }

    private Task WriteAsync(DataModel data)
    {
        Writes++;
        _json = ReferenceJson.Serialize(data);
        return Task.CompletedTask;
    }

    private static void Upsert<T>(List<T> items, List<T> changes) where T : IHasId
    {
        foreach (var change in changes)
        {
            var index = items.FindIndex(item => item.Id == change.Id);
            if (index < 0) items.Add(change);
            else items[index] = change;
        }
    }
}
