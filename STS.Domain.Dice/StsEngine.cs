using Sts.Domain;
using STS.Domain;

namespace Sts.Domain.Dice;

/// <summary>
/// Moteur principal du STS. Orchestre les use cases et maintient l'état de la session.
/// Supporte deux modes de jet : interne (Roll) et GameRandom (BeginRoll/ReceiveRandom).
/// Calcule les effets des traits équipés selon les contextes de l'action en cours.
/// </summary>
public class StsEngine
{
    private readonly IComputePalierUseCase _computePalier;
    private readonly IResolveDiceSetUseCase _resolveDiceSet;
    private readonly IPickDiceSetUseCase _pickDiceSet;
    private readonly ICheckRerollUseCase _checkReroll;
    private readonly IDiceRoller _diceRoller;

    private readonly RollSession _session = new();
    private IReadOnlyList<Trait> _equippedTraits = [];

    private DiceSet? _pendingRejected;
    private RollAction? _pendingAction;
    private bool _isPendingReroll;

    /// <summary>Palier imposé au dernier jet : il vaut aussi pour ses rerolls.</summary>
    private int? _lastRollOverride;

    // --- propriétés publiques ---

    public Rank CurrentRank => _session.Rank;

    public RollMode Mode
    {
        get => _session.Mode;
        set => _session.Mode = value;
    }

    public int Modifier
    {
        get => _session.Modifier;
        set => _session.Modifier = value;
    }

    /// <summary>
    /// Palier forcé par une règle externe (ex : arme non maîtrisée → 8).
    /// Null = palier normal calculé depuis le rang et le modificateur MJ.
    /// Remis à null après un jet interne et par ResetEvent(). Les rerolls gardent celui de leur jet.
    /// </summary>
    public int? PalierOverride { get; set; } = null;

    /// <summary>Palier calculé depuis le rang et le modificateur, sans palier forcé.</summary>
    public int BasePalier => _computePalier.Execute(_session.Rank, _session.Modifier);

    /// <summary>Palier du jet à venir, ou du reroll en attente du /random.</summary>
    public int EffectivePalier => _isPendingReroll
        ? RerollPalier(_pendingAction).Palier
        : PalierOverride ?? BasePalier;

    /// <summary>Nombre total de rerolls du rang et des traits permanents.</summary>
    public int RerollsTotal => RerollRules.Total(_session.Rank, _equippedTraits);

    public bool HasRolled => _session.HasRolled;
    public RollResult? LastResult => _session.LastResult;

    public int RerollsLeft
    {
        get
        {
            return RerollRules.Remaining(
                _session.Rank, _equippedTraits, _session.RerollsUsed, _checkReroll).Remaining;
        }
    }

    public EngineState State { get; private set; } = EngineState.Idle;

    public List<RollEntry> History { get; } = [];

    private readonly IStsLogger _logger;

    public StsEngine(
        IComputePalierUseCase computePalier,
        IResolveDiceSetUseCase resolveDiceSet,
        IPickDiceSetUseCase pickDiceSet,
        ICheckRerollUseCase checkReroll,
        IStsLogger? logger = null,
        IDiceRoller? diceRoller = null)
    {
        _computePalier = computePalier;
        _resolveDiceSet = resolveDiceSet;
        _pickDiceSet = pickDiceSet;
        _checkReroll = checkReroll;
        _logger = logger ?? NullStsLogger.Instance;
        _diceRoller = diceRoller ?? new RandomDiceRoller();
    }

    /// <summary>Factory method pratique avec les implémentations par défaut.</summary>
    public static StsEngine CreateDefault(IStsLogger? logger = null, IDiceRoller? diceRoller = null) => new(
    new DefaultComputePalierUseCase(),
    new DefaultResolveDiceSetUseCase(),
    new DefaultPickDiceSetUseCase(),
    new DefaultCheckRerollUseCase(),
    logger,
    diceRoller);

    // --- configuration ---

    public void SetEquippedTraits(IReadOnlyList<Trait> traits)
        => _equippedTraits = traits;

    public void ChangeRank(RankKey rankKey)
    {
        _session.Rank = Rank.Get(rankKey);
        _session.Reset();
        State = EngineState.Idle;
    }

    // --- mode Internal ---

    /// <summary>[Mode Internal] Jet manuel sans action.</summary>
    public void Roll() => RollWithAction(null);

    /// <summary>[Mode Internal] Jet avec une action — effets de traits calculés.</summary>
    public void Roll(RollAction action) => RollWithAction(action);

    /// <summary>[Mode Internal] Relance les 3 dés si un reroll est disponible.</summary>
    public bool Reroll()
    {
        var check = RerollRules.Remaining(
            _session.Rank, _equippedTraits, _session.RerollsUsed, _checkReroll);
        if (!HasRolled || !check.Allowed) return false;

        _session.RerollsUsed++;
        var action = _session.LastResult?.Action;
        var result = ResolveWithSet(
            _diceRoller.Roll(), _session.LastResult?.Rejected, action, isReroll: true);

        _session.LastResult = result;
        PushHistory(_session.LastResult);
        return true;
    }

    // --- mode GameRandom ---

    /// <summary>[Mode GameRandom] Prépare l'engine pour un jet manuel.</summary>
    public void BeginRoll() => BeginRollWithAction(null);

    /// <summary>[Mode GameRandom] Prépare l'engine pour un jet avec action.</summary>
    public void BeginRoll(RollAction action) => BeginRollWithAction(action);

