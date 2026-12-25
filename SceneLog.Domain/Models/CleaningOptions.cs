namespace SceneLog.Domain.Models;

/// <summary>Options de nettoyage d'une scène. Le brut n'est jamais modifié : ce sont des vues calculées.</summary>
public sealed class CleaningOptions
{
    /// <summary>Conserver les jets (STS et /random) dans le résultat nettoyé.</summary>
    public bool KeepRolls { get; set; } = true;

    /// <summary>
    /// Retire les groupes « ( … ) » fermés, sauf marqueurs de recollage et jets ; activé par défaut.
    /// Le nom de la propriété est conservé pour les scènes déjà enregistrées.
    /// </summary>
    public bool CleanSimpleParentheses { get; set; } = true;

    /// <summary>Retourne une copie indépendante de ces options.</summary>
    public CleaningOptions Copy() => new()
    {
        KeepRolls = KeepRolls,
        CleanSimpleParentheses = CleanSimpleParentheses,
    };
}
