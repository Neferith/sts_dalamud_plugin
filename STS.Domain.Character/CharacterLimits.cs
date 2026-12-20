using Sts.Domain.User;

namespace Sts.Domain.Character;

/// <summary>
/// Règles de limitation du nombre de fiches personnages par utilisateur.
/// Source unique des valeurs — utilisée par le use case, STS.Web et le plugin.
/// </summary>
public static class CharacterLimits
{
    /// <summary>Nombre maximum de fiches pour un rôle donné.</summary>
    /// <param name="role">Le rôle de l'utilisateur.</param>
    /// <returns>Le nombre maximum de fiches autorisées.</returns>
    public static int MaxFor(UserRole role) => role switch
    {
        UserRole.Admin  => 8,
        UserRole.Member => 1,
        _               => 1, // Par défaut, la limite la plus stricte
    };
}
