using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Nettoyage pur d'une scène, sans modifier la scène ni les entrées. Applique les choix
/// manuels et masquages, puis les changements de lieu et enfin le recollage, qu'un
/// changement de lieu interrompt.
/// </summary>
public static class SceneCleaner
{
    /// <summary>Calcule la vue nettoyée d'une scène.</summary>
    /// <returns>Lignes visibles et entrées masquées.</returns>
    public static CleanedScene Clean(Scene scene, IReadOnlyList<SceneEntry> entries)
    {
        var work = entries.Select(e => new CleaningEntry(e, RollDetector.IsRoll(e))).ToList();

        new ManualOverrideStep().Apply(scene, work);
        new ExcludedSpeakersStep().Apply(scene, work);
        new ExcludedChannelsStep().Apply(scene, work);
        new RollsStep().Apply(scene, work);
        new HrpStep().Apply(scene, work);
        new PlaceChangeStep().Apply(scene, work);

        var visible = work.Where(e => !e.IsHidden).ToList();

        // Tout changement de lieu (visible ou masqué) interrompt un recollage.
        var placeChangeIds = work
            .Where(e => e.Entry.Channel == SceneChannel.PlaceChange)
            .Select(e => e.Entry.Id)
            .ToList();

        var groups = new RejoinStep().Apply(scene, visible, placeChangeIds);

        var lines = groups
            .Select(g => new SceneLine(
                SourceIds: g.Parts.Select(p => p.Entry.Id).ToList(),
                At: g.Parts[0].Entry.At,
                Channel: g.Parts[0].Entry.Channel,
                Speaker: g.Parts[0].Entry.Speaker,
                DisplayName: DisplayNameResolver.Resolve(scene, g.Parts[0].Entry.Speaker),
                Text: g.Text,
                IsRoll: g.Parts[0].IsRoll,
                IsShortened: g.Parts.Any(p => p.Removals.Count > 0)))
            .OrderBy(l => l.SourceIds[0])
            .ToList();

        var hidden = work
            .Where(e => e.IsHidden)
            .Select(e => new HiddenEntry(e.Entry.Id, e.Reason!.Value))
            .OrderBy(h => h.Id)
            .ToList();

        return new CleanedScene(lines, hidden);
    }
}
