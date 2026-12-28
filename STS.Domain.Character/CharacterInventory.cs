namespace Sts.Domain.Character;

/// <summary>Modifications de l'inventaire, communes au plugin et au site.</summary>
public static class CharacterInventory
{
    /// <summary>
    /// Ajoute un objet, ou remplace celui qui a le même identifiant. Sa place, son icône et son emplacement en main
    /// restent ceux de la fiche.
    /// </summary>
    /// <param name="character">Fiche modifiée.</param>
    /// <param name="item">Objet saisi, copié dans la fiche.</param>
    public static void SaveItem(this Character character, CharacterItem item)
    {
        var index = character.Inventory.FindIndex(known => known.Id == item.Id);
        var known = index < 0 ? null : character.Inventory[index];
        var saved = new CharacterItem
        {
            Id = item.Id,
            Name = item.Name,
            Description = item.Description,
            Category = item.Category,
            LinkedAbilityId = item.LinkedAbilityId,
            Quantity = item.Quantity,
            Effects = item.Effects,
            IsEquipped = known?.IsEquipped ?? false,
            IconId = known?.IconId ?? item.IconId,
            SortIndex = known?.SortIndex ?? character.Inventory.Count,
        };

        if (known is null) character.Inventory.Add(saved);
        else character.Inventory[index] = saved;
    }
}
