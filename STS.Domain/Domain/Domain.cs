using System;
using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>Identifiant typé d'un rang STS.</summary>
public enum RankKey { Novice, Aventurier, Veteran, Mentor }

/// <summary>Mode de jet déterminant combien de sets sont lancés et lequel est retenu.</summary>
public enum RollMode
{
    /// <summary>Un seul set de 3 dés, évalué directement.</summary>
    Normal,
    /// <summary>Deux sets lancés, on retient celui avec le plus de succès.</summary>
    Avantage,
    /// <summary>Deux sets lancés, on retient celui avec le moins de succès.</summary>
    Desavantage
}

/// <summary>Données immuables associées à un rang.</summary>
public record Rank(string Label, int Palier, int Rerolls, int Traits, int MaxAbilityLv2, int MaxAbilityLv3)
{
    /// <summary>
    /// Catalogue des rangs.
    /// MaxAbilityLv2/Lv3 : -1 = pas de limite, 0 = interdit.
    /// </summary>
    public static readonly IReadOnlyDictionary<RankKey, Rank> All = new Dictionary<RankKey, Rank>
    {
        [RankKey.Novice]     = new("Novice",     7, 1, 2, 1,  0),
        [RankKey.Aventurier] = new("Aventurier", 6, 1, 3, 3,  0),
        [RankKey.Veteran]    = new("Vétéran",    5, 2, 4, 10, 1),
        [RankKey.Mentor]     = new("Mentor",     4, 2, 5, -1, 3),
    };

    public static Rank Get(RankKey key) => All[key];

    /// <summary>Vérifie si le rang autorise l'équipement d'une compétence au niveau donné.</summary>
    public bool AllowsAbilityLevel(int level) => level switch
    {
        1 => true,
        2 => MaxAbilityLv2 == -1 || MaxAbilityLv2 > 0,
        3 => MaxAbilityLv3 == -1 || MaxAbilityLv3 > 0,
        _ => false,
    };
}
