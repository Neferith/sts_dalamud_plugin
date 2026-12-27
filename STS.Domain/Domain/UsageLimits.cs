using System;

namespace Sts.Domain;

/// <summary>Ce que veut dire une limite d'usage.</summary>
public static class UsageLimits
{
    /// <summary>Lit une limite des données.</summary>
    /// <param name="name">Nom de la limite, ou null.</param>
    /// <returns>La limite, ou None si elle est absente ou inconnue.</returns>
    public static UsageLimit Parse(string? name) => name switch
    {
        nameof(UsageLimit.OncePerCombat) => UsageLimit.OncePerCombat,
        nameof(UsageLimit.TwicePerCombat) => UsageLimit.TwicePerCombat,
        nameof(UsageLimit.OncePerEvent) => UsageLimit.OncePerEvent,
        nameof(UsageLimit.TwicePerEvent) => UsageLimit.TwicePerEvent,
        nameof(UsageLimit.ThreeTimesPerEvent) => UsageLimit.ThreeTimesPerEvent,
        _ => UsageLimit.None,
    };

    /// <summary>Donne le nombre d'utilisations permises.</summary>
    /// <param name="limit">Limite.</param>
    /// <returns>Le nombre, ou 0 si l'usage est libre.</returns>
    public static int MaxUses(this UsageLimit limit) => limit switch
    {
        UsageLimit.OncePerCombat or UsageLimit.OncePerEvent => 1,
        UsageLimit.TwicePerCombat or UsageLimit.TwicePerEvent => 2,
        UsageLimit.ThreeTimesPerEvent => 3,
        _ => 0,
    };

    /// <summary>Indique une limite que rend chaque nouveau combat.</summary>
    /// <param name="limit">Limite.</param>
    /// <returns>Faux pour une limite par event.</returns>
    public static bool IsPerCombat(this UsageLimit limit)
        => limit is UsageLimit.OncePerCombat or UsageLimit.TwicePerCombat;

    /// <summary>Écrit une limite.</summary>
    /// <param name="limit">Limite.</param>
    /// <returns>« 1 fois par combat », ou un texte vide si l'usage est libre.</returns>
    public static string Label(this UsageLimit limit)
        => limit == UsageLimit.None
            ? string.Empty
            : FormattableString.Invariant($"{limit.MaxUses()} fois par {(limit.IsPerCombat() ? "combat" : "event")}");
}
