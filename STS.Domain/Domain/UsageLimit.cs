using System;
using Sts.Domain.DataSource;

namespace Sts.Domain;

/// <summary>Période après laquelle les utilisations sont rendues.</summary>
public enum UsagePeriod
{
    /// <summary>À chaque nouveau combat.</summary>
    Combat,
    /// <summary>À chaque nouvel event.</summary>
    Event,
}

/// <summary>Limite d'usage d'un trait ou d'une compétence.</summary>
/// <param name="Count">Nombre d'utilisations.</param>
/// <param name="Period">Période.</param>
public sealed record UsageLimit(int Count, UsagePeriod Period)
{
    /// <summary>Texte complet : « 1 fois par combat ».</summary>
    public string Label => FormattableString.Invariant($"{Count} fois {PeriodLabel}");

    /// <summary>Texte court, pour les fiches : « 1× par combat ».</summary>
    public string ShortLabel => FormattableString.Invariant($"{Count}× {PeriodLabel}");

    /// <summary>Période seule : « par combat ».</summary>
    public string PeriodLabel => Period == UsagePeriod.Combat ? "par combat" : "par event";

    /// <summary>Lit une limite des données.</summary>
    /// <param name="data">Limite, ou null.</param>
    /// <returns>La limite, ou null si elle est absente ou illisible.</returns>
    public static UsageLimit? Read(UsageLimitData? data)
        => data is { Count: > 0 } && EnumNames.TryRead<UsagePeriod>(data.Per, out var period)
            ? new UsageLimit(data.Count, period)
            : null;
}
