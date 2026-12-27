using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sts.Domain.DataSource;

/// <summary>Modèle racine du fichier data.json.</summary>
public class DataModel
{
    [JsonPropertyName("jobs")]
    public List<JobData> Jobs { get; set; } = [];

    [JsonPropertyName("traits")]
    public List<TraitData> Traits { get; set; } = [];

    /// <summary>Caractéristiques des jets et leurs valeurs. Vide dans les données de la version 25.5.</summary>
    [JsonPropertyName("characteristics")]
    public List<CharacteristicData> Characteristics { get; set; } = [];

    /// <summary>Types d'action. Vide dans les données de la version 25.5.</summary>
    [JsonPropertyName("actionTypes")]
    public List<ActionTypeData> ActionTypes { get; set; } = [];

    [JsonPropertyName("actions")]
    public List<ActionData> Actions { get; set; } = [];

    [JsonPropertyName("abilities")]
    public List<AbilityData> Abilities { get; set; } = [];
}

/// <summary>Modèle JSON d'un job.</summary>
public class JobData : IHasId
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; } = null;

    /// <summary>
    /// Chemin relatif de l'icône dans le répertoire d'uploads (ex : "jobs/guerrier.png").
    /// Null si aucune icône n'a été uploadée.
    /// </summary>
    [JsonPropertyName("iconUrl")]
    public string? IconUrl { get; set; } = null;

    /// <summary>Identifiant de la compétence d'arme du job, ou null.</summary>
    [JsonPropertyName("primaryWeaponId")]
    public string? PrimaryWeaponId { get; set; } = null;

    /// <summary>Job restreint, soumis à l'accord des officiers.</summary>
    [JsonPropertyName("isLimited")]
    public bool IsLimited { get; set; } = false;
}

/// <summary>Modèle JSON d'un trait.</summary>
public class TraitData : IHasId
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("requiredJobId")]
    public string? RequiredJobId { get; set; } = null;

    [JsonPropertyName("requiredJobIds")]
    public List<string>? RequiredJobIds { get; set; } = null;

    [JsonPropertyName("exclusiveGroup")]
    public string? ExclusiveGroup { get; set; } = null;

    /// <summary>Libellé de l'interrupteur d'un trait qui se déclare. Null = toujours actif.</summary>
    [JsonPropertyName("stance")]
    public string? Stance { get; set; } = null;

    [JsonPropertyName("effects")]
    public List<TraitEffectData> Effects { get; set; } = [];

    [JsonPropertyName("usageLimit")]
    public string? UsageLimit { get; set; } = null;
}

/// <summary>Modèle JSON d'un effet de trait.</summary>
public class TraitEffectData
{
    /// <summary>Type d'effet (ex : "BonusRerolls", "ForceRollMode"...).</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    /// <summary>Valeur numérique de l'effet. 0 par défaut.</summary>
    [JsonPropertyName("value")]
    public int Value { get; set; } = 0;

    /// <summary>Mode de jet imposé pour ForceRollMode (ex : "Avantage", "Desavantage").</summary>
    [JsonPropertyName("forcedMode")]
    public string? ForcedMode { get; set; } = null;

    /// <summary>Contexte conditionnel, au format de la version 25.5.</summary>
    [JsonPropertyName("context")]
    public string? Context { get; set; } = null;

    /// <summary>Jets visés. Null = tous.</summary>
    [JsonPropertyName("when")]
    public ActionDetailsData? When { get; set; } = null;

    /// <summary>Jets exclus parmi ceux que vise <see cref="When"/>.</summary>
    [JsonPropertyName("unless")]
    public ActionDetailsData? Unless { get; set; } = null;

    /// <summary>L'effet vaut quand la posture du trait est coupée, et seulement là.</summary>
    [JsonPropertyName("whenInactive")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WhenInactive { get; set; } = false;
}

/// <summary>Modèle JSON d'une caractéristique de jet (ex : « Type d'attaque »).</summary>
public class CharacteristicData : IHasId
{
    /// <summary>Identifiant, inchangé si la caractéristique est renommée.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Nom affiché.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Se choisit au début de l'event, pour tous ses jets (ex : « Milieu »).</summary>
    [JsonPropertyName("perEvent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PerEvent { get; set; } = false;

    /// <summary>Valeurs possibles.</summary>
    [JsonPropertyName("values")]
    public List<CharacteristicValueData> Values { get; set; } = [];
}

/// <summary>Modèle JSON d'une valeur de caractéristique (ex : « Mêlée »).</summary>
public class CharacteristicValueData
{
    /// <summary>Identifiant, inchangé si la valeur est renommée.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Nom affiché.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>Modèle JSON d'un type d'action (ex : « Attaque »).</summary>
public class ActionTypeData : IHasId
{
    /// <summary>Identifiant, inchangé si le type est renommé.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Nom affiché.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Caractéristiques qui décrivent ses jets.</summary>
    [JsonPropertyName("characteristics")]
    public List<ActionTypeCharacteristicData> Characteristics { get; set; } = [];

    /// <summary>Prérequis de toutes ses actions (ex : "Weapon").</summary>
    [JsonPropertyName("requirements")]
    public List<string> Requirements { get; set; } = [];
}

/// <summary>Modèle JSON d'une caractéristique utilisée par un type d'action.</summary>
public class ActionTypeCharacteristicData
{
    /// <summary>Identifiant de la caractéristique.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Valeur prise quand l'action n'en précise pas. Null = à demander.</summary>
    [JsonPropertyName("defaultValue")]
    public string? DefaultValue { get; set; } = null;
}

/// <summary>Modèle JSON des précisions d'une action, ou des critères d'un effet de trait.</summary>
public class ActionDetailsData
{
    /// <summary>Identifiant du type d'action.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; } = null;

    /// <summary>Identifiant de la valeur, par identifiant de caractéristique.</summary>
    [JsonPropertyName("values")]
    public Dictionary<string, string>? Values { get; set; } = null;

    /// <summary>
    /// Champs ajoutés par une version plus récente. Ignorer un critère inconnu élargirait l'effet :
    /// leur présence le rend illisible.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownFields { get; set; } = null;
}

/// <summary>Modèle JSON d'une compétence.</summary>
public class AbilityData : IHasId
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; } = null;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("requiredJobId")]
    public string? RequiredJobId { get; set; } = null;

    [JsonPropertyName("requiredJobIds")]
    public List<string>? RequiredJobIds { get; set; } = null;

    [JsonPropertyName("usageLimit")]
    public string? UsageLimit { get; set; } = null;

    [JsonPropertyName("startLevel")]
    public int StartLevel { get; set; } = 1;

    [JsonPropertyName("levels")]
    public List<AbilityLevelData> Levels { get; set; } = [];
}

/// <summary>Modèle JSON d'un niveau de compétence.</summary>
public class AbilityLevelData
{
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>Nouvelle limite d'usage à partir de ce niveau. Null = inchangée.</summary>
    [JsonPropertyName("usageLimit")]
    public string? UsageLimit { get; set; } = null;
}

/// <summary>Modèle JSON d'une action de jet prédéfinie.</summary>
public class ActionData : IHasId
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Contextes, au format de la version 25.5.</summary>
    [JsonPropertyName("contexts")]
    public List<string> Contexts { get; set; } = [];

    /// <summary>Précisions du jet. Null = action qui n'a que des contextes.</summary>
    [JsonPropertyName("details")]
    public ActionDetailsData? Details { get; set; } = null;

    [JsonPropertyName("requirements")]
    public List<string> Requirements { get; set; } = [];
}
