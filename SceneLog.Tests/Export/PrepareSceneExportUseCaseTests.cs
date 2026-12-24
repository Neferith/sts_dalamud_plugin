using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>Tests du use case de préparation d'export (lot 7.2).</summary>
public sealed class PrepareSceneExportUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 43, 0, TimeSpan.Zero);
    private static readonly Speaker Aria = new("Aria Volte", "Ragnarok");
    private static readonly Speaker Bram = new("Bram Keld", "Lich");

    private static readonly IReadOnlyDictionary<SceneChannel, string> Labels =
        new Dictionary<SceneChannel, string>
        {
            [SceneChannel.Say] = "Dire",
            [SceneChannel.Emote] = "Emote",
            [SceneChannel.StandardEmote] = "Emote std",
            [SceneChannel.Random] = "Dé",
        };

    /// <summary>Lecteur factice : retourne un résultat configuré.</summary>
    private sealed class FakeReader(SceneReadResult result) : ISceneReader
    {
        public Task<SceneReadResult> ReadAsync(Guid sceneId, long offset)
            => Task.FromResult(result);
    }

    private static SceneEntry E(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say)
        => new(id, T0.AddMinutes(id), channel, null, speaker, text);

    private static Scene Scene(string title = "Soirée") => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        Place = "Cantinier",
        StartedAt = T0,
        Status = SceneStatus.Finished,
    };

    private static PrepareSceneExportUseCase UseCase(SceneReadResult read)
        => new(new FakeReader(read), TimeZoneInfo.Utc, Labels);

    private static SceneReadResult Read(Scene? scene, IReadOnlyList<SceneEntry> disk,
        IReadOnlyList<SceneEntry>? pending = null)
        => new(scene, new SceneEntriesPage(disk, 0, 0), pending ?? []);

    private static readonly ExportOptions Options =
        new(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false);

    [Fact]
    public async Task SceneSupprimee_RetourneNull()
    {
        var useCase = UseCase(Read(null, []));

        var result = await useCase.ExecuteAsync(Guid.NewGuid(), ExportFormat.Markdown, Options);

        result.Should().BeNull();
    }

    [Fact]
    public async Task NomFichier_TitreApresRemplacementDAlias()
    {
        var scene = Scene("Soirée avec Aria Volte");
        scene.Aliases[Aria.Key] = "Aria";
        var useCase = UseCase(Read(scene, [E(1, "Bonjour.", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Markdown, Options);

        result.Should().NotBeNull();
        result!.FileName.Should().Be("2026-12-21 - Soirée avec Aria.md");
        result.FileName.Should().NotContain("Aria Volte");
    }

    [Fact]
    public async Task EntreesFusionnees_DisquePlusFile_DedupliqueesParId()
    {
        var scene = Scene();
        // L'entrée 2 est écrite sur disque mais pas encore acquittée : elle est
        // aussi dans la file. La fusion ne doit pas la dupliquer.
        var useCase = UseCase(Read(scene,
            disk: [E(1, "un", Aria), E(2, "deux", Aria)],
            pending: [E(2, "deux", Aria), E(3, "trois", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Markdown, Options);

        result!.Text.Should().Contain("un").And.Contain("deux").And.Contain("trois");
        result.Text.Split("deux").Length.Should().Be(2); // une seule occurrence
    }

    [Fact]
    public async Task Discord_RetourneDesBlocsDe1900Max()
    {
        var scene = Scene();
        var entries = Enumerable.Range(1, 100)
            .Select(i => E(i, $"ligne {i} " + new string('x', 50), Aria))
            .ToList();
        var useCase = UseCase(Read(scene, entries));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Discord, Options);

        result!.DiscordBlocks.Should().HaveCountGreaterThan(1);
        result.DiscordBlocks.Should().OnlyContain(b => b.Length <= 1900);
        result.FileName.Should().EndWith(".txt");
    }

    [Fact]
    public async Task Html_ApercuMisEnFormeConstruitDepuisLePrepared()
    {
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Aria";
        var useCase = UseCase(Read(scene, [E(1, "Bonjour.", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Html, Options);

        result!.Text.Should().StartWith("<!DOCTYPE html>");
        result.FileName.Should().EndWith(".html");
        // PreparedExport exposé + aperçu construit DEPUIS lui (plus de Markdown généré).
        result.Prepared.Should().NotBeNull();
        result.HtmlPreview.Should().NotBeNull();
        result.HtmlPreview!.Elements.Should().Contain(e => e.Text == "Aria : Bonjour.");
        result.HtmlPreview.Elements.Should().OnlyContain(e => !e.Text.Contains("**"));
    }

    [Fact]
    public async Task Markdown_PasDApercuHtml_PreparedExpose()
    {
        var scene = Scene();
        var useCase = UseCase(Read(scene, [E(1, "Bonjour.", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Markdown, Options);

        result!.HtmlPreview.Should().BeNull();
        result.Prepared.Should().NotBeNull();
        result.DiscordBlocks.Should().BeEmpty();
    }

    [Fact]
    public async Task AucuneLigneVisible_HasVisibleLinesFalse()
    {
        var scene = Scene();
        scene.ExcludedSpeakers.Add(Aria.Key);
        var useCase = UseCase(Read(scene, [E(1, "Bonjour.", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Markdown, Options);

        result!.HasVisibleLines.Should().BeFalse();
    }

    [Fact]
    public async Task LignesVisibles_HasVisibleLinesTrue()
    {
        var scene = Scene();
        var useCase = UseCase(Read(scene, [E(1, "Bonjour.", Aria)]));

        var result = await useCase.ExecuteAsync(scene.Id, ExportFormat.Markdown, Options);

        result!.HasVisibleLines.Should().BeTrue();
    }
}

/// <summary>Tests du garde « seul le dernier résultat » (lot 7.2).</summary>
public sealed class LatestResultTests
{
    [Fact]
    public void SeulLeDernierResultatEstApplique()
    {
        var gate = new LatestResult<string>();
        var v1 = gate.Begin();
        var v2 = gate.Begin();

        gate.TryApply(v1, "ancien").Should().BeFalse();
        gate.Current.Should().BeNull();
        gate.TryApply(v2, "récent").Should().BeTrue();
        gate.Current.Should().Be("récent");
    }

    [Fact]
    public void OptionsChangeesPendantLaGeneration_AncienResultatJete()
    {
        var gate = new LatestResult<string>();
        var v1 = gate.Begin();          // génération lancée avec l'option A
        var v2 = gate.Begin();          // l'utilisateur change l'option → nouvelle génération
        gate.TryApply(v2, "option B").Should().BeTrue();
        // Le résultat de la génération A arrive en retard : jeté.
        gate.TryApply(v1, "option A").Should().BeFalse();
        gate.Current.Should().Be("option B");
    }
}
