using Sts.Domain;
using STS.Domain;

namespace Sts.Domain.Dice;

/// <summary>Résout les effets des traits sur un jet de dés.</summary>
public static class TraitEffectResolver
{
    /// <summary>Retourne le dernier mode imposé par les traits applicables.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action ayant déclenché le jet, ou null pour un jet libre.</param>
    /// <returns>Le mode imposé, ou null si aucun trait ne l'impose.</returns>
    public static RollMode? ForcedMode(IReadOnlyList<Trait> traits, RollAction? action)
    {
        var contexts = action?.Contexts ?? [];
        RollMode? forcedMode = null;

        foreach (var trait in traits)
        {
            if (trait.Effects is null) continue;
            foreach (var effect in trait.Effects)
            {
                var matches = effect.Context == null || contexts.Contains(effect.Context);
                if (matches && effect.Type == TraitEffectType.ForceRollMode)
                    forcedMode = effect.ForcedMode;
            }
        }

        return forcedMode;
    }

    /// <summary>Résout tous les effets des traits sur le set retenu.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action ayant déclenché le jet, ou null pour un jet libre.</param>
    /// <param name="dice">Set de dés retenu.</param>
    /// <param name="logger">Logger recevant les diagnostics.</param>
    /// <param name="isReroll">Indique si le jet est un reroll.</param>
    /// <returns>Les effets appliqués au jet.</returns>
    public static AppliedTraitEffects Resolve(
        IReadOnlyList<Trait> traits,
        RollAction? action,
        DiceSet dice,
        IStsLogger logger,
        bool isReroll = false)
    {
        var effects = ComputeTraitEffects(traits, action, logger, isReroll);
        var (zeroBonuses, zeroNames) = ComputeZeroBonuses(traits, dice, action);
        var finalEffects = zeroBonuses > 0
            ? effects with
            {
                BonusSuccesses = effects.BonusSuccesses + zeroBonuses,
                BonusTraitNames = [.. effects.BonusTraitNames, .. zeroNames]
            }
            : effects;

        if (isReroll)
        {
            var (rerollBonus, rerollNames) = ComputeRerollBonuses(traits, action);
            if (rerollBonus > 0)
                finalEffects = finalEffects with
                {
                    BonusSuccesses = finalEffects.BonusSuccesses + rerollBonus,
                    BonusTraitNames = [.. finalEffects.BonusTraitNames, .. rerollNames]
                };
        }

        return finalEffects;
    }

    private static (int Bonus, List<string> Names) ComputeRerollBonuses(
        IReadOnlyList<Trait> traits,
        RollAction? action)
    {
        if (traits.Count == 0) return (0, []);
        var contexts = action?.Contexts ?? [];

        var bonus = 0;
        var names = new List<string>();
        foreach (var trait in traits.Where(t => t.Effects != null))
            foreach (var e in trait.Effects!)
                if (e.Type == TraitEffectType.BonusSuccessOnReroll &&
                    (e.Context == null || contexts.Contains(e.Context)))
                {
                    bonus += e.Value;
                    names.Add(trait.Name);
                }

        return (bonus, names);
    }

    private static AppliedTraitEffects ComputeTraitEffects(
        IReadOnlyList<Trait> traits,
        RollAction? action,
        IStsLogger logger,
        bool isReroll = false)
    {
        if (traits.Count == 0)
        {
            logger.Debug("[STS] ComputeTraitEffects — aucun trait équipé");
            return AppliedTraitEffects.None;
        }

        var contexts = action?.Contexts ?? [];
        logger.Debug($"[STS] ComputeTraitEffects — {traits.Count} traits, action={action?.Name ?? "null"}, contexts=[{string.Join(",", contexts)}], isReroll={isReroll}");

        var bonusRerolls = 0;
        var bonusSuccess = 0;
        var malusSuccess = 0;
        RollMode? forcedMode = null;
        var bonusTraitNames = new List<string>();
        var malusTraitNames = new List<string>();


        foreach (var trait in traits)
        {
            if (trait.Effects is null)
            {
                logger.Debug($"[STS] Trait '{trait.Name}' — aucun effet");
                continue;
            }

            foreach (var effect in trait.Effects)
            {
                var matches = effect.Context == null || contexts.Contains(effect.Context);
                logger.Debug($"[STS] Trait '{trait.Name}' — type={effect.Type}, context={effect.Context ?? "null"}, matches={matches}");
                if (!matches) continue;

                switch (effect.Type)
                {
                    case TraitEffectType.BonusRerolls:
                        bonusRerolls += effect.Value;
                        logger.Debug($"[STS] → BonusRerolls +{effect.Value}, total={bonusRerolls}");
                        break;
                    case TraitEffectType.ForceRollMode:
                        forcedMode = effect.ForcedMode;
                        logger.Debug($"[STS] → ForceRollMode={forcedMode}");
                        break;
                    case TraitEffectType.BonusSuccess:
                        bonusSuccess += effect.Value;
                        bonusTraitNames.Add(trait.Name);
                        logger.Debug($"[STS] → BonusSuccess +{effect.Value}, total={bonusSuccess}");
                        break;
                    case TraitEffectType.MalusSuccess:
                        malusSuccess += effect.Value;
                        malusTraitNames.Add(trait.Name);
                        logger.Debug($"[STS] → MalusSuccess +{effect.Value}, total={malusSuccess}");
                        break;
                    case TraitEffectType.BonusPalier when isReroll:
                    case TraitEffectType.BonusSuccessOnZero:
                    case TraitEffectType.BonusSuccessOnReroll:
                    case TraitEffectType.Manual:
                        logger.Debug($"[STS] → {effect.Type} ignoré (géré ailleurs ou non applicable)");
                        break;
                }
            }
        }
        logger.Debug($"[STS] ComputeTraitEffects résultat — bonusSuccess={bonusSuccess}, malusSuccess={malusSuccess}, bonusRerolls={bonusRerolls}, forcedMode={forcedMode}");


        return new AppliedTraitEffects
            (
                bonusSuccess,
                malusSuccess,
                bonusRerolls,
                forcedMode,
                bonusTraitNames,
                malusTraitNames
            );
    }

    private static (int Bonus, List<string> Names) ComputeZeroBonuses(
        IReadOnlyList<Trait> traits,
        DiceSet dice,
        RollAction? action)
    {
        if (traits.Count == 0) return (0, []);
        var contexts = action?.Contexts ?? [];
        if (!dice.Values.Any(v => v == 10)) return (0, []);

        var bonus = 0;
        var names = new List<string>();
        foreach (var trait in traits.Where(t => t.Effects != null))
            foreach (var e in trait.Effects!)
                if (e.Type == TraitEffectType.BonusSuccessOnZero &&
                    (e.Context == null || contexts.Contains(e.Context)))
                {
                    bonus += e.Value;
                    names.Add(trait.Name);
                }

        return (bonus, names);
    }
}
