namespace SceneLog.Domain.Models;

/// <summary>Options de nettoyage d'une scène. Le brut n'est jamais modifié : ce sont des vues calculées.</summary>
public sealed class CleaningOptions
{
    /// <summary>Conserver les jets (STS et /random) dans le résultat nettoyé.</summary>
    public bool KeepRolls { get; set; } = true;

    /// <summary>Traiter aussi les parenthèses simples « (… ) » comme du HRP. Désactivé par défaut.</summary>
    public bool CleanSimpleParentheses { get; set; } = false;

    /// <summary>Retourne une copie indépendante de ces options.</summary>
    public CleaningOptions Copy() => new()
    {
        KeepRolls = KeepRolls,
        CleanSimpleParentheses = CleanSimpleParentheses,
    };
}
