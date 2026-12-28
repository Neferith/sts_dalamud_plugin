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
            .Where(effect => effect.Type == TraitEffectType.RollMode && effect.AppliesTo(action))
            .Select(effect => effect.ForcedMode)
            .OfType<RollMode>()
            .ToList();

    /// <summary>Retourne le mode imposé par l'ensemble des traits applicables.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action ayant déclenché le jet, ou null pour un jet libre.</param>
    /// <returns>Le mode imposé, Normal s'ils se contredisent, ou null si aucun trait n'en impose.</returns>
    public static RollMode? ForcedMode(IReadOnlyList<Trait> traits, RollAction? action)
        => ForcedModes(traits, action) is { Count: > 0 } modes ? CombineModes(modes).Mode : null;

    /// <summary>Baisse du palier de réussite. Non cumulable : le trait le plus fort l'emporte.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action lancée, ou null pour un jet libre.</param>
    /// <param name="isReroll">Indique si le jet est un reroll.</param>
    /// <returns>La baisse et le nom du trait, ou 0 et null si aucun trait n'en donne.</returns>
    public static (int Value, string? TraitName) PalierReduction(
        IReadOnlyList<Trait> traits, RollAction? action, bool isReroll)
    {
        var best = (Value: 0, TraitName: (string?)null);
        foreach (var trait in traits)
            foreach (var effect in trait.Effects ?? [])
                if (effect.Type == TraitEffectType.Threshold
                    && -effect.Value > best.Value
                    && Plays(effect.Trigger, isReroll, hasZero: false)
                    && effect.AppliesTo(action))
                    best = (-effect.Value, trait.Name);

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
        var hasZero = dice.Values.Contains(10);
        // Les effets de chaque jet d'abord : leurs traits sont nommés en premier.
        var playing = traits
            .SelectMany(trait => (trait.Effects ?? []).Select(effect => (Trait: trait, Effect: effect)))
            .Where(item => item.Effect.Type != TraitEffectType.Manual
                && Plays(item.Effect.Trigger, isReroll, hasZero)
                && item.Effect.AppliesTo(action))
            .OrderBy(item => TriggerOrder(item.Effect.Trigger))
            .ToList();
        logger.Debug($"[STS] Effets des traits — {traits.Count} traits, action={action?.Name ?? "aucune"}, reroll={isReroll}");
        foreach (var (trait, effect) in playing)
            logger.Debug($"[STS] Trait '{trait.Name}' — {effect.Type} {effect.Value}, moment={effect.Trigger}");

        var successes = playing.Where(item => item.Effect.Type == TraitEffectType.Successes).ToList();
        var bonuses = successes.Where(item => item.Effect.Value > 0).ToList();
        var maluses = successes.Where(item => item.Effect.Value < 0).ToList();
        var borrowed = playing
            .Where(item => item.Effect.Type == TraitEffectType.BonusesOf)
            .Select(item => (item.Trait.Name, Value: BonusesOf(item.Effect.From, traits, action, isReroll, hasZero)))
            .Where(item => item.Value > 0)
            .ToList();
        return new AppliedTraitEffects(
            bonuses.Sum(item => item.Effect.Value) + borrowed.Sum(item => item.Value),
            -maluses.Sum(item => item.Effect.Value),
            playing.Where(item => item.Effect.Type == TraitEffectType.Rerolls).Sum(item => item.Effect.Value),
            ForcedMode(traits, action),
            [.. bonuses.Select(item => item.Trait.Name), .. borrowed.Select(item => item.Name)],
            maluses.Select(item => item.Trait.Name).ToList());
    }

    /// <summary>
    /// Réussites en plus que donnerait le même jet s'il était d'un autre type. Un bonus qui vaut déjà pour ce jet
    /// ne compte pas deux fois.
    /// </summary>
    private static int BonusesOf(
        string? typeId, IReadOnlyList<Trait> traits, RollAction? action, bool isReroll, bool hasZero)
    {
        if (typeId is null || action is null) return 0;

        var others = action.ResolveDetails()
            .Select(details => new RollAction { Details = details with { TypeId = typeId } })
            .ToList();
        return traits
            .SelectMany(trait => trait.Effects ?? [])
            .Where(effect => effect.Type == TraitEffectType.Successes
                && effect.Value > 0
                && Plays(effect.Trigger, isReroll, hasZero)
                && !effect.AppliesTo(action)
                && others.Any(effect.AppliesTo))
            .Sum(effect => effect.Value);
    }

    private static bool Plays(EffectTrigger trigger, bool isReroll, bool hasZero) => trigger switch
    {
        EffectTrigger.Always => true,
        EffectTrigger.OnReroll => isReroll,
        EffectTrigger.OnZero => hasZero,
        _ => false,
    };

    private static int TriggerOrder(EffectTrigger trigger) => trigger switch
    {
        EffectTrigger.Always => 0,
        EffectTrigger.OnZero => 1,
        _ => 2,
    };
}
