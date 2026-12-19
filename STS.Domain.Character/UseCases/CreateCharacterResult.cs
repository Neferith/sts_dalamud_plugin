namespace Sts.Domain.Character;

/// <summary>Erreurs possibles lors de la création d'un personnage.</summary>
public enum CreateCharacterError
{
    /// <summary>La limite de fiches autorisées pour ce rôle est atteinte.</summary>
    LimitReached,
}

/// <summary>Résultat de la création d'un personnage.</summary>
/// <param name="Character">Le personnage créé, ou null en cas d'erreur.</param>
/// <param name="Error">L'erreur survenue, ou null en cas de succès.</param>
public record CreateCharacterResult(Character? Character, CreateCharacterError? Error);
