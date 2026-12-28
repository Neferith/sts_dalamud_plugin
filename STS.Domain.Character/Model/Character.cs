using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Sts.Domain;

namespace Sts.Domain.Character;

/// <summary>Représente un personnage joueur.</summary>
public class Character : IJsonOnSerializing
{
    /// <summary>Format écrit par cette version. À augmenter quand un champ s'ajoute : voir <see cref="CharacterMerge"/>.</summary>
    public const int CurrentFormat = 26;

    /// <summary>
    /// Format de la version qui a écrit la fiche, posé à chaque écriture. Null pour une fiche écrite par la 25.5.
    /// </summary>
    [JsonPropertyName("format")]
    public int? Format { get; set; } = null;

    void IJsonOnSerializing.OnSerializing() => Format = CurrentFormat;

    /// <summary>Identifiant unique du personnage.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>URL relative de l'image du personnage. Null si aucune image uploadée.</summary>
    public string? ImageUrl { get; set; } = null;

    /// <summary>Nom du personnage.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Rang STS actuel.</summary>
    public RankKey RankKey { get; set; } = RankKey.Novice;

    /// <summary>Identifiant du job actif. Null si aucun job sélectionné.</summary>
    public string? JobId { get; set; } = null;

    /// <summary>Race du personnage.</summary>
    public CharacterRace Race { get; set; } = CharacterRace.Hyur;

    /// <summary>Texte libre — résumé de l'histoire du personnage.</summary>
    public string Histoire { get; set; } = string.Empty;

    /// <summary>Niveau de réputation, borné entre -5 et 10.</summary>
    public int ReputationLevel { get; set; } = 0;

    /// <summary>Plus grand nombre d'avoirs de compagnie.</summary>
    public const int MaxCompanyCredits = 999;

    /// <summary>
    /// Avoirs de compagnie, tels qu'enregistrés. Null s'ils n'ont jamais été saisis. Pour l'affichage, lire <see cref="Credits"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CompanyCredits { get; set; } = null;

    /// <summary>Avoirs de compagnie, 0 s'ils n'ont jamais été saisis.</summary>
    [JsonIgnore]
    public int Credits
    {
        get => CompanyCredits ?? 0;
        set => CompanyCredits = Math.Clamp(value, 0, MaxCompanyCredits);
    }

    /// <summary>
    /// Identifiant de l'utilisateur propriétaire de ce personnage.
    /// Null pour les personnages créés localement dans le plugin (rétrocompatibilité).
    /// </summary>
    public Guid? UserId { get; set; } = null;

    /// <summary>Trait d'origine équipé. Gratuit si une certification le débloque.</summary>
    public string? OriginTraitId { get; set; } = null;

    /// <summary>Traits équipés (hors trait d'origine). Max = Rank.Traits.</summary>
    public List<string> EquippedTraitIds { get; set; } = [];

    /// <summary>Actions personnalisées du joueur.</summary>
    public List<RollAction> CustomActions { get; set; } = [];

    /// <summary>Ids des actions visibles dans la quickbar. Vide = toutes.</summary>
    public List<string> QuickbarActionIds { get; set; } = [];

    /// <summary>Points de compétence accordés par le MJ.</summary>
    public int SkillPoints { get; set; } = 0;

    /// <summary>Compétences apprises.</summary>
    public List<EquippedAbility> EquippedAbilities { get; set; } = [];

    /// <summary>Certifications accordées par un officier.</summary>
    public List<Certification> Certifications { get; set; } = [];

    /// <summary>Inventaire du personnage (armes et objets divers).</summary>
    public List<CharacterItem> Inventory { get; set; } = [];

    /// <summary>Id de l'arme équipée en main principale. Null si vide.</summary>
    public string? MainHandItemId { get; set; } = null;

    /// <summary>Id de l'arme équipée en main secondaire. Null si vide.</summary>
    public string? OffHandItemId { get; set; } = null;

    // ── Helpers inventaire ────────────────────────────────────────────────────

    /// <summary>Retourne les armes actuellement équipées.</summary>
    public IEnumerable<CharacterItem> EquippedWeapons
        => Inventory.Where(i => i.Category == ItemCategory.Weapon && i.IsEquipped);

    // ── Helpers traits ────────────────────────────────────────────────────────

    /// <summary>Nombre de slots de traits disponibles selon le rang.</summary>
    public int TraitSlots => Rank.Get(RankKey).Traits;

    /// <summary>Nombre de slots de traits libres.</summary>
    public int FreeTraitSlots => TraitSlots - EquippedTraitIds.Count;

    /// <summary>Indique si le personnage possède le trait donné (équipé ou origine).</summary>
    /// <param name="traitId">Identifiant du trait.</param>
    public bool HasTrait(string traitId)
        => EquippedTraitIds.Contains(traitId) || OriginTraitId == traitId;

    /// <summary>
    /// Indique si le trait d'origine peut être équipé gratuitement
    /// grâce à une certification.
    /// </summary>
    /// <param name="traitId">Identifiant du trait d'origine.</param>
    public bool HasCertificationForOriginTrait(string traitId)
        => Certifications.Any(c => c.LinkedOriginTraitId == traitId);

    /// <summary>
    /// Donne les passifs actifs : le trait d'origine choisi, puis tous ceux que débloquent les certifications.
    /// </summary>
    /// <returns>Identifiants des traits, sans doublon.</returns>
    public IReadOnlyList<string> GetPassiveTraitIds()
        => Certifications
            .Select(c => c.LinkedOriginTraitId)
            .Prepend(OriginTraitId)
            .OfType<string>()
            .Distinct()
            .ToList();

    /// <summary>Indique si un trait d'origine peut être choisi : aucun ne l'est, ou une certification donne déjà ce choix.</summary>
    /// <returns>Vrai si le choix est libre.</returns>
    public bool CanChooseOriginTrait()
        => OriginTraitId is null || HasCertificationForOriginTrait(OriginTraitId);

    // ── Helpers compétences ───────────────────────────────────────────────────

    /// <summary>Niveau atteint pour une compétence, ou 0 si non apprise.</summary>
    /// <param name="abilityId">Identifiant de la compétence.</param>
    public int GetAbilityLevel(string abilityId)
        => EquippedAbilities.FirstOrDefault(a => a.AbilityId == abilityId)?.Level ?? 0;
}
