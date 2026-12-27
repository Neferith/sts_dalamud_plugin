using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace STSPlugin.Presentation;

/// <summary>Postures actives et utilisations comptées du personnage joué. Rien n'est enregistré.</summary>
public sealed class CombatSession
{
    private readonly HashSet<string> _activeStances = [];
    private readonly Dictionary<LimitedUse, int> _uses = [];
    private Guid? _characterId;

    /// <summary>Identifiants des traits activés.</summary>
    public IReadOnlyCollection<string> ActiveStances => _activeStances;

    /// <summary>Suit la fiche jouée : un autre personnage remet tout à zéro, un trait retiré s'arrête.</summary>
    /// <param name="characterId">Identifiant du personnage actif.</param>
    /// <param name="traits">Ses traits.</param>
    public void Follow(Guid characterId, IReadOnlyList<Trait> traits)
    {
        if (_characterId != characterId)
            StartEvent();
        _characterId = characterId;
        _activeStances.IntersectWith(traits.Select(trait => trait.Id));
    }

    /// <summary>Active ou coupe une posture.</summary>
    /// <param name="traitId">Identifiant du trait.</param>
    /// <param name="isActive">Vrai pour l'activer.</param>
    public void SetStance(string traitId, bool isActive)
    {
        if (isActive)
            _activeStances.Add(traitId);
        else
            _activeStances.Remove(traitId);
    }

    /// <summary>Donne les utilisations restantes.</summary>
    /// <param name="item">Trait ou compétence.</param>
    /// <returns>Un nombre entre 0 et le maximum.</returns>
    public int Remaining(LimitedUse item) => item.Limit.MaxUses() - _uses.GetValueOrDefault(item);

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

    /// <summary>Commence un combat : coupe les postures et rend les utilisations par combat.</summary>
    public void StartCombat()
    {
        _activeStances.Clear();
        foreach (var item in _uses.Keys.Where(item => item.Limit.IsPerCombat()).ToList())
            _uses.Remove(item);
    }

    /// <summary>Commence un event : remet tout à zéro.</summary>
    public void StartEvent()
    {
        _activeStances.Clear();
        _uses.Clear();
    }
}
