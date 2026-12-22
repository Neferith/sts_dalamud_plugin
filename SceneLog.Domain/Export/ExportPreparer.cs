using System.Globalization;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>Sorte de ligne préparée pour l'export (lot 7.1).</summary>
public enum PreparedLineKind
{
    /// <summary>Séparateur « — Lieu — », sans heure ni nom ni canal.</summary>
    PlaceChange,
    /// <summary>Parole : « **Nom** : texte ».</summary>
    Speech,
    /// <summary>Emote personnalisée : « **Nom** texte » (le texte commence par une espace).</summary>
    Emote,
    /// <summary>Emote standard : texte en italique, le nom est dans le texte ou plié via « Nom — ».</summary>
    StandardEmote,
    /// <summary>Jet STS : citation avec le nom (« &gt; **Nom** — [STS] … »).</summary>
    Roll,
    /// <summary>Jet /random : citation simple (« &gt; texte »).</summary>
    Random,
    /// <summary>Texte seul, sans locuteur.</summary>
    Plain,
}

/// <summary>
/// Ligne préparée, AVANT l'échappement propre à chaque format (lot 7.1).
/// Le texte a déjà subi : retours à la ligne → espaces, préfixe « DisplayName — »
/// des lignes « Vous… » (testé sur le texte d'origine), remplacement des alias.
/// </summary>
/// <param name="Kind">Sorte de ligne.</param>
/// <param name="Time">Heure locale « HH:mm » (style Journal), null sinon — jamais pour PlaceChange.</param>
/// <param name="ChannelLabel">Libellé court du canal (style Journal, ni Say ni Emote ni PlaceChange), null sinon.</param>
/// <param name="DisplayName">Nom affiché (alias compris), null = pas de nom séparé.</param>
/// <param name="Text">Texte prêt à échapper.</param>
public sealed record PreparedLine(
    PreparedLineKind Kind,
    string? Time,
    string? ChannelLabel,
    string? DisplayName,
    string Text);

/// <summary>Export préparé, partagé par les trois formats (lot 7.1).</summary>
/// <param name="Title">Titre APRÈS remplacement d'alias (à échapper par le format) — réutilisé pour le nom de fichier au lot 7.2.</param>
/// <param name="Date">Date locale « dd/MM/yyyy HH:mm », null sans en-tête.</param>
/// <param name="Place">Lieu après remplacement d'alias, null s'il est vide ou sans en-tête.</param>
/// <param name="Participants">Noms affichés des lignes VISIBLES, ordre d'apparition, sans doublon.</param>
/// <param name="Lines">Lignes visibles préparées.</param>
public sealed record PreparedExport(
    string Title,
    string? Date,
    string? Place,
    IReadOnlyList<string> Participants,
    IReadOnlyList<PreparedLine> Lines);

/// <summary>
/// Préparation partagée des exports (lot 7.1) : en-tête depuis les lignes VISIBLES
/// (jamais Scene.Speakers — une personne masquée n'y apparaît pas), classement des
/// lignes, préfixe « DisplayName — » des lignes « Vous… » (testé sur le texte
/// d'ORIGINE, avant l'alias), remplacement des alias via <see cref="AliasReplacer"/>,
/// retours à la ligne convertis en espaces. Le Domain ne connaît pas Strings.cs :
/// les libellés de canaux sont passés au constructeur.
/// </summary>
public sealed class ExportPreparer
{
    private readonly TimeZoneInfo _timeZone;
    private readonly IReadOnlyDictionary<SceneChannel, string> _channelLabels;

    /// <summary>Initialise le préparateur.</summary>
    /// <param name="timeZone">Fuseau pour les dates et heures locales (injecté pour les tests).</param>
    /// <param name="channelLabels">Libellés courts des canaux, propres à l'export.</param>
    public ExportPreparer(TimeZoneInfo timeZone, IReadOnlyDictionary<SceneChannel, string> channelLabels)
    {
        _timeZone = timeZone;
        _channelLabels = channelLabels;
    }

