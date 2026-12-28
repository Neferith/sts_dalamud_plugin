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

    /// <summary>Traits d'un reroll : ceux du personnage, et ceux armés pour le jet qu'il relance.</summary>
    private IReadOnlyList<Trait> _rerollTraits = [];

    private DiceSet? _pendingRejected;
    private RollAction? _pendingAction;
    private bool _isPendingReroll;

    /// <summary>Clé du reroll d'action dépensé par l'attente en cours, ou null s'il vient des rerolls de l'event.</summary>
    private string? _pendingActionReroll;

    private (RollMode Mode, bool Cancelled) _pendingMode;

    /// <summary>Palier imposé au dernier jet : il vaut aussi pour ses rerolls.</summary>
    private int? _lastRollOverride;

    /// <summary>Bonus saisi pour le dernier jet : il vaut aussi pour ses rerolls.</summary>
    private int _lastRollBonus;

    /// <summary>Clé des rerolls reçus d'un allié, parmi ceux qui ne valent que pour une action.</summary>
    private const string ReceivedKey = "#reçu";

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

    /// <summary>Plus grand bonus que le joueur peut saisir.</summary>
    public const int MaxSuccessBonus = 5;

    /// <summary>Réussites ajoutées au prochain jet, de 0 à <see cref="MaxSuccessBonus"/>. Revient à 0 une fois le jet résolu.</summary>
    public int SuccessBonus
    {
        get;
        set => field = Math.Clamp(value, 0, MaxSuccessBonus);
    }

    /// <summary>Palier calculé depuis le rang et le modificateur, sans palier forcé.</summary>
    public int BasePalier => _computePalier.Execute(_session.Rank, _session.Modifier);

    /// <summary>Palier du jet à venir, ou du reroll en attente du /random.</summary>
    public int EffectivePalier => PendingReplacement is not null
        ? _session.LastResult!.Palier
        : PalierOf(State == EngineState.WaitingDice ? _pendingAction : null, _isPendingReroll).Palier;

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

    /// <summary>Rerolls restants qui ne valent que pour l'action du jet affiché. Dépensés avant ceux de l'event.</summary>
    public IReadOnlyList<ActionReroll> ActionRerolls
        => AvailableActionRerolls()
            .Select(reroll => new ActionReroll(reroll.TraitName, reroll.Left))
            .ToList();

    /// <summary>Indique si le jet affiché peut être relancé.</summary>
    public bool CanReroll
        => _session.LastResult is { Replacement: null } && (RerollsLeft > 0 || AvailableActionRerolls().Any());

    /// <summary>Indique qu'un reroll reçu d'un allié attend d'être dépensé sur le jet affiché.</summary>
    public bool HasReceivedReroll => _session.RerollsReceived > _session.ActionRerollsUsed.GetValueOrDefault(ReceivedKey);

    /// <summary>Rerolls offerts depuis le début de l'event.</summary>
    public int RerollsGiven => _session.RerollsGiven;

    /// <summary>Dé attendu à la place d'un jet raté : nom du trait et nombre de faces, ou null.</summary>
    public (string TraitName, int Faces)? PendingReplacement { get; private set; }

    public EngineState State { get; private set; } = EngineState.Idle;

    /// <summary>Premier set reçu d'un jet qui attend encore son second /random, ou null.</summary>
    public DiceSet? PendingFirstSet { get; private set; }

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

    /// <summary>Change les traits du personnage.</summary>
    /// <param name="traits">Traits du prochain jet.</param>
    /// <param name="rerollTraits">Traits d'un reroll du jet affiché, ou null si ce sont les mêmes.</param>
    public void SetEquippedTraits(IReadOnlyList<Trait> traits, IReadOnlyList<Trait>? rerollTraits = null)
    {
        _equippedTraits = traits;
        _rerollTraits = rerollTraits ?? traits;
    }

    // --- rerolls entre alliés ---

    /// <summary>Offre un reroll de l'event à un allié.</summary>
    /// <returns>Faux s'il n'en reste pas.</returns>
    public bool GiveReroll()
    {
        if (RerollsLeft <= 0) return false;
        _session.RerollsUsed++;
        _session.RerollsGiven++;
        return true;
    }

    /// <summary>Reprend le dernier reroll offert, en cas d'erreur.</summary>
    public void TakeBackReroll()
    {
        if (_session.RerollsGiven <= 0) return;
        _session.RerollsUsed--;
        _session.RerollsGiven--;
    }

    /// <summary>Ajoute au jet affiché un reroll reçu d'un allié, ou le retire s'il n'est pas dépensé.</summary>
    /// <param name="isReceived">Vrai pour l'ajouter.</param>
    public void SetReceivedReroll(bool isReceived)
    {
        if (!HasRolled || State == EngineState.WaitingDice || isReceived == HasReceivedReroll) return;
        _session.RerollsReceived += isReceived ? 1 : -1;
    }

    // --- dé à la place d'un jet raté ---

    /// <summary>[Mode Internal] Remplace un jet raté par le résultat d'un dé.</summary>
    /// <param name="traitName">Trait qui le permet.</param>
    /// <param name="faces">Nombre de faces.</param>
    /// <returns>Faux si le jet affiché n'est pas raté.</returns>
    public bool RollReplacement(string traitName, int faces)
    {
        if (State == EngineState.WaitingDice || !ReplacementRules.IsReplaceable(_session.LastResult)) return false;
        Replace(new ReplacementRoll(traitName, faces, _diceRoller.RollDie(faces)));
        return true;
    }

    /// <summary>[Mode GameRandom] Attend le /random du dé qui remplacera un jet raté.</summary>
    /// <param name="traitName">Trait qui le permet.</param>
    /// <param name="faces">Nombre de faces.</param>
    /// <returns>Faux si le jet affiché n'est pas raté.</returns>
    public bool BeginReplacement(string traitName, int faces)
    {
        if (State == EngineState.WaitingDice || !ReplacementRules.IsReplaceable(_session.LastResult)) return false;
        PendingReplacement = (traitName, faces);
        State = EngineState.WaitingDice;
        return true;
    }

    private void Replace(ReplacementRoll replacement)
    {
        _session.LastResult = _session.LastResult! with { Replacement = replacement };
        if (History.Count > 0)
            History[0] = History[0] with { TotalSuccesses = replacement.Value, ReplacedBy = replacement.TraitName };
    }

    public void ChangeRank(RankKey rankKey)
    {
        _session.Rank = Rank.Get(rankKey);
        _session.Reset();
        ClearPending();
        SuccessBonus = 0;
    }

    // --- mode Internal ---

    /// <summary>[Mode Internal] Jet manuel sans action.</summary>
    public void Roll() => RollWithAction(null);

    /// <summary>[Mode Internal] Jet avec une action — effets de traits calculés.</summary>
    public void Roll(RollAction action) => RollWithAction(action);

    /// <summary>[Mode Internal] Relance les 3 dés si un reroll est disponible.</summary>
    public bool Reroll()
    {
        if (!CanReroll) return false;

        SpendReroll();
        var action = _session.LastResult?.Action;
        var result = ResolveInternal(_session.LastResult?.Rejected, action, isReroll: true);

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
        if (!CanReroll) return false;

        _pendingActionReroll = SpendReroll();
        _pendingRejected = _session.LastResult?.Rejected;
        _pendingAction = _session.LastResult?.Action;
        _isPendingReroll = true;
        PendingFirstSet = null;
        _pendingMode = DecideMode(_pendingAction, isReroll: true);
        State = EngineState.WaitingDice;
        return true;
    }

    /// <summary>
    /// [Mode GameRandom] Reçoit la valeur brute du /random (0–999) et résout le jet.
    /// Avec avantage ou désavantage, sans set écarté à comparer, le premier /random est gardé dans
    /// <see cref="PendingFirstSet"/> et l'attente continue jusqu'au second.
    /// </summary>
    /// <param name="randomValue">Valeur du /random.</param>
    /// <returns>True si la valeur est prise, false si aucun jet n'attend.</returns>
    public bool ReceiveRandom(int randomValue)
    {
        if (State != EngineState.WaitingDice) return false;

        if (PendingReplacement is { } replacement)
        {
            if (randomValue < 1 || randomValue > replacement.Faces) return false;
            Replace(new ReplacementRoll(replacement.TraitName, replacement.Faces, randomValue));
            ClearPending();
            return true;
        }

        var set = ParseRandomToDiceSet(randomValue);
        var other = _pendingRejected;
        if (_pendingMode.Mode != RollMode.Normal && other is null)
        {
            if (PendingFirstSet is null)
            {
                PendingFirstSet = set;
                return true;
            }

            (set, other) = (PendingFirstSet, set);
        }

        _session.LastResult = ResolveWithSets(set, other, _pendingAction, _isPendingReroll, _pendingMode);
        PushHistory(_session.LastResult);
        ClearPending();
        return true;
    }

    /// <summary>Annule le jet ou le reroll en attente et rend le reroll consommé, le cas échéant.</summary>
    public void CancelPendingRoll()
    {
        if (State != EngineState.WaitingDice) return;
        if (PendingReplacement is not null)
        {
            ClearPending();
            return;
        }

        if (_isPendingReroll && _pendingActionReroll is { } key)
            _session.ActionRerollsUsed[key]--;
        else if (_isPendingReroll)
            _session.RerollsUsed--;
        else
            PalierOverride = null;
        ClearPending();
    }

    public void ResetEvent()
    {
        _session.Reset();
        ClearPending();
        PalierOverride = null;
        SuccessBonus = 0;
    }

    // --- privé ---

    private void RollWithAction(RollAction? action)
    {
        _session.LastResult = ResolveInternal(null, action, isReroll: false);
        PushHistory(_session.LastResult);
        PalierOverride = null;
    }

    private void BeginRollWithAction(RollAction? action)
    {
        _pendingRejected = null;
        _pendingAction = action;
        _isPendingReroll = false;
        PendingFirstSet = null;
        _pendingMode = DecideMode(action, isReroll: false);
        State = EngineState.WaitingDice;
    }

    private void ClearPending()
    {
        State = EngineState.Idle;
        PendingFirstSet = null;
        PendingReplacement = null;
        _pendingRejected = null;
        _pendingAction = null;
        _isPendingReroll = false;
        _pendingActionReroll = null;
    }

    private IEnumerable<(string Key, string TraitName, int Left)> AvailableActionRerolls()
    {
        var action = State == EngineState.WaitingDice ? _pendingAction : LastResult?.Action;
        return RerollRules.ForAction(_rerollTraits, action)
            .Prepend((Key: ReceivedKey, TraitName: "reçu", Total: _session.RerollsReceived))
            .Select(reroll => (
                reroll.Key,
                reroll.TraitName,
                Left: reroll.Total - _session.ActionRerollsUsed.GetValueOrDefault(reroll.Key)))
            .Where(reroll => reroll.Left > 0);
    }

    /// <summary>Dépense un reroll, d'abord parmi ceux de l'action.</summary>
    /// <returns>La clé du reroll d'action dépensé, ou null s'il vient des rerolls de l'event.</returns>
    private string? SpendReroll()
    {
        var key = AvailableActionRerolls().Select(reroll => reroll.Key).FirstOrDefault();
        if (key is null)
            _session.RerollsUsed++;
        else
            _session.ActionRerollsUsed[key] = _session.ActionRerollsUsed.GetValueOrDefault(key) + 1;
        return key;
    }

    /// <summary>Combine le mode choisi et ceux des traits.</summary>
    private (RollMode Mode, bool Cancelled) DecideMode(RollAction? action, bool isReroll)
        => TraitEffectResolver.CombineModes([Mode, .. TraitEffectResolver.ForcedModes(TraitsOf(isReroll), action)]);

    private IReadOnlyList<Trait> TraitsOf(bool isReroll) => isReroll ? _rerollTraits : _equippedTraits;

    /// <summary>Tire les dés dans le plugin, avec un second set si le mode en demande un.</summary>
    private RollResult ResolveInternal(DiceSet? previousRejected, RollAction? action, bool isReroll)
    {
        var mode = DecideMode(action, isReroll);
        var set = _diceRoller.Roll();
        var other = mode.Mode == RollMode.Normal ? null : previousRejected ?? _diceRoller.Roll();
        return ResolveWithSets(set, other, action, isReroll, mode);
    }

    private RollResult ResolveWithSets(
        DiceSet set, DiceSet? other, RollAction? action, bool isReroll, (RollMode Mode, bool Cancelled) mode)
    {
        if (!isReroll)
        {
            _lastRollOverride = PalierOverride;
            _lastRollBonus = SuccessBonus;
            SuccessBonus = 0;
            _session.RerollsReceived = 0;
            _session.ActionRerollsUsed.Remove(ReceivedKey);
        }

        var (palier, reduction, palierTrait) = PalierOf(action, isReroll);

        var chosen = set;
        DiceSet? rejected = null;
        if (mode.Mode != RollMode.Normal && other is not null)
        {
            var pickMode = mode.Mode == RollMode.Avantage ? PickMode.Best : PickMode.Worst;
            var picked = _pickDiceSet.Execute(set, other, palier, pickMode);
            chosen = picked.Chosen;
            rejected = picked.Rejected;
        }

        var resolution = _resolveDiceSet.Execute(chosen, palier);
        var finalEffects = TraitEffectResolver.Resolve(TraitsOf(isReroll), action, chosen, _logger, isReroll) with
        {
            PalierReduction = reduction,
            PalierTraitNames = palierTrait is null ? [] : [palierTrait],
        };

        return new RollResult(
            chosen,
            rejected,
            resolution.Successes,
            palier,
            finalEffects,
            action,
            mode.Mode
        )
        {
            ModesCancelled = mode.Cancelled,
            SuccessBonus = _lastRollBonus,
            IsReroll = isReroll,
        };
    }

    /// <summary>Palier d'un jet : celui imposé, sinon celui du rang baissé par les traits, au moins 1. Un reroll garde celui imposé à son jet.</summary>
    private (int Palier, int Reduction, string? TraitName) PalierOf(RollAction? action, bool isReroll)
    {
        if ((PalierOverride ?? (isReroll ? _lastRollOverride : null)) is { } forced)
            return (forced, 0, null);

        var (value, traitName) = TraitEffectResolver.PalierReduction(TraitsOf(isReroll), action, isReroll);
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
