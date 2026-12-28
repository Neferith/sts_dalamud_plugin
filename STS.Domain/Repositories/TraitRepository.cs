using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain.DataSource;
using Sts.Domain;
using STS.Domain;

namespace Sts.Domain.Repository;

/// <summary>
/// Contrat d'accès aux traits du système.
/// </summary>
public interface TraitRepository
{
    /// <summary>Retourne tous les traits disponibles.</summary>
    IReadOnlyList<Trait> GetAll();

    /// <summary>Retourne un trait par son identifiant, ou null s'il n'existe pas.</summary>
    Trait? GetById(string id);

    /// <summary>Retourne tous les traits d'une catégorie donnée.</summary>
    IReadOnlyList<Trait> GetByCategory(TraitCategory category);

    /// <summary>Retourne tous les traits accessibles pour un job donné (null = traits sans job requis).</summary>
    IReadOnlyList<Trait> GetByJobId(string? jobId);
}

/// <summary>
/// Implémentation par défaut de <see cref="TraitRepository"/>.
/// Charge les données depuis la source et les conserve en cache mémoire.
/// </summary>
public class DefaultTraitRepository : TraitRepository
{
    private readonly IReadOnlyDictionary<string, Trait> _cache;

    /// <summary>Charge les traits.</summary>
    /// <param name="dataSource">Source des données.</param>
    /// <param name="logger">Reçoit ce qui est illisible : l'effet, ou tous ceux du trait, sont ignorés.</param>
    public DefaultTraitRepository(IDataSource dataSource, IStsLogger? logger = null)
    {
        var data = dataSource.Load();
        var reader = new ActionDetailsReader(data);
        _cache = data.Traits
            .Select(trait => MapTrait(trait, reader, logger ?? NullStsLogger.Instance))
            .ToDictionary(t => t.Id);
    }

    /// <inheritdoc/>
    public IReadOnlyList<Trait> GetAll()
        => [.. _cache.Values];

    /// <inheritdoc/>
    public Trait? GetById(string id)
        => _cache.TryGetValue(id, out var trait) ? trait : null;

    /// <inheritdoc/>
    public IReadOnlyList<Trait> GetByCategory(TraitCategory category)
        => [.. _cache.Values.Where(t => t.Category == category)];

    /// <inheritdoc/>
    public IReadOnlyList<Trait> GetByJobId(string? jobId)
        => [.. _cache.Values.Where(t =>
            t.RequiredJobIds == null ||
            t.RequiredJobIds.Count == 0 ||
            (jobId != null && t.RequiredJobIds.Contains(jobId)))];

    // --- mapping ---

    private static Trait MapTrait(TraitData data, ActionDetailsReader reader, IStsLogger logger)
    {
        // Support both legacy requiredJobId and new requiredJobIds
        List<string>? jobIds = null;
        if (data.RequiredJobIds != null && data.RequiredJobIds.Count > 0)
            jobIds = data.RequiredJobIds;
        else if (!string.IsNullOrEmpty(data.RequiredJobId))
            jobIds = [data.RequiredJobId];

        return new Trait(
            Id: data.Id,
            Name: data.Name,
            Description: data.Description,
            Category: EnumNames.Read<TraitCategory>(data.Category),
            RequiredJobIds: jobIds,
            ExclusiveGroup: data.ExclusiveGroup,
            Effects: MapEffects(data, reader, logger),
            UsageLimit: UsageLimit.Read(data.UsageLimit),
            Activation: data.Activation is { } activation && EnumNames.TryRead<ActivationMode>(activation.Mode, out var mode)
                ? new TraitActivation(mode, activation.Label)
                : null
        );
    }

    private static List<TraitEffect> MapEffects(TraitData data, ActionDetailsReader reader, IStsLogger logger)
    {
        if (TraitEffectRules.FindProblem(data) is not { } problem)
            return data.Effects.Select(effect => MapEffect(data.Id, effect, reader, logger)).OfType<TraitEffect>().ToList();

        logger.Warning("[STS] Effets du trait {0} ignorés : {1}. Une mise à jour du plugin peut être nécessaire.", data.Id, problem);
        return [];
    }

    /// <summary>Rend null si l'effet est illisible : à moitié compris, il toucherait des jets qu'il ne vise pas.</summary>
    private static TraitEffect? MapEffect(
        string traitId, TraitEffectData data, ActionDetailsReader reader, IStsLogger logger)
    {
        if (TraitEffectRules.FindProblem(data, reader.Catalog) is { } problem)
        {
            logger.Warning("[STS] Effet ignoré sur le trait {0} : {1}.", traitId, problem);
            return null;
        }

        return new TraitEffect(
            Type: Enum.Parse<TraitEffectType>(data.Type),
            Value: data.Value,
            ForcedMode: EnumNames.Read<RollMode>(data.ForcedMode),
            Context: data.Context,
            When: ActionDetailsReader.ToCondition(data.When),
            Unless: ActionDetailsReader.ToCondition(data.Unless),
            WhenInactive: data.WhenInactive,
            Trigger: EnumNames.Read<EffectTrigger>(data.Trigger) ?? EffectTrigger.Always,
            From: data.From);
    }
}
