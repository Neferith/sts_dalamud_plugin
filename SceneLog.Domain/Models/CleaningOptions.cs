namespace SceneLog.Domain.Models;

/// <summary>Options de nettoyage d'une scène. Le brut n'est jamais modifié : ce sont des vues calculées.</summary>
public sealed class CleaningOptions
{
    /// <summary>Conserver les jets (STS et /random) dans le résultat nettoyé.</summary>
    public bool KeepRolls { get; set; } = true;

    /// <summary>
    /// Masque comme hors personnage un message entièrement entouré d'un seul groupe
    /// « ( … ) », activé par défaut. Préserve les parenthèses dans une phrase et les
    /// marqueurs « (1/3) » ou « (suite) ».
    /// </summary>
    public bool CleanSimpleParentheses { get; set; } = true;

    /// <summary>Retourne une copie indépendante de ces options.</summary>
    public CleaningOptions Copy() => new()
    {
        KeepRolls = KeepRolls,
        CleanSimpleParentheses = CleanSimpleParentheses,
    };
}
