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
    /// <summary>Succès ajoutés par les traits.</summary>
    int BonusSuccesses,
    /// <summary>Succès retirés par les traits.</summary>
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

    /// <summary>Baisse du palier apportée par un trait à ce jet, ou 0.</summary>
    public int PalierReduction { get; init; }

    /// <summary>Noms des traits qui ont baissé le palier.</summary>
    public IReadOnlyList<string> PalierTraitNames { get; init; } = Array.Empty<string>();

    public static AppliedTraitEffects None => new(0, 0, 0, null, Array.Empty<string>(), Array.Empty<string>());
}

/// <summary>Dé lancé après un jet raté : son résultat devient le nombre de réussites.</summary>
/// <param name="TraitName">Trait qui le permet.</param>
/// <param name="Faces">Nombre de faces.</param>
/// <param name="Value">Résultat.</param>
public sealed record ReplacementRoll(string TraitName, int Faces, int Value);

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
    /// <summary>Succès totaux : dés, traits et bonus saisi, ou le dé qui les remplace.</summary>
    public int Successes => Replacement?.Value ?? Math.Max(0, RawSuccesses + TraitEffects.NetSuccesses + SuccessBonus);

    /// <summary>Réussites ajoutées par le joueur pour ce jet (aide d'un allié, effet compté à la main).</summary>
    public int SuccessBonus { get; init; }

    /// <summary>Dé qui remplace le nombre de réussites, ou null.</summary>
    public ReplacementRoll? Replacement { get; init; }

    /// <summary>Indique que ce résultat vient d'un reroll.</summary>
    public bool IsReroll { get; init; }

    /// <summary>Indique qu'un avantage et un désavantage se sont annulés sur ce jet.</summary>
    public bool ModesCancelled { get; init; }
}

/// <summary>Entrée d'historique.</summary>
/// <param name="RankLabel">Rang du personnage.</param>
/// <param name="Dice">Dés retenus.</param>
/// <param name="Palier">Palier du jet.</param>
/// <param name="RawSuccesses">Réussites aux dés.</param>
/// <param name="TotalSuccesses">Réussites, tout compris.</param>
/// <param name="ActionName">Action lancée, ou null pour un jet libre.</param>
/// <param name="ReplacedBy">Trait dont le dé a remplacé le résultat, ou null.</param>
public record RollEntry(
    string RankLabel, DiceSet Dice, int Palier, int RawSuccesses, int TotalSuccesses,
    string? ActionName = null, string? ReplacedBy = null);

/// <summary>État mutable de la session de jet en cours.</summary>
public class RollSession
{
    public Rank Rank { get; set; } = Rank.Get(RankKey.Aventurier);
    public RollMode Mode { get; set; } = RollMode.Normal;
    public int Modifier { get; set; } = 0;
    public int RerollsUsed { get; set; } = 0;

    /// <summary>Rerolls liés à une action déjà dépensés, par clé de <see cref="RerollRules.ForAction"/>.</summary>
    public Dictionary<string, int> ActionRerollsUsed { get; } = [];

    /// <summary>Rerolls offerts à des alliés, compris dans <see cref="RerollsUsed"/>.</summary>
    public int RerollsGiven { get; set; } = 0;

    /// <summary>Rerolls reçus d'un allié pour le jet affiché.</summary>
    public int RerollsReceived { get; set; } = 0;

    public RollResult? LastResult { get; set; } = null;
    public bool HasRolled => LastResult != null;

    public void Reset()
    {
        RerollsUsed = 0;
        RerollsGiven = 0;
        RerollsReceived = 0;
        ActionRerollsUsed.Clear();
        LastResult = null;
    }
}