    /// <summary>[Mode GameRandom] Prépare l'engine pour un reroll.</summary>
    public bool BeginReroll()
    {
        var check = RerollRules.Remaining(
            _session.Rank, _equippedTraits, _session.RerollsUsed, _checkReroll);
        if (!HasRolled || !check.Allowed) return false;

        _session.RerollsUsed++;
        _pendingRejected = _session.LastResult?.Rejected;
        _pendingAction = _session.LastResult?.Action;
        _isPendingReroll = true;
        State = EngineState.WaitingDice;
        return true;
    }

    /// <summary>
    /// [Mode GameRandom] Reçoit la valeur brute du /random (0–999) et résout le jet.
    /// </summary>
    public bool ReceiveRandom(int randomValue)
    {
        if (State != EngineState.WaitingDice) return false;

        var isReroll = _isPendingReroll;
        var diceSet = ParseRandomToDiceSet(randomValue);
        var result = ResolveWithSet(diceSet, _pendingRejected, _pendingAction, isReroll: isReroll);

        _session.LastResult = result;
        PushHistory(_session.LastResult);
        State = EngineState.Idle;
        _pendingRejected = null;
        _pendingAction = null;
        _isPendingReroll = false;
        return true;
    }

    /// <summary>Annule le jet ou le reroll en attente et rend le reroll consommé, le cas échéant.</summary>
    public void CancelPendingRoll()
    {
        if (State != EngineState.WaitingDice) return;
        if (_isPendingReroll)
            _session.RerollsUsed--;
        else
            PalierOverride = null;
        State = EngineState.Idle;
        _pendingRejected = null;
        _pendingAction = null;
        _isPendingReroll = false;
    }

    public void ResetEvent()
    {
        _session.Reset();
        State = EngineState.Idle;
        _pendingRejected = null;
        _pendingAction = null;
        _isPendingReroll = false;
        PalierOverride = null;
    }

    // --- privé ---

    private void RollWithAction(RollAction? action)
    {
        _session.LastResult = ResolveNewRoll(null, action);
        PushHistory(_session.LastResult);
        PalierOverride = null;
    }

    private void BeginRollWithAction(RollAction? action)
    {
        _pendingRejected = null;
        _pendingAction = action;
        _isPendingReroll = false;
        State = EngineState.WaitingDice;
    }

    private RollResult ResolveNewRoll(DiceSet? previousRejected, RollAction? action)
        => ResolveWithSet(_diceRoller.Roll(), previousRejected, action, isReroll: false);

    private RollResult ResolveWithSet(DiceSet set, DiceSet? previousRejected, RollAction? action, bool isReroll)
    {
        if (!isReroll)
            _lastRollOverride = PalierOverride;
        var (palier, reduction, palierTrait) = isReroll ? RerollPalier(action) : (PalierOverride ?? BasePalier, 0, null);
        var (effectiveMode, modesCancelled) = TraitEffectResolver.CombineModes(
            [Mode, .. TraitEffectResolver.ForcedModes(_equippedTraits, action)]);

        DiceSet chosen, rejected;

        if (effectiveMode == RollMode.Normal)
        {
            chosen = set;
            rejected = null!;
        }
        else
        {
            var other = previousRejected ?? _diceRoller.Roll();
            var pickMode = effectiveMode == RollMode.Avantage ? PickMode.Best : PickMode.Worst;
            var picked = _pickDiceSet.Execute(set, other, palier, pickMode);
            chosen = picked.Chosen;
            rejected = picked.Rejected;
        }

        var resolution = _resolveDiceSet.Execute(chosen, palier);
        var finalEffects = TraitEffectResolver.Resolve(_equippedTraits, action, chosen, _logger, isReroll) with
        {
            PalierReduction = reduction,
            PalierTraitNames = palierTrait is null ? [] : [palierTrait],
        };

        return new RollResult(
            chosen,
            effectiveMode == RollMode.Normal ? null : rejected,
            resolution.Successes,
            palier,
            finalEffects,
            action,
            effectiveMode
        )
        {
            ModesCancelled = modesCancelled,
        };
    }

    /// <summary>Palier d'un reroll : celui imposé au jet, sinon celui du rang baissé par les traits, au moins 1.</summary>
    private (int Palier, int Reduction, string? TraitName) RerollPalier(RollAction? action)
    {
        if ((PalierOverride ?? _lastRollOverride) is { } forced)
            return (forced, 0, null);

        var (value, traitName) = TraitEffectResolver.RerollPalierReduction(_equippedTraits, action);
        var palier = Math.Max(1, BasePalier - value);
        var reduction = BasePalier - palier;
        return (palier, reduction, reduction > 0 ? traitName : null);
    }

    public static DiceSet ParseRandomToDiceSet(int value)
    {
        var s = value.ToString("D3");
        var dice = new int[3];
        for (var i = 0; i < 3; i++)
        {
            var d = s[i] - '0';
            dice[i] = d == 0 ? 10 : d;
        }
        return new DiceSet(dice);
    }

    private void PushHistory(RollResult result)
    {
        History.Insert(0, new RollEntry(
            _session.Rank.Label,
            result.Chosen,
            result.Palier,
            result.RawSuccesses,
            result.Successes,
            result.Action?.Name));

        if (History.Count > 8) History.RemoveAt(8);
    }
}
