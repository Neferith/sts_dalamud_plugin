using Sts.Domain.DataSource;

namespace Sts.Domain.Content.UseCases;

/// <summary>Contrôles sur les données de référence. L'import et l'admin passent par les mêmes.</summary>
public static class ReferenceDataRules
{
    /// <summary>Contrôle chaque élément et les liens entre eux.</summary>
    /// <param name="data">Données complètes.</param>
    /// <returns>Un texte par problème, avec l'élément et le motif. Vide si tout est cohérent.</returns>
    public static IReadOnlyList<string> FindProblems(DataModel data)
    {
        var catalog = ActionCatalog.From(data);
        var jobIds = data.Jobs.Select(job => job.Id).ToHashSet();
        var weaponIds = data.Abilities
            .Where(ability => ability.Category == nameof(AbilityCategory.Weapon))
            .Select(ability => ability.Id)
            .ToHashSet();

        return
        [
            .. Check("caractéristique", data.Characteristics, item => item.Name, CheckCharacteristic),
            .. Check("type d'action", data.ActionTypes, item => item.Name, item => CheckActionType(item, catalog)),
            .. Check("action", data.Actions, item => item.Name, item => CheckAction(item, catalog)),
            .. Check("trait", data.Traits, item => item.Name, item => CheckTrait(item, catalog, jobIds)),
            .. Check("job", data.Jobs, item => item.Name, item => CheckJob(item, weaponIds)),
            .. Check("compétence", data.Abilities, item => item.Name, item => CheckAbility(item, jobIds)),
        ];
    }

    private static IEnumerable<string> Check<T>(
        string kind, List<T> items, Func<T, string> nameOf, Func<T, IEnumerable<string>> check) where T : IHasId
    {
        var seen = new HashSet<string>();
        foreach (var item in items)
        {
            var name = nameOf(item);
            var label = $"{kind} « {(string.IsNullOrWhiteSpace(name) ? item.Id : name)} »";

            if (string.IsNullOrWhiteSpace(item.Id)) yield return $"{label} : identifiant absent";
            else if (!seen.Add(item.Id)) yield return $"{label} : identifiant « {item.Id} » en double";
            if (string.IsNullOrWhiteSpace(name)) yield return $"{label} : nom absent";
            foreach (var problem in check(item)) yield return $"{label} : {problem}";
        }
    }

    private static IEnumerable<string> CheckCharacteristic(CharacteristicData item)
    {
        if (item.Values.Count == 0)
        {
            yield return "aucune valeur";
            yield break;
        }

        if (item.Values.Any(value => string.IsNullOrWhiteSpace(value.Id) || string.IsNullOrWhiteSpace(value.Name)))
            yield return "valeur sans identifiant ou sans nom";
        foreach (var id in Duplicates(item.Values.Select(value => value.Id)))
            yield return $"valeur « {id} » en double";
    }

    private static IEnumerable<string> CheckActionType(ActionTypeData item, ActionCatalog catalog)
    {
        foreach (var id in Duplicates(item.Characteristics.Select(used => used.Id)))
            yield return $"caractéristique « {id} » en double";
        foreach (var used in item.Characteristics)
        {
            var characteristic = catalog.Characteristics.FirstOrDefault(known => known.Id == used.Id);
            if (characteristic is null)
                yield return $"caractéristique inconnue « {used.Id} »";
            else if (characteristic.PerEvent)
                yield return ChosenPerEvent(characteristic);
            else if (used.DefaultValue is not null && characteristic.Values.All(value => value.Id != used.DefaultValue))
                yield return $"« {characteristic.Name} » n'a pas de valeur « {used.DefaultValue} »";
        }

        foreach (var problem in CheckRequirements(item.Requirements)) yield return problem;
    }

    private static IEnumerable<string> CheckAction(ActionData item, ActionCatalog catalog)
    {
        if (item.Details is not null)
        {
            if (item.Details.Type is null) yield return "type d'action absent";
            else if (catalog.FindProblem(item.Details) is { } problem) yield return problem;
            else if (catalog.EventCharacteristics.FirstOrDefault(
                known => item.Details.Values?.ContainsKey(known.Id) == true) is { } misplaced)
                yield return ChosenPerEvent(misplaced);
        }

        foreach (var problem in CheckRequirements(item.Requirements)) yield return problem;
    }