    /// <summary>Prépare l'export d'une scène nettoyée. Seules les lignes visibles sont lues.</summary>
    public PreparedExport Prepare(Scene scene, CleanedScene cleaned, ExportOptions options)
    {
        // Personnes connues pour le remplacement d'alias : locuteurs de la scène,
        // participants choisis, locuteurs des lignes visibles.
        var known = new List<Speaker>();
        known.AddRange(scene.Speakers);
        known.AddRange(scene.SelectedParticipants);
        foreach (var l in cleaned.Lines)
        {
            if (l.Speaker is not null)
                known.Add(l.Speaker);
        }
        var replacer = new AliasReplacer(scene, known, options.IncludeWorld);

        // Titre et lieu : remplacement d'alias AUSSI (confidentialité). Le titre
        // remplacé est exposé (PreparedExport.Title) pour que le lot 7.2 l'utilise
        // dans le nom de fichier.
        var title = replacer.Apply(scene.Title, null);

        string? date = null;
        string? place = null;
        var participants = new List<string>();
        if (options.IncludeHeader)
        {
            var local = TimeZoneInfo.ConvertTime(scene.StartedAt, _timeZone);
            date = local.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            place = string.IsNullOrWhiteSpace(scene.Place)
                ? null
                : replacer.Apply(scene.Place, null);

            // Participants : lignes VISIBLES uniquement, noms affichés, ordre d'apparition.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in cleaned.Lines)
            {
                var name = ResolveDisplayName(scene, l.Speaker, options.IncludeWorld);
                if (name is not null && seen.Add(name))
                    participants.Add(name);
            }
        }

        var journal = options.Style == ExportStyle.Journal;
        var lines = new List<PreparedLine>();
        foreach (var l in cleaned.Lines)
        {
            if (l.Channel == SceneChannel.PlaceChange)
            {
                // Séparateur « — Lieu — » : sans heure, ni nom, ni canal, même en Journal.
                lines.Add(new PreparedLine(PreparedLineKind.PlaceChange, null, null, null, l.Text));
                continue;
            }

            var time = journal
                ? TimeZoneInfo.ConvertTime(l.At, _timeZone).ToString("HH:mm", CultureInfo.InvariantCulture)
                : null;
            var channelLabel = journal
                && l.Channel is not SceneChannel.Say and not SceneChannel.Emote
                && _channelLabels.TryGetValue(l.Channel, out var label)
                ? label
                : null;

            var kind = Classify(l);
            var text = l.Text.Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
            string? displayName;

            if (kind is PreparedLineKind.StandardEmote or PreparedLineKind.Random)
            {
                // Le nom est dans le texte, ou plié via « DisplayName — » si le texte
                // ne contient pas le nom du locuteur. ORDRE : tester la présence du nom
                // sur le texte D'ORIGINE, remplacer les alias dans le texte, PUIS
                // ajouter le préfixe (un alias contenant le nom d'un autre ne doit pas
                // être remplacé à nouveau). Rien à préfixer si Speaker est null.
                displayName = null;
                var needsPrefix = l.Speaker is not null
                    && !text.Contains(l.Speaker.Name, StringComparison.Ordinal);
                text = replacer.Apply(text, l.Speaker);
                if (needsPrefix)
                {
                    text = $"{ResolveDisplayName(scene, l.Speaker, options.IncludeWorld)} — {text}";
                }
            }
            else
            {
                displayName = ResolveDisplayName(scene, l.Speaker, options.IncludeWorld);
                text = replacer.Apply(text, l.Speaker);
            }

            lines.Add(new PreparedLine(kind, time, channelLabel, displayName, text));
        }

        return new PreparedExport(title, date, place, participants, lines);
    }

    private static PreparedLineKind Classify(SceneLine l)
    {
        if (l.IsRoll)
        {
            if (l.Channel == SceneChannel.Random)
                return PreparedLineKind.Random;
            // Jet sans locuteur : citation simple, pas de nom vide.
            return l.Speaker is null ? PreparedLineKind.Random : PreparedLineKind.Roll;
        }
        if (l.Channel == SceneChannel.StandardEmote)
            return PreparedLineKind.StandardEmote;
        if (l.Speaker is null)
            return PreparedLineKind.Plain;
        if (l.Channel == SceneChannel.Emote)
            return PreparedLineKind.Emote;
        return PreparedLineKind.Speech;
    }

    /// <summary>Nom affiché : alias s'il existe, sinon « Nom@Monde » si l'option le demande, sinon « Nom ».</summary>
    private static string? ResolveDisplayName(Scene scene, Speaker? speaker, bool includeWorld)
    {
        if (speaker is null)
            return null;
        if (scene.Aliases.TryGetValue(speaker.Key, out var alias))
            return alias;
        if (includeWorld && speaker.World is not null)
            return $"{speaker.Name}@{speaker.World}";
        return speaker.Name;
    }
}
