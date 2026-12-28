using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Repository;

namespace STSPlugin.Tests.Presentation;

/// <summary>Règles réduites pour les tests de la fiche.</summary>
internal static class SheetFakes
{
    public static JobRepository Jobs { get; } = new FakeJobs(new Job("machiniste", "Machiniste"), new Job("tank", "Paladin"));

    public static TraitRepository Traits { get; } = new FakeTraits(
        new Trait("garlemaldais", "Garlemaldais", "Reroll sur le magitek.", TraitCategory.Origine),
        new Trait("polyvalence", "Polyvalence", "Reroll supplémentaire.", TraitCategory.RoleDps)
        {
            Effects = [new TraitEffect(TraitEffectType.Rerolls, 1)],
        },
        new Trait("pistolero", "Pistolero", " +1 réussite. ", TraitCategory.Job) { RequiredJobIds = ["machiniste"] },
        new Trait("rempart", "Rempart", "", TraitCategory.Job) { RequiredJobIds = ["tank", "guerrier"] },
        new Trait("savoir_histoire", "Histoire", "Avantage.", TraitCategory.Connaissance));

    public static TraitRepository TraitsWith(params Trait[] traits) => new FakeTraits(traits);

    public static AbilityRepository AbilitiesWith(params Ability[] abilities) => new FakeAbilities(abilities);

    public static AbilityRepository Abilities { get; } = new FakeAbilities(
        new Ability("arme_a_feu", "Arme à feu", AbilityCategory.Weapon,
            [new AbilityLevel(1, "Tire."), new AbilityLevel(2, "Tire bien."), new AbilityLevel(3, "Tire très bien.")]),
        new Ability("souffle", "Second Souffle", AbilityCategory.RoleDps, [new AbilityLevel(1, "Dissipe une blessure.")])
        {
            UsageLimit = new(1, UsagePeriod.Combat),
        },
        new Ability("bouclier", "Coup de bouclier", AbilityCategory.Job, [new AbilityLevel(1, "Frappe.")])
        {
            RequiredJobIds = ["tank"],
        });

    public static ActionRepository Actions { get; } = new FakeActions();

    private sealed class FakeActions : ActionRepository
    {
        public ActionCatalog Catalog => RollRules.Catalog;

        public IReadOnlyList<RollAction> GetAll() => [];

        public RollAction? GetById(string id) => null;
    }

    private sealed class FakeJobs(params Job[] jobs) : JobRepository
    {
        public IReadOnlyList<Job> GetAll() => jobs;

        public Job? GetById(string id) => jobs.FirstOrDefault(job => job.Id == id);
    }

    private sealed class FakeTraits(params Trait[] traits) : TraitRepository
    {
        public IReadOnlyList<Trait> GetAll() => traits;

        public Trait? GetById(string id) => traits.FirstOrDefault(trait => trait.Id == id);

        public IReadOnlyList<Trait> GetByCategory(TraitCategory category)
            => traits.Where(trait => trait.Category == category).ToList();

        public IReadOnlyList<Trait> GetByJobId(string? jobId) => [];
    }

    private sealed class FakeAbilities(params Ability[] abilities) : AbilityRepository
    {
        public IReadOnlyList<Ability> GetAll() => abilities;

        public Ability? GetById(string id) => abilities.FirstOrDefault(ability => ability.Id == id);

        public IReadOnlyList<Ability> GetByCategory(AbilityCategory category)
            => abilities.Where(ability => ability.Category == category).ToList();

        public IReadOnlyList<Ability> GetByJobId(string? jobId) => [];

        public IReadOnlyList<Ability> GetWeapons() => GetByCategory(AbilityCategory.Weapon);
    }
}
