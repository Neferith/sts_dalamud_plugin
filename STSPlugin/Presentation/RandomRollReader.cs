using System.Text.RegularExpressions;

namespace STSPlugin.Presentation;

/// <summary>Lit la valeur d'un /random dans un message de chat.</summary>
public static class RandomRollReader
{
    private static readonly Regex RandomRegex = new(@"(\d+)[^\d]*$", RegexOptions.Compiled);

    /// <summary>Essaie de lire un /random valide émis par le joueur local.</summary>
    /// <param name="isRandom">Indique si le message est du type /random.</param>
    /// <param name="isLocalPlayer">Indique si le message vient du joueur local.</param>
    /// <param name="text">Texte du message.</param>
    /// <param name="value">Valeur lue, ou zéro en cas d'échec.</param>
    /// <returns>True si un /random valide est lu, false sinon.</returns>
    public static bool TryRead(bool isRandom, bool isLocalPlayer, string text, out int value)
    {
        value = 0;
        if (!isRandom || !isLocalPlayer) return false;

        var match = RandomRegex.Match(text);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out value))
        {
            value = 0;
            return false;
        }

        if (value < 0 || value > 999)
        {
            value = 0;
            return false;
        }

        return true;
    }
}
