using System;

namespace STSPlugin.Presentation;

/// <summary>Définit les limites et les déplacements d'un compteur entier.</summary>
public static class CounterRules
{
    /// <summary>Indique si le compteur peut être diminué.</summary>
    /// <param name="value">Valeur actuelle.</param>
    /// <param name="minimum">Limite minimale.</param>
    /// <returns>Vrai si la valeur est strictement supérieure au minimum.</returns>
    public static bool CanDecrement(int value, int minimum)
        => value > minimum;

    /// <summary>Indique si le compteur peut être augmenté.</summary>
    /// <param name="value">Valeur actuelle.</param>
    /// <param name="maximum">Limite maximale.</param>
    /// <returns>Vrai si la valeur est strictement inférieure au maximum.</returns>
    public static bool CanIncrement(int value, int maximum)
        => value < maximum;

    /// <summary>Borne une valeur dans les limites du compteur.</summary>
    /// <param name="value">Valeur à borner.</param>
    /// <param name="minimum">Limite minimale.</param>
    /// <param name="maximum">Limite maximale.</param>
    /// <returns>La valeur bornée.</returns>
    public static int Clamp(int value, int minimum, int maximum)
        => Math.Clamp(value, minimum, maximum);
}
