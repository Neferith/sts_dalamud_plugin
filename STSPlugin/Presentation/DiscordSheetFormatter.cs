using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Export d'une fiche au format Discord.</summary>
public static class DiscordSheetFormatter
{
    /// <summary>Écrit la fiche au format Discord.</summary>
    /// <param name="character">Fiche à copier.</param>
    /// <param name="jobs">Jobs des règles.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <param name="abilities">Compétences des règles.</param>
    /// <returns>Le texte à coller dans Discord.</returns>
    public static string Format(
        Character character,
        JobRepository jobs,
        TraitRepository traits,
        AbilityRepository abilities)
    {
        var rank = Rank.Get(character.RankKey);
        var skills = CharacterSkills.For(character, jobs);
        var job = character.JobId != null ? jobs.GetById(character.JobId) : null;
        var sb = new StringBuilder();

        sb.AppendLine("```");
        sb.AppendLine($"{character.Race.Label()} - {job?.Name ?? "Sans classe"}");
        sb.AppendLine("```");
        sb.AppendLine();

        sb.AppendLine("```");
        sb.AppendLine($"**Rang :** {rank.Label}");
        sb.AppendLine($"**Réussite :** {rank.Palier}+");
        sb.AppendLine($"**Rerolls :** {rank.Rerolls}");
        sb.AppendLine($"**Réputation :** {Reputation.GetLabel(character.ReputationLevel)} ({(character.ReputationLevel >= 0 ? "+" : "")}{character.ReputationLevel})");
        sb.AppendLine();
        sb.AppendLine($"**Histoire :** {(string.IsNullOrWhiteSpace(character.Histoire) ? "..." : character.Histoire.Trim())}");
        sb.AppendLine("```");
        sb.AppendLine();

        var certByTrait = FirstByLink(character, c => c.LinkedOriginTraitId);
        var certByAbility = FirstByLink(character, c => c.LinkedAbilityId);

        sb.AppendLine("## Capacités :");
        if (character.EquippedAbilities.Count == 0) { sb.AppendLine("- Aucune"); }
        else
        {
            foreach (var eq in character.EquippedAbilities)
            {
                var ab = abilities.GetById(eq.AbilityId); if (ab is null) continue;
                sb.Append($"- **{ab.Name} Lv{eq.Level}**");
                if (skills.IsJobWeapon(eq.AbilityId))
                    sb.Append(" *(arme du job)*");
                else if (certByAbility.TryGetValue(eq.AbilityId, out var abCert) && abCert.FreePoints > 0)
                    sb.Append($" *(★ {abCert.Name} — {abCert.FreePoints} pt(s) gratuit(s))*");
                sb.AppendLine(" :");
                var limit = ab.LimitAt(eq.Level);
                if (limit != UsageLimit.None) sb.AppendLine($"> {UsageLimitLabel(limit)}");
                foreach (var ld in ab.Levels.Where(l => l.Level <= eq.Level).OrderBy(l => l.Level))
                {
                    if (string.IsNullOrWhiteSpace(ld.Description)) continue;
                    sb.AppendLine($"> Rang {ld.Level} : {ld.Description.Trim()}");
                }
            }
        }

        sb.AppendLine();
        AppendTraits(sb, "Passifs", character.GetPassives(traits), certByTrait, traits);
        sb.AppendLine();
        var knowledge = character.GetKnowledge(traits);
        sb.AppendLine("## Connaissances :");
        sb.AppendLine(knowledge.Count == 0 ? "- Aucune" : $"- {string.Join(", ", knowledge)}");
        sb.AppendLine();
        AppendTraits(sb, "Traits", character.EquippedTraitIds, certByTrait, traits);

        sb.AppendLine();
        var certifications = character.GetOtherCertifications(traits);
        sb.AppendLine("## Certifications :");
        if (certifications.Count == 0) { sb.AppendLine("- Aucune"); }
        else
        {
            foreach (var cert in certifications)
            {
                sb.AppendLine($"- **{cert.Name}**");
                if (cert.LinkedOriginTraitId != null) { var t = traits.GetById(cert.LinkedOriginTraitId); sb.AppendLine($"> Trait d'origine gratuit : {t?.Name ?? cert.LinkedOriginTraitId}"); }
                if (cert.LinkedAbilityId != null && cert.FreePoints > 0) { var a = abilities.GetById(cert.LinkedAbilityId); sb.AppendLine($"> {cert.FreePoints} pt(s) gratuit(s) sur : {a?.Name ?? cert.LinkedAbilityId}"); }
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Inventaire :");
        if (character.Inventory.Count == 0) { sb.AppendLine("- Aucun objet."); }
        else
        {
            var weapons = character.Inventory.Where(i => i.Category == ItemCategory.Weapon).OrderBy(i => i.SortIndex).ToList();
            var items = character.Inventory.Where(i => i.Category == ItemCategory.Item).OrderBy(i => i.SortIndex).ToList();
            if (weapons.Count > 0)
            {
                sb.AppendLine("**Armes :**");
                foreach (var w in weapons)
                {
                    var slots = new List<string>();
                    if (character.MainHandItemId == w.Id) slots.Add("main principale");
                    if (character.OffHandItemId == w.Id) slots.Add("main secondaire");
                    var equippedNote = slots.Count > 0 ? $" *(équipée — {string.Join(", ", slots)})*" : "";
                    var masteredNote = skills.IsUnmastered(w) ? " *(non maîtrisée — palier 8)*" : "";
                    var linkedAbility = w.LinkedAbilityId != null ? abilities.GetById(w.LinkedAbilityId) : null;
                    var linkedNote = linkedAbility != null ? $" — compétence : {linkedAbility.Name}" : "";
                    sb.AppendLine($"- **{w.Name}**{equippedNote}{masteredNote}{linkedNote}");
                    if (!string.IsNullOrWhiteSpace(w.Description)) sb.AppendLine($"> {w.Description.Trim()}");
                }
            }
            if (items.Count > 0)
            {
                if (weapons.Count > 0) sb.AppendLine();
                sb.AppendLine("**Objets :**");
                foreach (var item in items)
                {
                    sb.AppendLine($"- **{item.Name}**");
                    if (!string.IsNullOrWhiteSpace(item.Description)) sb.AppendLine($"> {item.Description.Trim()}");
                }
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static void AppendTraits(
        StringBuilder sb, string title, IReadOnlyList<string> traitIds,
        Dictionary<string, Certification> certByTrait, TraitRepository traits)
    {
        sb.AppendLine($"## {title} :");
        if (traitIds.Count == 0) sb.AppendLine("- Aucun");
        foreach (var traitId in traitIds)
        {
            var trait = traits.GetById(traitId);
            if (trait is null) { sb.AppendLine($"- **{traitId}**"); continue; }

            sb.Append($"- **{trait.Name}**");
            if (certByTrait.TryGetValue(traitId, out var certification))
                sb.Append($" *(★ {certification.Name} — gratuit)*");
            sb.AppendLine(" :");
            if (!string.IsNullOrWhiteSpace(trait.Description))
                sb.AppendLine($"> {trait.Description.Trim().ReplaceLineEndings("\n> ")}");
        }
    }

    // Rien n'interdit deux certifications sur le même élément : la première est affichée.
    private static Dictionary<string, Certification> FirstByLink(
        Character character, Func<Certification, string?> getLink)
        => character.Certifications
            .Where(certification => getLink(certification) is not null)
            .GroupBy(certification => getLink(certification)!)
            .ToDictionary(group => group.Key, group => group.First());

    private static string UsageLimitLabel(UsageLimit limit) => limit switch
    {
        UsageLimit.OncePerCombat => "⏱ 1× par combat",
        UsageLimit.TwicePerCombat => "⏱ 2× par combat",
        UsageLimit.OncePerEvent => "⏱ 1× par event",
        UsageLimit.TwicePerEvent => "⏱ 2× par event",
        UsageLimit.ThreeTimesPerEvent => "⏱ 3× par event",
        _ => "",
    };
}
