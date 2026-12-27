using System;
using System.Linq;
using Sts.Domain.Repository;

namespace Sts.Domain.Character;

/// <summary>Résultat de la tentative d'équipement d'une compétence.</summary>
public enum EquipAbilityResult
{
    /// <summary>La compétence peut être apprise à ce niveau.</summary>
    Success,

    /// <summary>La compétence est absente des règles, ou réservée à un autre job.</summary>
    AbilityNotFound,

    /// <summary>Il manque des points.</summary>
    NotEnoughPoints,

    /// <summary>Le rang n'autorise pas ce niveau.</summary>
    RankTooLow,

    /// <summary>Le niveau maximal est déjà atteint.</summary>
    AlreadyMaxLevel,

    /// <summary>Le niveau précédent n'est pas appris.</summary>
    PreviousLevelRequired,

    /// <summary>Le rang n'autorise pas une compétence de plus à ce niveau.</summary>
    LevelCapReached,
}

/// <summary>Points, niveaux et maîtrise des armes d'un personnage. Plugin, site et exports donnent les mêmes nombres.</summary>
/// <param name="character">Fiche, jamais modifiée ici.</param>
/// <param name="jobWeaponId">Compétence de l'arme principale de son job, ou null.</param>
public sealed class CharacterSkills(Character character, string? jobWeaponId)
{
    /// <summary>Compétence d'arme de celui qui n'a rien en main.</summary>
    public const string BareHandsId = "mains_nues";

    /// <summary>Points dépensés, points offerts déduits.</summary>
    public int SpentPoints => character.EquippedAbilities.Sum(ability => PaidLevel(ability.AbilityId, ability.Level));

    /// <summary>Points restants, 0 au moins.</summary>
    public int RemainingPoints => Math.Max(0, character.SkillPoints - SpentPoints);

    /// <summary>Indique que le personnage se bat avec une arme qu'il maîtrise, ou à mains nues s'il sait le faire.</summary>
    public bool HasMasteredWeapon
        => character.EquippedWeapons.Any()
            ? character.EquippedWeapons.Any(weapon => !IsUnmastered(weapon))
            : IsMastered(BareHandsId);

    /// <summary>Lit les règles du job d'un personnage.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="jobs">Jobs des règles.</param>
    /// <returns>Ses points et ses armes.</returns>
    public static CharacterSkills For(Character character, JobRepository jobs)
        => new(character, character.JobId is null ? null : jobs.GetById(character.JobId)?.PrimaryWeaponId);

    /// <summary>Indique l'arme principale du job.</summary>
    /// <param name="abilityId">Identifiant de la compétence.</param>
    /// <returns>Vrai pour l'arme du job.</returns>
    public bool IsJobWeapon(string abilityId) => abilityId == jobWeaponId;

    /// <summary>
    /// Donne les points offerts sur une compétence : ceux des certifications, ou pour l'arme du job
    /// tous les niveaux que permet le rang. Les deux ne s'ajoutent pas.
    /// </summary>
    /// <param name="abilityId">Identifiant de la compétence.</param>
    /// <returns>Le nombre de points.</returns>
    public int FreePoints(string abilityId)
    {
        var certified = character.Certifications
            .Where(certification => certification.LinkedAbilityId == abilityId)
            .Sum(certification => certification.FreePoints);
        if (!IsJobWeapon(abilityId)) return certified;

        var rank = Rank.Get(character.RankKey);
        return Math.Max(certified, rank.AllowsAbilityLevel(3) ? 3 : rank.AllowsAbilityLevel(2) ? 2 : 1);
    }

    /// <summary>Calcule les points à dépenser pour atteindre un niveau, points offerts déduits.</summary>
    /// <param name="ability">Compétence.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>Le coût depuis le niveau actuel.</returns>
    public int Cost(Ability ability, int targetLevel)
        => PaidLevel(ability.Id, targetLevel) - PaidLevel(ability.Id, character.GetAbilityLevel(ability.Id));

