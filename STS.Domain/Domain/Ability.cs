namespace Sts.Domain;

/// <summary>Catégorie d'une compétence.</summary>
public enum AbilityCategory
{
    Weapon,
    RoleDps,
    RoleSoigneur,
    RoleTank,
    Job,
}

/// <summary>Description d'un niveau de compétence.</summary>
/// <param name="Level">Niveau.</param>
/// <param name="Description">Ce qu'il apporte.</param>
/// <param name="UsageLimit">Nouvelle limite à partir de ce niveau, ou null si elle ne change pas.</param>
public record AbilityLevel(int Level, string Description, UsageLimit? UsageLimit = null);

/// <summary>
/// Représente une compétence du système STS.
/// Entité immuable chargée depuis la source de données.
/// </summary>
public record Ability(
    string Id,
    string Name,
    /// <summary>Catégorie, ou null si cette version du plugin ne la connaît pas : la compétence n'est alors proposée nulle part.</summary>
    AbilityCategory? Category,
    IReadOnlyList<AbilityLevel> Levels,

    /// <summary>
    /// Identifiants des jobs requis pour cette compétence.
    /// Null ou vide = accessible sans job.
    /// </summary>
    IReadOnlyList<string>? RequiredJobIds = null,

    /// <summary>Description et spécificités particulière de la compétence.</summary>
    string? Description = null,

    /// <summary>Limite d'usage, ou null si l'usage est libre.</summary>
    UsageLimit? UsageLimit = null,
    int StartLevel = 1
)
{
    /// <summary>Niveau maximum de cette compétence.</summary>
    public int MaxLevel => Levels.Count > 0 ? Levels[^1].Level : 1;

    /// <summary>Donne la limite d'usage à un niveau.</summary>
    /// <param name="level">Niveau atteint.</param>
    /// <returns>Celle du dernier niveau qui la change, sinon celle de la compétence. Null si l'usage est libre.</returns>
    public UsageLimit? LimitAt(int level)
        => Levels.LastOrDefault(item => item.Level <= level && item.UsageLimit is not null)?.UsageLimit ?? UsageLimit;

    /// <summary>Indique une compétence réservée à d'autres jobs. Une arme ne l'est jamais.</summary>
    /// <param name="jobId">Job du personnage, ou null.</param>
    /// <returns>Vrai si le job n'est pas autorisé.</returns>
    public bool IsReservedToOthers(string? jobId)
        => Category != AbilityCategory.Weapon
        && RequiredJobIds is { Count: > 0 }
        && (jobId is null || !RequiredJobIds.Contains(jobId));
}
