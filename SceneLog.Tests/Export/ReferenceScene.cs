using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Tests.Export;

/// <summary>
/// Scène de référence partagée par les tests de comparaison avec les fichiers de
/// référence (lot 7.1). Noms inventés uniquement.
/// </summary>
internal static class ReferenceScene
{
    public static readonly TimeZoneInfo Tz = TimeZoneInfo.Utc;
    public static readonly Speaker Aria = new("Aria Volte", "Ragnarok");
    public static readonly Speaker Bram = new("Bram Keld", "Lich");

    public static readonly IReadOnlyDictionary<SceneChannel, string> Labels =
        new Dictionary<SceneChannel, string>
        {
            [SceneChannel.Say] = "Dire",
            [SceneChannel.Emote] = "Emote",
            [SceneChannel.StandardEmote] = "Emote std",
            [SceneChannel.Party] = "Équipe",
            [SceneChannel.Random] = "Dé",
        };

    private static DateTimeOffset At(int hour, int minute) => new(2026, 12, 21, hour, minute, 0, TimeSpan.Zero);

    public static Scene Scene() => new()
    {
        Id = new Guid("11111111-1111-1111-1111-111111111111"),
        SchemaVersion = 1,
        Title = "Soirée au cantinier",
        Place = "Cantinier",
        StartedAt = At(20, 43),
        Status = SceneStatus.Finished,
        EntryCount = 8,
        Aliases = { [Aria.Key] = "Aria" },
    };

    public static CleanedScene Cleaned()
    {
        var lines = new[]
        {
            new SceneLine([1], At(20, 44), SceneChannel.Say, Aria, "Aria", "Bonsoir tout le monde !", false),
            new SceneLine([2], At(20, 45), SceneChannel.Emote, Aria, "Aria", " pose son arme.", false),
            new SceneLine([3], At(20, 46), SceneChannel.StandardEmote, Bram, "Bram Keld", "Vous affichez un sourire vicieux.", false),
            new SceneLine([4], At(20, 47), SceneChannel.Say, Bram, "Bram Keld", "Merci Aria Volte@Ragnarok !", false),
            new SceneLine([5], At(20, 48), SceneChannel.Random, Aria, "Aria", "Vous jetez les dés et obtenez 832!", true),
            new SceneLine([6], At(20, 49), SceneChannel.Say, Aria, "Aria", "[STS] Aria Volte lance 1d20 : 15", true),
            new SceneLine([7], At(20, 49), SceneChannel.PlaceChange, null, "", "Taverne", false),
            new SceneLine([8], At(20, 50), SceneChannel.Say, null, "", "Une voix mystérieuse résonne.", false),
        };
        return new CleanedScene(lines, []);
    }

    public static string ReadReference(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Export", "References", fileName);
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }
}
