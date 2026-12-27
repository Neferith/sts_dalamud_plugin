using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace Sts.Domain.Dice;

/// <summary>État de l'engine vis-à-vis du mode GameRandom.</summary>
public enum EngineState
{
    /// <summary>Prêt, aucun jet en attente.</summary>
    Idle,
    /// <summary>En attente d'un résultat /random depuis le chat.</summary>
    WaitingDice
}

/// <summary>Un set de 3 dés STS. Valeur immuable.</summary>
public record DiceSet
{
    public int[] Values { get; }

    public DiceSet(int[] values)
    {
        if (values.Length != 3)
            throw new ArgumentException("Un DiceSet doit contenir exactement 3 dés.", nameof(values));
        if (values.Any(v => v < 1 || v > 10))
            throw new ArgumentOutOfRangeException(nameof(values), "Chaque dé doit être entre 1 et 10.");
        Values = (int[])values.Clone();
    }

    public int Max() => Values.Max();
    public static string Display(int value) => value == 10 ? "0" : value.ToString();
    public string ToDisplayString() => string.Join(" · ", Values.Select(Display));
}

/// <summary>
/// Effets de traits appliqués lors d'un jet.
/// Portés par RollResult pour l'affichage.
/// </summary>
public record AppliedTraitEffects(
    /// <summary>Succès ajoutés par les traits (BonusSuccess + BonusSuccessOnZero).</summary>
    int BonusSuccesses,
    /// <summary>Succès requis en plus par les traits (MalusSuccess).</summary>
    int MalusSuccesses,
    /// <summary>Rerolls supplémentaires accordés par les traits pour ce jet.</summary>
    int BonusRerolls,
    /// <summary>Mode forcé par un trait, null si aucun.</summary>
    RollMode? ForcedMode,
     /// <summary>Noms des traits ayant apporté un bonus de succès.</summary>
    IReadOnlyList<string> BonusTraitNames,
    /// <summary>Noms des traits ayant apporté un malus de succès.</summary>
    IReadOnlyList<string> MalusTraitNames
)
{
    /// <summary>Succès nets après application des bonus et malus.</summary>
    public int NetSuccesses => BonusSuccesses - MalusSuccesses;

    /// <summary>Baisse du palier apportée par un trait à ce reroll. 0 pour un jet.</summary>
    public int PalierReduction { get; init; }

    /// <summary>Noms des traits qui ont baissé le palier.</summary>
    public IReadOnlyList<string> PalierTraitNames { get; init; } = Array.Empty<string>();

    public static AppliedTraitEffects None => new(0, 0, 0, null, Array.Empty<string>(), Array.Empty<string>());
}

/// <summary>Résultat d'un jet résolu.</summary>
public record RollResult(
    DiceSet Chosen,
    DiceSet? Rejected,
    /// <summary>Succès bruts des dés (avant traits).</summary>
    int RawSuccesses,
    int Palier,
    /// <summary>Effets de traits appliqués. None si jet sans action.</summary>
    AppliedTraitEffects TraitEffects,
    /// <summary>Action ayant déclenché ce jet. Null si jet manuel.</summary>
    RollAction? Action = null,
    /// <summary>Mode réellement appliqué au jet.</summary>
    RollMode Mode = RollMode.Normal
)
{
    /// <summary>Succès totaux = dés + bonus traits - malus traits.</summary>
    public int Successes => Math.Max(0, RawSuccesses + TraitEffects.NetSuccesses);

    /// <summary>Indique qu'un avantage et un désavantage se sont annulés sur ce jet.</summary>
    public bool ModesCancelled { get; init; }
}

/// <summary>Entrée d'historique.</summary>
public record RollEntry(string RankLabel, DiceSet Dice, int Palier, int RawSuccesses, int TotalSuccesses, string? ActionName = null);

/// <summary>État mutable de la session de jet en cours.</summary>
public class RollSession
{
    public Rank Rank { get; set; } = Rank.Get(RankKey.Aventurier);
    public RollMode Mode { get; set; } = RollMode.Normal;
    public int Modifier { get; set; } = 0;
    public int RerollsUsed { get; set; } = 0;

    /// <summary>Rerolls liés à une action déjà dépensés, par clé de <see cref="RerollRules.ForAction"/>.</summary>
    public Dictionary<string, int> ActionRerollsUsed { get; } = [];

    public RollResult? LastResult { get; set; } = null;
    public bool HasRolled => LastResult != null;

    public void Reset()
    {
        RerollsUsed = 0;
        ActionRerollsUsed.Clear();
        LastResult = null;
    }
}
