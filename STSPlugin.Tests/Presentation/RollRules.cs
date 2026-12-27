using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace STSPlugin.Tests.Presentation;

/// <summary>Types d'action et traits partagés par les tests du choix du jet.</summary>
internal static class RollRules
{
    internal static readonly ActionCatalog Catalog = new(
        [
            new("type_attaque", "Type d'attaque",
                [new("melee", "Mêlée"), new("a_distance", "À distance"), new("magique", "Magique")]),
            new("surprise", "Surprise", [new("non", "Normale"), new("oui", "Par surprise")]),
            new("creature", "Créature", [new("ordinaire", "Ordinaire"), new("aerienne", "Aérienne")]),
        ],
        [
            new("attaque", "Attaque", [new("type_attaque"), new("surprise", "non")], [ActionRequirementType.Weapon]),
            new("defense", "Défense", [new("type_attaque"), new("creature", "ordinaire")], []),
            new("discretion", "Discrétion", [], []),
        ]);

    internal static readonly Trait Specialist = new("specialiste", "Spécialiste à distance", "", TraitCategory.RoleDps, Effects:
    [
        new TraitEffect(TraitEffectType.BonusSuccess, 1, When: When("attaque", "a_distance")),
        new TraitEffect(TraitEffectType.MalusSuccess, 1, When: When("attaque"), Unless: When(null, "a_distance")),
        new TraitEffect(TraitEffectType.MalusSuccess, 1, When: When("defense"), Unless: When(null, "a_distance")),
    ]);

    internal static readonly Trait Gunner = new("pistolero", "Pistolero", "", TraitCategory.Job, Effects:
    [
        new TraitEffect(TraitEffectType.BonusSuccess, 1, When: When("attaque", "a_distance")),
        new TraitEffect(TraitEffectType.ForceRollMode, ForcedMode: RollMode.Desavantage, When: When("defense")),
    ]);

    internal static readonly Trait Versatile = new("polyvalence", "Polyvalence", "", TraitCategory.RoleDps, Effects:
        [new TraitEffect(TraitEffectType.BonusRerolls, 1)]);

    internal static readonly Trait Feathers = new("plumes", "Talisman des Plumes", "", TraitCategory.Job, Effects:
    [
        new TraitEffect(TraitEffectType.BonusSuccess, 1, When: new ActionCondition(
            "defense", new Dictionary<string, string> { ["creature"] = "aerienne" })),
    ]);

    internal static readonly RollAction Attack = Predefined("attaque", "Attaque", "attaque");
    internal static readonly RollAction Defense = Predefined("defense", "Défense", "defense");
    internal static readonly RollAction Stealth = Predefined("discretion", "Discrétion", "discretion");

    internal static readonly RollAction Knowledge = Predefined("connaissance", "Connaissance", "connaissance");

    internal static ActionCatalog TopicCatalog(int count) => new(
        [new("sujet", "Sujet", Enumerable.Range(1, count).Select(i => new CharacteristicValue($"sujet_{i}", $"Sujet {i}")).ToList())],
        [new("connaissance", "Connaissance", [new("sujet")], [])]);

    internal static Trait Scholar(string topicId) => new("savoir_" + topicId, topicId, "", TraitCategory.Connaissance, Effects:
    [
        new TraitEffect(TraitEffectType.ForceRollMode, ForcedMode: RollMode.Avantage, When: new ActionCondition(
            "connaissance", new Dictionary<string, string> { ["sujet"] = topicId })),
    ]);

    internal static ActionDetails Roll(string typeId, params (string Characteristic, string Value)[] values)
        => new(typeId, values.ToDictionary(value => value.Characteristic, value => value.Value));

    private static RollAction Predefined(string id, string name, string typeId)
        => new() { Id = id, Name = name, Details = Roll(typeId), IsPredefined = true };

    private static ActionCondition When(string? typeId, string? attackType = null)
        => new(typeId, attackType is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["type_attaque"] = attackType });
}
