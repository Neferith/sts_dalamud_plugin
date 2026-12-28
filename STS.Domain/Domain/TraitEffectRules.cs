using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Sts.Domain.DataSource;

namespace Sts.Domain;

/// <summary>
/// Contrôle les traits et leurs effets, tels qu'écrits dans les données. L'admin refuse ce qui est faux ;
/// le plugin coupe ce qu'il ne comprend pas, au lieu de l'appliquer à moitié.
/// </summary>
public static class TraitEffectRules
{
    /// <summary>Moments possibles pour ce que change un effet.</summary>
    /// <param name="type">Ce que change l'effet.</param>
    /// <returns>Les moments, en commençant par celui proposé d'office.</returns>
    public static IReadOnlyList<EffectTrigger> TriggersOf(TraitEffectType type) => type switch
    {
        TraitEffectType.Successes => [EffectTrigger.Always, EffectTrigger.OnReroll, EffectTrigger.OnZero],
        // Un 0 se voit une fois les dés lancés : trop tard pour changer le palier.
        TraitEffectType.Threshold => [EffectTrigger.Always, EffectTrigger.OnReroll],
        TraitEffectType.ReplacementDie => [EffectTrigger.OnFailure],
        _ => [EffectTrigger.Always],
    };

    /// <summary>Cherche ce qui empêche de comprendre un trait, effets mis à part.</summary>
    /// <param name="trait">Trait des données.</param>
    /// <returns>Le premier problème, ou null.</returns>
    public static string? FindProblem(TraitData trait)
    {
        if (Unknown(trait.UnknownFields) is { } field) return field;
        if (trait.Activation is not { } activation) return null;
        if (Unknown(activation.UnknownFields) is { } activationField) return activationField;
        return EnumNames.TryRead<ActivationMode>(activation.Mode, out _)
            ? null
            : $"déclaration inconnue « {activation.Mode} »";
    }

    /// <summary>Cherche ce qui empêche de comprendre un effet.</summary>
    /// <param name="effect">Effet des données.</param>
    /// <param name="catalog">Types d'action et caractéristiques déclarés.</param>
    /// <returns>Le premier problème, ou null.</returns>
    public static string? FindProblem(TraitEffectData effect, ActionCatalog catalog)
    {
        if (Unknown(effect.UnknownFields) is { } field) return field;
        if (!EnumNames.TryRead<TraitEffectType>(effect.Type, out var type)) return $"effet inconnu « {effect.Type} »";
        var trigger = EffectTrigger.Always;
        if (effect.Trigger is not null && !EnumNames.TryRead(effect.Trigger, out trigger))
            return $"moment inconnu « {effect.Trigger} »";
        if (!TriggersOf(type).Contains(trigger)) return $"moment « {trigger} » impossible pour « {effect.Type} »";

        if (type == TraitEffectType.RollMode && !EnumNames.TryRead<RollMode>(effect.ForcedMode, out _))
            return "mode de jet absent ou inconnu";
        if (type == TraitEffectType.Threshold && effect.Value >= 0)
            return "un effet de palier doit avoir une valeur négative";
        if (type == TraitEffectType.ReplacementDie && effect.Value < 2)
            return "un dé de remplacement doit avoir au moins 2 faces";
        if (type == TraitEffectType.BonusesOf && catalog.FindType(effect.From) is null)
            return "type d'action d'origine absent ou inconnu";

        return new[] { effect.When, effect.Unless }
            .OfType<ActionDetailsData>()
            .Select(catalog.FindProblem)
            .FirstOrDefault(problem => problem is not null);
    }

    private static string? Unknown(Dictionary<string, JsonElement>? fields)
        => fields is { Count: > 0 } ? $"champ inconnu « {fields.Keys.First()} »" : null;
}
