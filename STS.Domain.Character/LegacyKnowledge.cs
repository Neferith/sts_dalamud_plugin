using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain.Character;

/// <summary>
/// Convertit les fiches de la version 25.5 : ses quatre traits de connaissance deviennent des sujets certifiés.
/// Ce format est figé : un nouveau sujet n'a rien à ajouter ici.
/// </summary>
public static class LegacyKnowledge
{
    private const string NewActionId = "connaissance";

    // L'ancien trait et l'ancienne action portent le même identifiant.
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<(string TraitId, string Name)>> TopicsByTrait =
        new Dictionary<string, IReadOnlyList<(string, string)>>
        {
            ["connaissance_vie"] =
            [
                ("savoir_medecine", "Médecine"), ("savoir_biologie", "Biologie"), ("savoir_poisons", "Poisons"),
                ("savoir_faune", "Faune"), ("savoir_flore", "Flore"),
            ],
            ["connaissance_technologie"] =
            [
                ("savoir_machines", "Utilisation de machines"), ("savoir_reparations", "Réparations"),
                ("savoir_modifications", "Modifications"), ("savoir_crochetage", "Crochetage"),
                ("savoir_piratage_magitek", "Piratage magitek"),
            ],
            ["connaissance_monde"] =
            [
                ("savoir_traditions", "Traditions & Légendes"), ("savoir_administration", "Administration"),
                ("savoir_geographie", "Géographie"), ("savoir_criminalite", "Criminalité"), ("savoir_politique", "Politique"),
            ],
            ["connaissance_arcane"] =
            [
                ("savoir_etherologie", "Éthérologie"), ("savoir_histoire", "Histoire"),
                ("savoir_ecoles_de_magie", "Écoles de magie"),
            ],
        };

    /// <summary>Cherche ce qu'il y a à convertir, sans rien changer.</summary>
    /// <param name="character">Fiche.</param>
    /// <returns>Les noms des sujets à ajouter, ou null si la fiche est déjà au nouveau format.</returns>
    public static IReadOnlyList<string>? Preview(Character character)
        => NeedsConversion(character) ? MissingTopics(character).Select(topic => topic.Name).ToList() : null;

    /// <summary>Convertit une fiche. Relancer la conversion ne change rien.</summary>
    /// <param name="character">Fiche à convertir, changée sur place.</param>
    /// <returns>Les noms des sujets ajoutés, ou null si la fiche est déjà au nouveau format.</returns>
    public static IReadOnlyList<string>? Convert(Character character)
    {
        if (!NeedsConversion(character)) return null;

        var topics = MissingTopics(character);
        character.Certifications.AddRange(
            topics.Select(topic => new Certification { Name = topic.Name, LinkedOriginTraitId = topic.TraitId }));
        character.EquippedTraitIds.RemoveAll(TopicsByTrait.ContainsKey);
        // Les anciens raccourcis restent : la 25.5 s'en sert encore, et ceux qu'une version ne connaît pas sont ignorés.
        if (NeedsShortcut(character))
            character.QuickbarActionIds.Insert(
                character.QuickbarActionIds.FindIndex(TopicsByTrait.ContainsKey), NewActionId);

        return topics.Select(topic => topic.Name).ToList();
    }

    private static bool NeedsConversion(Character character)
        => character.EquippedTraitIds.Any(TopicsByTrait.ContainsKey) || NeedsShortcut(character);

    private static bool NeedsShortcut(Character character)
        => character.QuickbarActionIds.Any(TopicsByTrait.ContainsKey)
        && !character.QuickbarActionIds.Contains(NewActionId);

    private static List<(string TraitId, string Name)> MissingTopics(Character character)
        => character.EquippedTraitIds
            .Where(TopicsByTrait.ContainsKey)
            .SelectMany(traitId => TopicsByTrait[traitId])
            .Where(topic => !character.HasCertificationForOriginTrait(topic.TraitId))
            .ToList();
}
