using System.Linq;
using System.Text.RegularExpressions;

namespace STSPlugin.Presentation;

/// <summary>Lit la valeur d'un /random dans un message de chat.</summary>
public static class RandomRollReader
{
    /// <summary>Plus grande valeur d'un /random sans nombre de faces.</summary>
    private const int MaxValue = 999;

    private static readonly Regex Numbers = new(@"\d+", RegexOptions.Compiled);

    /// <summary>Essaie de lire un /random valide émis par le joueur local.</summary>
    /// <param name="isRandom">Indique si le message est du type /random.</param>
    /// <param name="isLocalPlayer">Indique si le message vient du joueur local.</param>
    /// <param name="text">Texte du message.</param>
    /// <param name="value">Valeur lue, ou zéro en cas d'échec.</param>
    /// <param name="faces">
    /// Faces du dé attendu, ou null pour un /random ordinaire. Le jeu les écrit dans le message
    /// (« Lancer d'un dé 3 ! Vous obtenez un 2 ! ») : un /random d'une autre sorte est refusé.
    /// </param>
    /// <returns>True si un /random valide est lu, false sinon.</returns>
    public static bool TryRead(bool isRandom, bool isLocalPlayer, string text, out int value, int? faces = null)
    {
        value = 0;
        if (!isRandom || !isLocalPlayer) return false;

        var numbers = Numbers.Matches(text)
            .Select(match => int.TryParse(match.Value, out var number) ? number : int.MaxValue)
            .ToList();
        // Une fois le nombre de faces retiré, le dernier nombre est le résultat, quel que soit l'ordre de la phrase.
        if (faces is { } expected && !numbers.Remove(expected)) return false;
        if (numbers.Count == 0 || numbers[^1] > (faces ?? MaxValue)) return false;
        if (faces is null && numbers.SkipLast(1).Any(number => number < MaxValue)) return false;

        value = numbers[^1];
        return true;
    }
}
