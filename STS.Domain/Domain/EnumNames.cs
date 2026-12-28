using System;
using System.Linq;

namespace Sts.Domain;

/// <summary>Lit les noms écrits dans les données. Un nom inconnu n'est jamais remplacé par une autre valeur.</summary>
public static class EnumNames
{
    /// <summary>Lit un nom exact. <see cref="Enum.TryParse{T}(string, out T)"/> accepterait aussi les nombres.</summary>
    /// <typeparam name="T">Énumération attendue.</typeparam>
    /// <param name="name">Nom écrit dans les données, ou null.</param>
    /// <param name="value">Valeur lue.</param>
    /// <returns>Faux si le nom est absent ou inconnu.</returns>
    public static bool TryRead<T>(string? name, out T value) where T : struct, Enum
    {
        value = default;
        return Enum.GetNames<T>().Contains(name) && Enum.TryParse(name, out value);
    }

    /// <summary>Lit un nom exact.</summary>
    /// <typeparam name="T">Énumération attendue.</typeparam>
    /// <param name="name">Nom écrit dans les données, ou null.</param>
    /// <returns>La valeur, ou null si le nom est absent ou inconnu.</returns>
    public static T? Read<T>(string? name) where T : struct, Enum
        => TryRead<T>(name, out var value) ? value : null;
}
