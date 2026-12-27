using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Sts.Domain;

/// <summary>
/// Type de prérequis matériel pour une action de jet.
/// </summary>
public enum ActionRequirementType
{
    /// <summary>
    /// Nécessite une arme équipée.
    /// Si aucune arme équipée, ou si toutes les armes équipées sont non maîtrisées
    /// (compétence niveau 0), le palier d'attaque passe à 8.
    /// </summary>
    Weapon,
}

/// <summary>
/// Représente une action de jet prête à l'emploi.
/// </summary>
public class RollAction
{
    /// <summary>Identifiant unique (ex : "attaque_magique").</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Nom affiché dans la quickbar.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Contextes du jet, au format de la version 25.5. Traduits par <see cref="LegacyContexts"/>
    /// quand <see cref="Details"/> est absent, et toujours écrits dans les fiches pour cette version.
    /// </summary>
    public List<string> Contexts { get; set; } = [];

    /// <summary>
    /// Ce qu'est le jet, ou null si l'action n'a que des contextes.
    /// Une caractéristique sans valeur est demandée au joueur quand il lance l'action.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActionDetails? Details { get; set; } = null;

    /// <summary>
    /// Prérequis matériels pour ce jet.
    /// Évalués avant le lancer — peuvent modifier le palier ou d'autres paramètres.
    /// </summary>
    public List<ActionRequirementType> Requirements { get; set; } = [];

    /// <summary>Action prédéfinie (règles) — non supprimable par le joueur.</summary>
    public bool IsPredefined { get; set; } = false;

    /// <summary>Jets décrits par l'action : ses précisions, ou la traduction de ses contextes.</summary>
    /// <returns>Un élément par jet possible. Vide si l'action ne se traduit pas.</returns>
    public IReadOnlyList<ActionDetails> ResolveDetails()
        => Details is null ? LegacyContexts.Translate(Contexts) : [Details];
}
