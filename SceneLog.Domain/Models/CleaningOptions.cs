namespace SceneLog.Domain.Models;

/// <summary>Options de nettoyage d'une scène. Le brut n'est jamais modifié : ce sont des vues calculées.</summary>
public sealed class CleaningOptions
{
    /// <summary>Conserver les jets (STS et /random) dans le résultat nettoyé.</summary>
    public bool KeepRolls { get; set; } = true;

    /// <summary>
    /// Masquer les messages entièrement entourés d'un seul groupe « ( … ) » (la première
    /// parenthèse se ferme sur la dernière) comme hors personnage — typiquement de l'OOC.
    /// Une parenthèse dans une phrase reste intacte, ainsi que « (1/3) » et « (suite) » seuls.
    /// Activé par défaut.
    /// </summary>
    public bool CleanSimpleParentheses { get; set; } = true;

    /// <summary>Retourne une copie indépendante de ces options.</summary>
    public CleaningOptions Copy() => new()
    {
        KeepRolls = KeepRolls,
        CleanSimpleParentheses = CleanSimpleParentheses,
    };
}
