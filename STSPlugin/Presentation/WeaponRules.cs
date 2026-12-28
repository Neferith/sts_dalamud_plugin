using System.Collections.Generic;
using Sts.Domain;
using Sts.Domain.Character;

namespace STSPlugin.Presentation;

/// <summary>Règles des armes en main, communes aux jets et à la fiche.</summary>
public static class WeaponRules
{
    /// <summary>Donne le palier imposé à une action par ses conditions.</summary>
    /// <param name="action">Action lancée.</param>
    /// <param name="skills">Armes du personnage qui la lance.</param>
    /// <param name="isTraining">Vrai pendant un entraînement, où l'arme ne compte pas.</param>
    /// <returns>8 si l'action exige une arme maîtrisée et qu'aucune n'est en main, sinon null.</returns>
    public static int? ForcedPalier(RollAction action, CharacterSkills skills, bool isTraining)
        => !isTraining && action.Requirements.Contains(ActionRequirementType.Weapon) && !skills.HasMasteredWeapon ? 8 : null;

    /// <summary>Décrit l'état d'une arme de l'inventaire.</summary>
    /// <param name="character">Personnage.</param>
    /// <param name="skills">Ses armes.</param>
    /// <param name="weapon">Arme.</param>
    /// <returns>Les mains qui la portent, puis « Non maîtrisée » s'il y a lieu.</returns>
    public static IReadOnlyList<(string Text, TextTone Tone)> Describe(
        Character character, CharacterSkills skills, CharacterItem weapon)
    {
        var states = new List<(string Text, TextTone Tone)>();
        if (character.MainHandItemId == weapon.Id)
            states.Add(("En main principale", TextTone.Success));
        if (character.OffHandItemId == weapon.Id)
            states.Add(("En main secondaire", TextTone.Success));
        if (skills.IsUnmastered(weapon))
            states.Add(("Non maîtrisée", TextTone.Warning));
        return states;
    }
}
