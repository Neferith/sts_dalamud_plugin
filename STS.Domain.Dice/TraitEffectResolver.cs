using Sts.Domain;
using STS.Domain;

namespace Sts.Domain.Dice;

/// <summary>Résout les effets des traits sur un jet de dés.</summary>
public static class TraitEffectResolver
{
    /// <summary>Combine des modes : les mêmes ne se cumulent pas, avantage et désavantage s'annulent.</summary>
    /// <param name="modes">Modes demandés par le joueur et les traits.</param>
    /// <returns>Le mode du jet, et si deux modes contraires se sont annulés.</returns>
    public static (RollMode Mode, bool Cancelled) CombineModes(params IReadOnlyCollection<RollMode> modes)
        => (modes.Contains(RollMode.Avantage), modes.Contains(RollMode.Desavantage)) switch
        {
            (true, true) => (RollMode.Normal, true),
            (true, false) => (RollMode.Avantage, false),
            (false, true) => (RollMode.Desavantage, false),
            _ => (RollMode.Normal, false),
        };

    /// <summary>Modes imposés par les traits applicables.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action ayant déclenché le jet, ou null pour un jet libre.</param>
    /// <returns>Un mode par effet, sans les combiner.</returns>
    public static IReadOnlyList<RollMode> ForcedModes(IReadOnlyList<Trait> traits, RollAction? action)
        => traits
            .SelectMany(trait => trait.Effects ?? [])
            .Where(effect => effect.Type == TraitEffectType.ForceRollMode && effect.AppliesTo(action))
            .Select(effect => effect.ForcedMode)
            .OfType<RollMode>()
            .ToList();

    /// <summary>Retourne le mode imposé par l'ensemble des traits applicables.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action ayant déclenché le jet, ou null pour un jet libre.</param>
    /// <returns>Le mode imposé, Normal s'ils se contredisent, ou null si aucun trait n'en impose.</returns>
    public static RollMode? ForcedMode(IReadOnlyList<Trait> traits, RollAction? action)
        => ForcedModes(traits, action) is { Count: > 0 } modes ? CombineModes(modes).Mode : null;

    /// <summary>Baisse du palier de réussite pour un reroll. Non cumulable : le trait le plus fort l'emporte.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action relancée, ou null pour un jet libre.</param>
    /// <returns>La baisse et le nom du trait, ou 0 et null si aucun trait n'en donne.</returns>
    public static (int Value, string? TraitName) RerollPalierReduction(IReadOnlyList<Trait> traits, RollAction? action)
    {
        var best = (Value: 0, TraitName: (string?)null);
        foreach (var trait in traits)
            foreach (var effect in trait.Effects ?? [])
                if (effect.Type == TraitEffectType.BonusPalier && effect.Value > best.Value && effect.AppliesTo(action))
                    best = (effect.Value, trait.Name);

        return best;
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

        var bonus = 0;
        var names = new List<string>();
        foreach (var trait in traits.Where(t => t.Effects != null))
            foreach (var e in trait.Effects!)
                if (e.Type == TraitEffectType.BonusSuccessOnReroll && e.AppliesTo(action))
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
        var forcedMode = ForcedMode(traits, action);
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
                var matches = effect.AppliesTo(action);
                logger.Debug($"[STS] Trait '{trait.Name}' — type={effect.Type}, context={effect.Context ?? "null"}, matches={matches}");
                if (!matches) continue;

                switch (effect.Type)
                {
                    case TraitEffectType.BonusRerolls:
                        bonusRerolls += effect.Value;
                        logger.Debug($"[STS] → BonusRerolls +{effect.Value}, total={bonusRerolls}");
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
                    case TraitEffectType.ForceRollMode:
                    case TraitEffectType.BonusPalier:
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
        if (!dice.Values.Any(v => v == 10)) return (0, []);

        var bonus = 0;
        var names = new List<string>();
        foreach (var trait in traits.Where(t => t.Effects != null))
            foreach (var e in trait.Effects!)
                if (e.Type == TraitEffectType.BonusSuccessOnZero && e.AppliesTo(action))
                {
                    bonus += e.Value;
                    names.Add(trait.Name);
                }

        return (bonus, names);
    }
}
