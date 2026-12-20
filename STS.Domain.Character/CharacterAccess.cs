using Sts.Domain.User;

namespace Sts.Domain.Character;

/// <summary>
/// Règles d'accès aux fiches personnages.
/// Opérations réservées au propriétaire ou à un administrateur
/// (édition, suppression, upload d'image, export).
/// </summary>
public static class CharacterAccess
{
    /// <summary>
    /// Indique si l'utilisateur peut modifier la fiche.
    /// </summary>
    /// <param name="character">La fiche concernée.</param>
    /// <param name="userId">Identifiant de l'utilisateur demandeur (null si non authentifié).</param>
    /// <param name="role">Rôle de l'utilisateur demandeur.</param>
    /// <returns>True si l'utilisateur est admin ou est le propriétaire de la fiche.</returns>
    public static bool CanModify(Character character, Guid? userId, UserRole role)
        => role == UserRole.Admin || (userId is not null && character.UserId == userId);
}