    /// <summary>Contrôle l'apprentissage d'un niveau, sans modifier la fiche.</summary>
    /// <param name="ability">Compétence trouvée dans les règles, ou null si elle est absente.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>Le premier refus rencontré, ou Success.</returns>
    public EquipAbilityResult Check(Ability? ability, int targetLevel)
    {
        if (ability is null || ability.IsReservedToOthers(character.JobId))
            return EquipAbilityResult.AbilityNotFound;

        var currentLevel = character.GetAbilityLevel(ability.Id);
        if (currentLevel >= ability.MaxLevel)
            return EquipAbilityResult.AlreadyMaxLevel;

        if (targetLevel > ability.StartLevel && currentLevel < targetLevel - 1)
            return EquipAbilityResult.PreviousLevelRequired;

        var rank = Rank.Get(character.RankKey);
        var paidLevel = PaidLevel(ability.Id, targetLevel);
        if (paidLevel > 0 && !rank.AllowsAbilityLevel(targetLevel))
            return EquipAbilityResult.RankTooLow;

        // Un niveau offert ne prend pas de place.
        if (paidLevel >= targetLevel && IsLevelFull(rank, targetLevel))
            return EquipAbilityResult.LevelCapReached;

        return Cost(ability, targetLevel) > RemainingPoints
            ? EquipAbilityResult.NotEnoughPoints
            : EquipAbilityResult.Success;
    }

    /// <summary>Explique pourquoi un niveau ne peut pas être appris.</summary>
    /// <param name="ability">Compétence trouvée dans les règles, ou null si elle est absente.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>La raison, ou null si le niveau peut être appris.</returns>
    public string? FindProblem(Ability? ability, int targetLevel)
        => Describe(Check(ability, targetLevel), ability, targetLevel);

    /// <summary>Explique un refus.</summary>
    /// <param name="result">Résultat du contrôle.</param>
    /// <param name="ability">Compétence demandée, ou null si elle est inconnue.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>La raison, ou null si le niveau peut être appris.</returns>
    public string? Describe(EquipAbilityResult result, Ability? ability, int targetLevel) => result switch
    {
        EquipAbilityResult.Success => null,
        EquipAbilityResult.NotEnoughPoints => $"Il manque {MissingPoints(ability, targetLevel)}.",
        EquipAbilityResult.RankTooLow => "Rang insuffisant.",
        EquipAbilityResult.PreviousLevelRequired => $"Il faut d'abord le niveau {targetLevel - 1}.",
        EquipAbilityResult.LevelCapReached => "Limite de compétences de ce niveau atteinte pour votre rang.",
        EquipAbilityResult.AlreadyMaxLevel => "Niveau maximal atteint.",
        // Le contrôle répond « introuvable » aussi pour une compétence d'un autre job.
        _ when ability?.IsReservedToOthers(character.JobId) == true => "Réservé à un autre job.",
        _ => "Introuvable dans les règles chargées.",
    };

    /// <summary>Indique une arme que le personnage ne sait pas manier (palier 8).</summary>
    /// <param name="weapon">Objet de l'inventaire.</param>
    /// <returns>Faux aussi pour un objet, ou une arme sans compétence liée.</returns>
    public bool IsUnmastered(CharacterItem weapon)
        => weapon.Category == ItemCategory.Weapon
        && weapon.LinkedAbilityId is { } abilityId
        && !IsMastered(abilityId);

    // Le job offre son arme : son premier niveau n'a pas besoin d'être appris.
    private bool IsMastered(string abilityId) => IsJobWeapon(abilityId) || character.GetAbilityLevel(abilityId) > 0;

    private int PaidLevel(string abilityId, int level) => Math.Max(0, level - FreePoints(abilityId));

    private bool IsLevelFull(Rank rank, int level)
    {
        var limit = level switch
        {
            2 => rank.MaxAbilityLv2,
            3 => rank.MaxAbilityLv3,
            _ => -1,
        };
        return limit != -1
            && character.EquippedAbilities.Count(ability => PaidLevel(ability.AbilityId, ability.Level) >= level) >= limit;
    }

    private string MissingPoints(Ability? ability, int targetLevel)
    {
        if (ability is null) return "des points";

        // RemainingPoints s'arrête à 0 et cacherait un dépassement.
        var missing = Cost(ability, targetLevel) - (character.SkillPoints - SpentPoints);
        return missing > 1 ? $"{missing} points" : $"{missing} point";
    }
}
