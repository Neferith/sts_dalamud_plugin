using System;
using System.Collections.Generic;

namespace STSPlugin.Presentation;

/// <summary>Calcule le contenu d'une jauge de niveau sans la dessiner.</summary>
public static class LevelGaugeModel
{
    /// <summary>Calcule l'état plein ou vide de chaque segment.</summary>
    /// <param name="level">Niveau actuel.</param>
    /// <param name="maxLevel">Nombre maximal de niveaux.</param>
    /// <returns>Une entrée par segment, dans l'ordre des niveaux.</returns>
    public static IReadOnlyList<bool> GetSegments(int level, int maxLevel)
    {
        if (maxLevel < 0)
            throw new ArgumentOutOfRangeException(nameof(maxLevel));

        var filledSegments = Math.Clamp(level, 0, maxLevel);
        var segments = new bool[maxLevel];
        for (var i = 0; i < segments.Length; i++)
            segments[i] = i < filledSegments;

        return segments;
    }

    /// <summary>Construit l'infobulle de la jauge.</summary>
    /// <param name="level">Niveau actuel.</param>
    /// <param name="maxLevel">Nombre maximal de niveaux.</param>
    /// <returns>Le texte de l'infobulle.</returns>
    public static string GetTooltip(int level, int maxLevel)
        => FormattableString.Invariant($"Niveau {level} sur {maxLevel}");
}
