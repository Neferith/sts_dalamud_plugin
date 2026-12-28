using System;

namespace STSPlugin.Presentation;

/// <summary>Animation des dés en attente : une vague douce qui passe d'un dé au suivant.</summary>
public static class WaitingWave
{
    private const double Period = 1.2;
    private const double DieOffset = 0.18;
    private const double PulseLength = 0.5;

    /// <summary>Donne l'intensité d'un dé à un instant.</summary>
    /// <param name="time">Temps écoulé, en secondes.</param>
    /// <param name="index">Position du dé, à partir de 0.</param>
    /// <returns>De 0, au repos, à 1, au sommet de la vague.</returns>
    public static float Intensity(double time, int index)
    {
        var elapsed = time - index * DieOffset;
        var inCycle = elapsed - Math.Floor(elapsed / Period) * Period;
        if (inCycle >= PulseLength)
            return 0f;

        var wave = Math.Sin(Math.PI * inCycle / PulseLength);
        return (float)(wave * wave);
    }
}
