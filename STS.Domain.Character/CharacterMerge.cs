using System.Linq;

namespace Sts.Domain.Character;

/// <summary>
/// Protège les fiches des anciennes versions du plugin. Elles renvoient la fiche entière, sans les champs
/// qu'elles ne connaissent pas : les enregistrer telles quelles effacerait ces champs.
/// </summary>
public static class CharacterMerge
{
    /// <summary>
    /// Reprend de la fiche enregistrée les champs que la version qui envoie la fiche ne connaît pas.
    /// Un champ qu'elle connaît et laisse vide est vidé exprès : il n'est pas repris.
    /// </summary>
    /// <param name="stored">Fiche enregistrée, jamais modifiée.</param>
    /// <param name="received">Fiche reçue, complétée sur place.</param>
    public static void KeepUnknown(Character stored, Character received)
    {
        // Un champ ajouté par une version suivante se reprend de la même façon, sous le numéro de cette version.
        if (received.Format >= 26) return;

        received.CompanyCredits = stored.CompanyCredits;
        foreach (var item in received.Inventory)
        {
            var known = stored.Inventory.FirstOrDefault(candidate => candidate.Id == item.Id);
            item.Quantity = known?.Quantity;
            item.Effects = known?.Effects;
        }
    }
}
