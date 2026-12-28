using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Dice;

namespace STSPlugin.Presentation;

/// <summary>
/// Traits déclarés et utilisations comptées du personnage joué. Rien n'est enregistré.
/// Un trait « pour un seul jet » reste armé jusqu'à un jet qu'il concerne, puis ne vaut plus que pour ses rerolls.
/// </summary>
public sealed class CombatSession
{
    private readonly HashSet<string> _activeStances = [];
    private readonly Dictionary<string, LimitedUse?> _armed = [];
    private readonly HashSet<string> _spentOnLastRoll = [];
    private readonly Dictionary<LimitedUse, int> _uses = [];
    private Guid? _characterId;

    /// <summary>Identifiants des traits qui valent pour le prochain jet : postures actives et traits armés.</summary>
    public IReadOnlyCollection<string> ActiveTraits => [.. _activeStances, .. _armed.Keys];

    /// <summary>Identifiants des traits qui valent pour un reroll du dernier jet.</summary>
    public IReadOnlyCollection<string> RerollTraits => [.. _activeStances, .. _spentOnLastRoll];

    /// <summary>Suit la fiche jouée : un autre personnage remet tout à zéro, un trait retiré s'arrête.</summary>
    /// <param name="characterId">Identifiant du personnage actif.</param>
    /// <param name="traits">Ses traits.</param>
    public void Follow(Guid characterId, IReadOnlyList<Trait> traits)
    {
        if (_characterId != characterId)
            StartEvent();
        _characterId = characterId;

        var owned = traits.Select(trait => trait.Id).ToHashSet();
        _activeStances.IntersectWith(owned);
        _spentOnLastRoll.IntersectWith(owned);
        foreach (var id in _armed.Keys.Where(id => !owned.Contains(id)).ToList())
            Disarm(id);
    }

    /// <summary>
    /// Active ou coupe un trait qui se déclare. L'activer compte une utilisation s'il est limité.
    /// À 0, une posture s'active quand même ; un trait à un seul jet, non. Le décocher avant le jet rend l'utilisation.
    /// </summary>
    /// <param name="trait">Trait qui se déclare.</param>
    /// <param name="isActive">Vrai pour l'activer.</param>
    public void Declare(Trait trait, bool isActive)
    {
        if (trait.Activation?.Mode == ActivationMode.NextRoll)
        {
            if (!isActive) Disarm(trait.Id);
            else if (CanDeclare(trait) && _armed.TryAdd(trait.Id, LimitedUse.Of(trait)) && _armed[trait.Id] is { } armed)
                Use(armed);
        }
        else if (!isActive)
            _activeStances.Remove(trait.Id);
        else if (_activeStances.Add(trait.Id) && LimitedUse.Of(trait) is { } use)
            Use(use);
    }

    /// <summary>Indique un trait que le joueur peut cocher ou décocher.</summary>
    /// <param name="trait">Trait qui se déclare.</param>
    /// <returns>Faux pour un trait à un seul jet déjà utilisé.</returns>
    public bool CanDeclare(Trait trait)
        => trait.Activation?.Mode != ActivationMode.NextRoll
            || IsArmed(trait.Id)
            || LimitedUse.Of(trait) is not { } use
            || Remaining(use) > 0;

    /// <summary>Indique un trait armé pour le prochain jet.</summary>
    /// <param name="traitId">Identifiant du trait.</param>
    /// <returns>Vrai tant qu'aucun jet ne l'a utilisé.</returns>
    public bool IsArmed(string traitId) => _armed.ContainsKey(traitId);

    /// <summary>Désarme les traits que ce jet a utilisés. Un reroll n'en utilise pas d'autres.</summary>
    /// <param name="traits">Traits du jet, avec leurs effets du moment.</param>
    /// <param name="result">Résultat du jet.</param>
    public void CompleteRoll(IReadOnlyList<Trait> traits, RollResult result)
    {
        if (result.IsReroll || result.Replacement is not null) return;

        _spentOnLastRoll.Clear();
        foreach (var trait in traits.Where(trait => IsArmed(trait.Id) && Concerns(trait, result.Action)))
        {
            _armed.Remove(trait.Id);
            _spentOnLastRoll.Add(trait.Id);
        }
    }

    /// <summary>Donne les utilisations restantes.</summary>
    /// <param name="item">Trait ou compétence.</param>
    /// <returns>Un nombre entre 0 et le maximum.</returns>
    public int Remaining(LimitedUse item) => item.Limit.Count - _uses.GetValueOrDefault(item);

    /// <summary>Compte une utilisation, s'il en reste.</summary>
    /// <param name="item">Trait ou compétence.</param>
    public void Use(LimitedUse item)
    {
        if (Remaining(item) > 0)
            _uses[item] = _uses.GetValueOrDefault(item) + 1;
    }

    /// <summary>Rend la dernière utilisation.</summary>
    /// <param name="item">Trait ou compétence.</param>
    public void Undo(LimitedUse item) => _uses[item] = Math.Max(0, _uses.GetValueOrDefault(item) - 1);

    /// <summary>
    /// Commence un combat : coupe ce qui est déclaré et rend les utilisations par combat.
    /// Un trait armé qui n'a pas servi garde son utilisation.
    /// </summary>
    public void StartCombat()
    {
        _activeStances.Clear();
        _spentOnLastRoll.Clear();
        foreach (var id in _armed.Keys.ToList())
            Disarm(id);
        foreach (var item in _uses.Keys.Where(item => item.Limit.Period == UsagePeriod.Combat).ToList())
            _uses.Remove(item);
    }

    /// <summary>Commence un event : remet tout à zéro.</summary>
    public void StartEvent()
    {
        _activeStances.Clear();
        _spentOnLastRoll.Clear();
        _armed.Clear();
        _uses.Clear();
    }

    private void Disarm(string traitId)
    {
        if (_armed.Remove(traitId, out var use) && use is not null)
            Undo(use);
    }

    private static bool Concerns(Trait trait, RollAction? action)
        => trait.Effects?.Any(effect => effect.Type != TraitEffectType.Manual && effect.AppliesTo(action)) == true;
}
