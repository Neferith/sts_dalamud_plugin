using Sts.Domain;

namespace Sts.Admin.Models;

// ─── Auth ─────────────────────────────────────────────────────────────────────

public class LoginResponse
{
    // L'API retourne "Token" (PascalCase) — PropertyNameCaseInsensitive gère ça
    public string Token { get; set; } = "";
}

// ─── Constantes métier ────────────────────────────────────────────────────────

/// <summary>
/// Choix proposés dans les listes. Tirés des énumérations du domaine, comme les contrôles de l'API.
/// Jobs, traits, compétences et actions n'ont pas de DTO ici : l'admin emploie les modèles de
/// <see cref="Sts.Domain.DataSource.DataModel"/>, pour ne perdre aucun champ à l'enregistrement.
/// </summary>
public static class StsConstants
{
    /// <summary>Catégories de trait.</summary>
    public static readonly string[] TraitCategories = Enum.GetNames<TraitCategory>();

    /// <summary>Catégories de compétence.</summary>
    public static readonly string[] AbilityCategories = Enum.GetNames<AbilityCategory>();

    /// <summary>Types d'effet de trait.</summary>
    public static readonly string[] TraitEffectTypes = Enum.GetNames<TraitEffectType>();

    /// <summary>Modes de jet qu'un trait peut imposer.</summary>
    public static readonly string[] RollModes = [nameof(RollMode.Avantage), nameof(RollMode.Desavantage)];

    /// <summary>Limites d'usage.</summary>
    public static readonly string[] UsageLimits = Enum.GetNames<UsageLimit>();
}
