using System.Collections.Immutable;
using Sts.Domain;

namespace STS.Domain.Tests;

/// <summary>Raccourcis pour écrire des jets et des conditions dans les tests.</summary>
internal static class Rolls
{
    /// <summary>Jet d'un type d'action.</summary>
    internal static ActionDetails Roll(string typeId, params (string Characteristic, string Value)[] values)
        => new(typeId, Values(values));

    /// <summary>Condition d'effet. Un type nul accepte tous les types.</summary>
    internal static ActionCondition Condition(string? typeId, params (string Characteristic, string Value)[] values)
        => new(typeId, Values(values));

    /// <summary>Valeurs par caractéristique.</summary>
    internal static ImmutableDictionary<string, string> Values(params (string Characteristic, string Value)[] values)
        => values.ToImmutableDictionary(value => value.Characteristic, value => value.Value);
}
