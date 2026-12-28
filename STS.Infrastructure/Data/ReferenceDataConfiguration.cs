using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sts.Domain.DataSource;

namespace Sts.Infrastructure.Data;

/// <summary>
/// Tables des données de référence. Une table par sorte d'élément ; les listes (effets, niveaux, valeurs…)
/// tiennent dans une colonne JSON.
/// </summary>
internal static class ReferenceDataConfiguration
{
    /// <summary>Colonne qui garde l'ordre d'affichage. Absente des modèles du domaine.</summary>
    internal const string Position = "Position";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Déclare les six tables.</summary>
    /// <param name="modelBuilder">Modèle à compléter.</param>
    internal static void AddReferenceData(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CharacteristicData>(e =>
        {
            Configure(e, "Characteristics");
            e.Property(item => item.Values).IsJson();
        });

        modelBuilder.Entity<ActionTypeData>(e =>
        {
            Configure(e, "ActionTypes");
            e.Property(item => item.Characteristics).IsJson();
            e.Property(item => item.Requirements).IsJson();
        });

        modelBuilder.Entity<ActionData>(e =>
        {
            Configure(e, "Actions");
            e.Property(item => item.Contexts).IsJson();
            e.Property(item => item.Details).IsJson();
            e.Property(item => item.Requirements).IsJson();
        });

        modelBuilder.Entity<TraitData>(e =>
        {
            Configure(e, "Traits");
            e.Ignore(item => item.RequiredJobId); // Ancien champ, refusé par ReferenceDataRules.
            e.Property(item => item.RequiredJobIds).IsJson();
            e.Ignore(item => item.UnknownFields); // Refusés par ReferenceDataRules.
            e.Property(item => item.Effects).IsJson();
            e.Property(item => item.Activation).IsJson();
            e.Property(item => item.UsageLimit).IsJson();
        });

        modelBuilder.Entity<JobData>(e => Configure(e, "Jobs"));

        modelBuilder.Entity<AbilityData>(e =>
        {
            Configure(e, "Abilities");
            e.Ignore(item => item.RequiredJobId);
            e.Property(item => item.RequiredJobIds).IsJson();
            e.Property(item => item.Levels).IsJson();
            e.Property(item => item.UsageLimit).IsJson();
        });
    }

    private static void Configure<T>(EntityTypeBuilder<T> entity, string table) where T : class, IHasId
    {
        entity.ToTable(table);
        entity.HasKey(item => item.Id);
        entity.Property<int>(Position);
    }

    private static void IsJson<T>(this PropertyBuilder<T> property)
        => property.HasConversion(
            value => Write(value),
            json => Read<T>(json),
            new ValueComparer<T>(
                (left, right) => Write(left) == Write(right),
                value => Write(value).GetHashCode(),
                value => Read<T>(Write(value))));

    private static string Write<T>(T value) => JsonSerializer.Serialize(value, JsonOptions);

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOptions)!;
}
