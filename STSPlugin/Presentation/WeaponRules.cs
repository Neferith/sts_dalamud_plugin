using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;

namespace STSPlugin.Presentation;

/// <summary>Règles des armes en main, communes aux jets et à la fiche.</summary>
public static class WeaponRules
{
    /// <summary>Donne le palier imposé à une action par ses conditions.</summary>
    /// <param name="action">Action lancée.</param>
    /// <param name="character">Personnage qui la lance.</param>
    /// <returns>8 si l'action exige une arme maîtrisée et qu'aucune n'est en main, sinon null.</returns>
    public static int? ForcedPalier(RollAction action, Character character)
        => action.Requirements.Contains(ActionRequirementType.Weapon) && !HasMasteredWeapon(character) ? 8 : null;

    /// <summary>Indique si une arme maîtrisée est en main.</summary>
    /// <param name="character">Personnage.</param>
    /// <returns>Faux aussi quand les mains sont vides.</returns>
    public static bool HasMasteredWeapon(Character character)
        => character.EquippedWeapons.Any(weapon => !character.IsWeaponUnmastered(weapon));

    /// <summary>Décrit l'état d'une arme de l'inventaire.</summary>
    /// <param name="character">Personnage.</param>
    /// <param name="weapon">Arme.</param>
    /// <returns>Les mains qui la portent, puis « Non maîtrisée » s'il y a lieu.</returns>
    public static IReadOnlyList<(string Text, TextTone Tone)> Describe(Character character, CharacterItem weapon)
    {
        var states = new List<(string Text, TextTone Tone)>();
        if (character.MainHandItemId == weapon.Id)
            states.Add(("En main principale", TextTone.Success));
        if (character.OffHandItemId == weapon.Id)
            states.Add(("En main secondaire", TextTone.Success));
        if (character.IsWeaponUnmastered(weapon))
            states.Add(("Non maîtrisée", TextTone.Warning));
        return states;
    }
}
