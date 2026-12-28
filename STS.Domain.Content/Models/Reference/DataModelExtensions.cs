using Sts.Domain.DataSource;

namespace Sts.Domain.Content.Models;

/// <summary>Accès aux listes des données de référence par sorte d'élément.</summary>
public static class DataModelExtensions
{
    /// <summary>Rend la liste d'une sorte d'élément.</summary>
    /// <typeparam name="T">Sorte d'élément.</typeparam>
    /// <param name="data">Données de référence.</param>
    /// <returns>La liste elle-même : la modifier modifie les données.</returns>
    /// <exception cref="ArgumentException">Cette sorte d'élément n'est pas une donnée de référence.</exception>
    public static List<T> ListOf<T>(this DataModel data) where T : class, IHasId
    {
        object?[] lists =
            [data.Characteristics, data.ActionTypes, data.Actions, data.Traits, data.Jobs, data.Abilities];
        return lists.OfType<List<T>>().FirstOrDefault()
            ?? throw new ArgumentException($"{typeof(T).Name} n'est pas une donnée de référence.");
    }

    /// <summary>Indique si chaque liste a au moins un élément. Faux tant que le premier import n'est pas fait.</summary>
    /// <param name="data">Données de référence.</param>
    /// <returns>Vrai si les données peuvent être distribuées.</returns>
    public static bool IsComplete(this DataModel data)
        => data is
        {
            Characteristics.Count: > 0, ActionTypes.Count: > 0, Actions.Count: > 0,
            Traits.Count: > 0, Jobs.Count: > 0, Abilities.Count: > 0,
        };
}