    private static string ChosenPerEvent(ActionCharacteristic characteristic)
        => $"« {characteristic.Name} » se choisit au début de l'event";

    private static IEnumerable<string> CheckTrait(TraitData item, ActionCatalog catalog, HashSet<string> jobIds)
    {
        if (!IsName<TraitCategory>(item.Category)) yield return $"catégorie inconnue « {item.Category} »";
        foreach (var problem in CheckJobsAndLimit(item.RequiredJobId, item.RequiredJobIds, item.UsageLimit, jobIds))
            yield return problem;

        if (item.Stance is not null && string.IsNullOrWhiteSpace(item.Stance)) yield return "posture sans libellé";

        foreach (var effect in item.Effects)
        {
            if (effect.WhenInactive && item.Stance is null) yield return "effet au repos sur un trait sans posture";
            if (!IsName<TraitEffectType>(effect.Type)) yield return $"effet inconnu « {effect.Type} »";
            if (effect.Type == nameof(TraitEffectType.ForceRollMode) && !IsName<RollMode>(effect.ForcedMode))
                yield return "mode de jet absent ou inconnu";
            foreach (var condition in new[] { effect.When, effect.Unless })
                if (condition is not null && catalog.FindProblem(condition) is { } problem)
                    yield return problem;
            if (effect.Unless is not null && ExcludesEverything(effect.When, effect.Unless))
                yield return "l'exception « sauf » écarte tous les jets visés";
        }
    }

    /// <summary>Vrai si tout ce que demande l'exception est déjà demandé par la condition : l'effet ne servirait jamais.</summary>
    private static bool ExcludesEverything(ActionDetailsData? when, ActionDetailsData unless)
        => (unless.Type is null || unless.Type == when?.Type)
        && (unless.Values ?? []).All(value => when?.Values?.GetValueOrDefault(value.Key) == value.Value);

    private static IEnumerable<string> CheckJob(JobData item, HashSet<string> weaponIds)
    {
        if (item.PrimaryWeaponId is not null && !weaponIds.Contains(item.PrimaryWeaponId))
            yield return $"arme inconnue « {item.PrimaryWeaponId} »";
    }

    private static IEnumerable<string> CheckAbility(AbilityData item, HashSet<string> jobIds)
    {
        if (!IsName<AbilityCategory>(item.Category)) yield return $"catégorie inconnue « {item.Category} »";
        foreach (var problem in CheckJobsAndLimit(item.RequiredJobId, item.RequiredJobIds, item.UsageLimit, jobIds))
            yield return problem;
        if (item.Levels.Count == 0) yield return "aucun niveau";
        foreach (var level in item.Levels)
            foreach (var problem in CheckLimit(level.UsageLimit)) yield return problem;
    }

    private static IEnumerable<string> CheckJobsAndLimit(
        string? formerJobId, List<string>? jobs, string? usageLimit, HashSet<string> jobIds)
    {
        if (formerJobId is not null) yield return "« requiredJobId » est remplacé par « requiredJobIds »";
        foreach (var jobId in (jobs ?? []).Where(id => !jobIds.Contains(id)))
            yield return $"job inconnu « {jobId} »";
        foreach (var problem in CheckLimit(usageLimit)) yield return problem;
    }

    private static IEnumerable<string> CheckLimit(string? usageLimit)
    {
        if (usageLimit is not null && !IsName<UsageLimit>(usageLimit))
            yield return $"limite d'usage inconnue « {usageLimit} »";
    }

    private static IEnumerable<string> CheckRequirements(List<string> requirements)
        => requirements
            .Where(requirement => !IsName<ActionRequirementType>(requirement))
            .Select(requirement => $"prérequis inconnu « {requirement} »");

    private static IEnumerable<string> Duplicates(IEnumerable<string> ids)
        => ids.GroupBy(id => id).Where(group => group.Count() > 1).Select(group => group.Key);

    /// <summary>Compare aux noms exacts : Enum.TryParse accepterait aussi les nombres.</summary>
    private static bool IsName<T>(string? name) where T : struct, Enum => Enum.GetNames<T>().Contains(name);
}
