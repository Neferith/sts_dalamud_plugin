using System.Linq;

namespace Sts.Domain.Character;

/// <summary>
/// Protège les fiches des anciennes versions du plugin. Elles renvoient la fiche entière, sans les champs
/// qu'elles ne connaissent pas : les enregistrer telles quelles effacerait ces champs.
/// </summary>
public static class CharacterMerge
{
    /// <summary>Reprend de la fiche enregistrée les champs facultatifs que la fiche reçue ne contient pas.</summary>
    /// <param name="stored">Fiche enregistrée, jamais modifiée.</param>
    /// <param name="received">Fiche reçue, complétée sur place. Une valeur envoyée, même 0, l'emporte.</param>
    public static void KeepUnsent(Character stored, Character received)
    {
        received.CompanyCredits ??= stored.CompanyCredits;
        foreach (var item in received.Inventory)
            item.Quantity ??= stored.Inventory.FirstOrDefault(known => known.Id == item.Id)?.Quantity;
    }
}
