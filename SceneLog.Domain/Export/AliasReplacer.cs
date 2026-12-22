using System.Text.RegularExpressions;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Remplacement des noms réels par leurs alias dans les textes exportés (lot 7.1),
/// classe unique partagée par les trois formats, appliquée AVANT l'échappement.
/// Confidentialité : le nom complet de CHAQUE personne ayant un alias est remplacé
/// dans le texte de TOUTES les lignes (une emote peut citer quelqu'un d'autre), en UN
/// seul passage, noms les plus longs d'abord, sur des mots entiers. Un alias contenant
/// le nom d'un autre n'est pas remplacé à nouveau (passage unique).
/// Le pattern reconnaît « Nom » suivi ÉVENTUELLEMENT de « @ » + lettres, et la décision
/// se prend au remplacement : monde connu → la personne exacte (alias, ou nom selon
/// IncludeWorld) ; monde inconnu et au moins un alias pour ce nom → le tout, monde
/// compris, est remplacé par l'alias ; « Nom@ » sans monde derrière → traité comme
/// « Nom ». Homonymes : le locuteur de la ligne s'il en est un (son alias, ou SON NOM
/// GARDE s'il n'a pas d'alias — ne jamais lui attribuer l'alias d'un autre) ; sinon
/// l'alias de l'un d'eux plutôt que le vrai nom. Un prénom seul n'est jamais remplacé
/// (seul le nom complet matche).
/// </summary>
public sealed class AliasReplacer
{
    private sealed record Person(string Name, string? World, string? Alias)
    {
        public string Key => World is null ? Name : $"{Name}@{World}";
    }

    private readonly Regex? _regex;
    private readonly Dictionary<string, Person[]> _nameGroups = new(StringComparer.Ordinal);
    private readonly bool _includeWorld;

    /// <summary>Construit le remplaceur pour une scène.</summary>
    /// <param name="scene">Scène (alias).</param>
    /// <param name="knownSpeakers">Personnes connues de la scène (locuteurs, participants).</param>
    /// <param name="includeWorld">Conserver le monde pour les personnes sans alias.</param>
    public AliasReplacer(Scene scene, IEnumerable<Speaker> knownSpeakers, bool includeWorld)
    {
        _includeWorld = includeWorld;

        var persons = new Dictionary<string, Person>(StringComparer.Ordinal);
        foreach (var s in knownSpeakers)
        {
            if (!persons.ContainsKey(s.Key))
                persons[s.Key] = new Person(s.Name, s.World,
                    scene.Aliases.TryGetValue(s.Key, out var a) ? a : null);
        }
        foreach (var (key, alias) in scene.Aliases)
        {
            var (name, world) = ParseKey(key);
            var k = world is null ? name : $"{name}@{world}";
            persons[k] = persons.TryGetValue(k, out var p)
                ? p with { Alias = alias }
                : new Person(name, world, alias);
        }

        foreach (var group in persons.Values.GroupBy(p => p.Name, StringComparer.Ordinal))
        {
            var members = group.OrderBy(p => p.Key, StringComparer.Ordinal).ToArray();
            var hasAlias = members.Any(p => p.Alias is not null);
            var hasKnownWorld = members.Any(p => p.World is not null);
            // Le pattern existe si au moins un alias protège ce nom, ou si le monde
            // d'une personne connue doit être retiré (sans IncludeWorld).
            if (hasAlias || (!includeWorld && hasKnownWorld))
                _nameGroups[group.Key] = members;
        }

        var patterns = _nameGroups.Keys
            .OrderByDescending(n => n.Length)
            .Select(n => Regex.Escape(n) + @"(?:@[\p{L}\p{N}]*)?")
            .ToList();
        if (patterns.Count > 0)
        {
            // Mots entiers : pas de lettre/chiffre autour. Le « @monde » éventuel est
            // consommé par le pattern lui-même (gourmand), puis décidé au remplacement.
            var alternation = string.Join("|", patterns);
            _regex = new Regex(
                @"(?<![\p{L}\p{N}])(?:" + alternation + @")(?![\p{L}\p{N}])",
                RegexOptions.Compiled | RegexOptions.CultureInvariant);
        }
    }

    /// <summary>Remplace les noms réels par leurs alias dans un texte, en un seul passage.</summary>
    /// <param name="text">Texte à traiter.</param>
    /// <param name="lineSpeaker">Locuteur de la ligne (désambiguïsation des homonymes).</param>
    public string Apply(string text, Speaker? lineSpeaker)
    {
        if (_regex is null || string.IsNullOrEmpty(text))
            return text;
        return _regex.Replace(text, m => ReplaceMatch(m.Value, lineSpeaker));
    }

    private string ReplaceMatch(string matchValue, Speaker? lineSpeaker)
    {
        var at = matchValue.IndexOf('@');
        var name = at < 0 ? matchValue : matchValue[..at];
        var world = at < 0 ? null : matchValue[(at + 1)..];
        if (world is { Length: 0 })
            world = null; // « Nom@ » sans monde derrière : traité comme « Nom »

        if (!_nameGroups.TryGetValue(name, out var group))
            return matchValue;

        if (world is not null)
        {
            var exact = group.FirstOrDefault(p => p.World == world);
            if (exact is not null)
            {
                // Monde connu : la personne exacte — alias, ou nom selon IncludeWorld.
                if (exact.Alias is not null)
                    return exact.Alias;
                return _includeWorld ? matchValue : name;
            }
            // Monde inconnu : même choix que « Nom » seul ci-dessous — au moins un
            // alias pour ce nom remplace le tout, monde compris.
        }

        var chosen = ChoosePerson(group, lineSpeaker);
        return chosen?.Alias ?? matchValue;
    }

    private static Person? ChoosePerson(Person[] group, Speaker? lineSpeaker)
    {
        if (group.Length == 1)
            return group[0];

        if (lineSpeaker is not null)
        {
            var exact = group.FirstOrDefault(p => p.Key == lineSpeaker.Key);
            if (exact is not null)
                return exact; // son alias, ou null → SON NOM EST GARDE

            var speaker = new Speaker(lineSpeaker.Name, lineSpeaker.World);
            var matching = group.Where(p => speaker.Matches(new Speaker(p.Name, p.World))).ToArray();
            if (matching.Length == 1)
                return matching[0]; // idem : son alias, ou null → son nom est gardé
            if (matching.Length > 1)
                return null; // ambigu : ne pas attribuer l'alias d'un autre
        }

        // Le locuteur n'est aucun d'eux : l'alias de l'un d'eux plutôt que le vrai nom.
        return group.FirstOrDefault(p => p.Alias is not null);
    }

    private static (string Name, string? World) ParseKey(string key)
    {
        var at = key.IndexOf('@');
        return at < 0 ? (key, null) : (key[..at], key[(at + 1)..]);
    }
}
