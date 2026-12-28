using System.Globalization;
using Sts.Domain;
using Sts.Domain.DataSource;

namespace Sts.Admin.Models;

/// <summary>Saisie et description des effets de trait.</summary>
public static class TraitEffectForm
{
    /// <summary>Ce qu'un effet peut changer, avec son libellé.</summary>
    public static IReadOnlyList<(TraitEffectType Type, string Label)> Types { get; } =
    [
        (TraitEffectType.Successes, "Réussites"),
        (TraitEffectType.Threshold, "Palier"),
        (TraitEffectType.RollMode, "Mode de jet"),
        (TraitEffectType.Rerolls, "Rerolls"),
        (TraitEffectType.Manual, "Géré à la main"),
    ];

    /// <summary>Moments proposés pour un effet.</summary>
    /// <param name="effect">Effet saisi.</param>
    /// <returns>Les moments possibles, avec leur libellé.</returns>
    public static IReadOnlyList<(EffectTrigger Trigger, string Label)> TriggersOf(TraitEffectData effect)
        => TraitEffectRules.TriggersOf(EnumNames.Read<TraitEffectType>(effect.Type) ?? TraitEffectType.Manual)
            .Select(trigger => (trigger, LabelOf(trigger)))
            .ToList();

    /// <summary>Change ce que fait l'effet, et retire ce qui n'a plus de sens.</summary>
    /// <param name="effect">Effet à modifier.</param>
    /// <param name="type">Nouveau type.</param>
    public static void ChangeType(TraitEffectData effect, string type)
    {
        effect.Type = type;
        if (TriggersOf(effect).All(item => item.Trigger.ToString() != effect.Trigger)) effect.Trigger = null;
        if (type != nameof(TraitEffectType.RollMode)) effect.ForcedMode = null;
        if (type is nameof(TraitEffectType.RollMode) or nameof(TraitEffectType.Manual)) effect.Value = 0;
    }

    /// <summary>Change le moment. « À chaque jet » n'est pas écrit dans les données.</summary>
    /// <param name="effect">Effet à modifier.</param>
    /// <param name="trigger">Nom du moment.</param>
    public static void ChangeTrigger(TraitEffectData effect, string? trigger)
        => effect.Trigger = trigger is null or nameof(EffectTrigger.Always) ? null : trigger;

    /// <summary>Résume un effet, sans les jets qu'il vise.</summary>
    /// <param name="effect">Effet à décrire.</param>
    /// <returns>« Réussites +1, si un 0 sort ».</returns>
    public static string Describe(TraitEffectData effect)
    {
        var type = EnumNames.Read<TraitEffectType>(effect.Type);
        var label = Types.FirstOrDefault(item => item.Type == type).Label ?? effect.Type;
        var value = type == TraitEffectType.RollMode
            ? $" : {(effect.ForcedMode == nameof(RollMode.Desavantage) ? "désavantage" : "avantage")}"
            : effect.Value == 0 ? "" : $" {effect.Value.ToString("+0;-0", CultureInfo.InvariantCulture)}";
        var moment = EnumNames.Read<EffectTrigger>(effect.Trigger) is { } trigger and not EffectTrigger.Always
            ? $", {LabelOf(trigger).ToLowerInvariant()}"
            : "";
        return label + value + moment;
    }

    private static string LabelOf(EffectTrigger trigger) => trigger switch
    {
        EffectTrigger.OnReroll => "Au reroll",
        EffectTrigger.OnZero => "Si un 0 sort",
        _ => "À chaque jet",
    };
}
