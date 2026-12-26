using System.Globalization;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>Sorte de ligne préparée pour l'export.</summary>
public enum PreparedLineKind
{
    /// <summary>Séparateur « — Lieu — », sans heure ni nom ni canal.</summary>
    PlaceChange,
    /// <summary>Parole : « **Nom** : texte ».</summary>
    Speech,
    /// <summary>Emote personnalisée : « **Nom** texte » (le texte commence par un espace).</summary>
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
/// Ligne préparée avant l'échappement propre à chaque format. Les retours à la ligne,
/// les alias et le préfixe des lignes « Vous… » sont déjà traités.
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

/// <summary>Export préparé, partagé par les trois formats.</summary>
/// <param name="Title">Titre après remplacement d'alias, à échapper et à utiliser pour le nom de fichier.</param>
/// <param name="Date">Date locale « dd/MM/yyyy HH:mm », null sans en-tête.</param>
/// <param name="Place">Lieu après remplacement d'alias, null s'il est vide ou sans en-tête.</param>
/// <param name="Participants">Noms affichés des lignes visibles, par ordre d'apparition, sans doublon.</param>
/// <param name="Lines">Lignes visibles préparées.</param>
public sealed record PreparedExport(
    string Title,
    string? Date,
    string? Place,
    IReadOnlyList<string> Participants,
    IReadOnlyList<PreparedLine> Lines);

/// <summary>
/// Prépare les exports depuis les seules lignes visibles : en-tête, classification,
/// alias et retours à la ligne. Le préfixe des lignes « Vous… » est testé sur le texte
/// d'origine ; les libellés de canaux sont injectés car le Domain ne connaît pas Strings.cs.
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

    /// <summary>Prépare l'export d'une scène nettoyée depuis ses lignes visibles.</summary>
    public PreparedExport Prepare(Scene scene, CleanedScene cleaned, ExportOptions options)
    {
        // Locuteurs, participants choisis et locuteurs visibles alimentent les alias.
        var known = new List<Speaker>();
        known.AddRange(scene.Speakers);
        known.AddRange(scene.SelectedParticipants);
        foreach (var l in cleaned.Lines)
        {
            if (l.Speaker is not null)
                known.Add(l.Speaker);
        }
        var replacer = new AliasReplacer(scene, known, options.IncludeWorld);

        // Le titre et le lieu subissent aussi le remplacement d'alias pour préserver
        // la confidentialité. Le titre remplacé sert au nom de fichier.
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

            // Participants : lignes visibles uniquement, dans l'ordre d'apparition.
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

            var resolved = LineTextPreparer.Resolve(
                scene, l.Channel, l.Speaker, l.Text, l.IsRoll, replacer, options.IncludeWorld);

            lines.Add(new PreparedLine(resolved.Kind, time, channelLabel, resolved.DisplayName, resolved.Text));
        }

        return new PreparedExport(title, date, place, participants, lines);
    }

    /// <summary>Nom affiché : alias s'il existe, sinon « Nom@Monde » si l'option le demande, sinon « Nom ».</summary>
    private static string? ResolveDisplayName(Scene scene, Speaker? speaker, bool includeWorld)
        => LineTextPreparer.ResolveDisplayName(scene, speaker, includeWorld);
}
