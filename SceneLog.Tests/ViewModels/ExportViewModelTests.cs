using FluentAssertions;
using SceneLog.Domain.Export;
using SceneLog.Resources;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Tests d'ExportViewModel : une scène par instance, rien ne démarre avant Start,
/// seul le dernier résultat est gardé, Dispose ignore les arrivées tardives,
/// état calculé (Title, CanExport, CanCopyBlock, FirstUncopiedBlock, message),
/// aperçu Markdown découpé seulement en Markdown, options conservées via la session.
/// </summary>
public sealed class ExportViewModelTests
{
    // ---------------------------------------------------------------- Montage

    private sealed class Fixture
    {
        public FakePrepareSceneExport Prepare { get; } = new();
        public FakeMainThread MainThread { get; } = new();
        public FakeSceneLogLogger Logger { get; } = new();
        public FakeExportWriter Writer { get; } = new();
        public FakeExportFiles Files { get; } = new();
        public SceneSettings Settings { get; } = new();
        public FakeSettingsStore SettingsStore { get; }
        public ExportSession Session { get; }

        public Fixture()
        {
            SettingsStore = new FakeSettingsStore(Settings);
            Session = new ExportSession(Writer, Files, SettingsStore, MainThread, Logger);
        }

        public ExportViewModel CreateVm(string title = "Scène test")
            => new(Guid.NewGuid(), title, Prepare, Session, MainThread, Logger);

        public async Task PumpOneAsync()
        {
            await MainThread.WaitForPostsAsync(1);
            MainThread.Pump();
        }

        public static PreparedSceneExport Result(
            string text = "texte exporté",
            bool hasVisibleLines = true,
            IReadOnlyList<string>? blocks = null,
            string title = "Titre préparé")
            => new(text, "fichier.html", blocks ?? (IReadOnlyList<string>)[], hasVisibleLines, title, null);
    }

    private readonly Fixture _f = new();

    // ---------------------------------------------------------------- Démarrage

    [Fact]
    public void RienNeDemarreAvantStart()
    {
        var vm = _f.CreateVm();

        vm.IsGenerating.Should().BeFalse();
        vm.Result.Should().BeNull();
        vm.Title.Should().Be("Scène test");
        _f.Prepare.Calls.Should().Be(0, "le constructeur ne lance rien");
    }

    [Fact]
    public async Task Start_LanceLaGeneration()
    {
        var vm = _f.CreateVm();
        vm.Start();

        await _f.Prepare.WaitForCallsAsync(1);
        vm.IsGenerating.Should().BeTrue();
        _f.Prepare.Requests[0].Format.Should().Be(ExportFormat.Html, "défaut de la session");

        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        vm.IsGenerating.Should().BeFalse();
        vm.Result.Should().NotBeNull();
        vm.Title.Should().Be("Titre préparé", "le titre préparé (alias remplacés) prime");
    }

    // ---------------------------------------------------------------- Périmé

    [Fact]
    public async Task ChangementOptionPendantGeneration_SeulDernierResultatGarde()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        vm.ChangeFormat(ExportFormat.Discord);
        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Requests[1].Format.Should().Be(ExportFormat.Discord);

        // Le résultat de la SECONDE génération arrive en premier.
        var recent = Fixture.Result(text: "récent");
        _f.Prepare.Complete(1, recent);
        await _f.PumpOneAsync();
        vm.Result.Should().BeSameAs(recent);

        // Le résultat de la première génération arrive en retard : jeté.
        _f.Prepare.Complete(0, Fixture.Result(text: "périmé"));
        await _f.PumpOneAsync();
        vm.Result.Should().BeSameAs(recent);
    }

    [Fact]
    public async Task ChoixIdentique_NeRelanceRien()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        vm.ChangeFormat(ExportFormat.Html); // déjà le format courant
        vm.ChangeStyle(ExportStyle.Narrative);
        vm.SetIncludeHeader(true);
        vm.SetIncludeWorld(false);

        _f.Prepare.Calls.Should().Be(1, "un choix identique ne relance aucune génération");
    }

    // ---------------------------------------------------------------- Dispose

    [Fact]
    public async Task ResultatArriveApresDispose_Ignore()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        vm.Dispose();
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        vm.Result.Should().BeNull("un résultat arrivé après Dispose est ignoré");
        vm.Message.Should().BeNull();
    }

    [Fact]
    public async Task ErreurArriveeApresDispose_Ignoree()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        vm.Dispose();
        _f.Prepare.Fail(0, new InvalidOperationException("tardif"));
        await _f.PumpOneAsync();

        vm.Message.Should().BeNull("une erreur arrivée après Dispose est ignorée");
        vm.Result.Should().BeNull();
    }

    // ---------------------------------------------------------------- Erreurs

    [Fact]
    public async Task SceneSupprimee_MessageErreur()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        _f.Prepare.Complete(0, null);
        await _f.PumpOneAsync();

        vm.Result.Should().BeNull();
        vm.Message.Should().Be(Strings.ExportSceneDeletedError);
        vm.IsMessageError.Should().BeTrue();
        vm.IsGenerating.Should().BeFalse();
    }

    [Fact]
    public async Task ExceptionGeneration_MessageErreurEtLogSansContenu()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        _f.Prepare.Fail(0, new InvalidOperationException("journal illisible"));
        await _f.PumpOneAsync();

        vm.Message.Should().Be("journal illisible");
        vm.IsMessageError.Should().BeTrue();
        vm.IsGenerating.Should().BeFalse();
        _f.Logger.Errors.Should().ContainSingle("l'exception est journalisée, jamais le contenu");
    }

    [Fact]
    public async Task ExceptionAvecSceneId_MessageSansIdEtLogAvecId()
    {
        var sceneId = Guid.NewGuid();
        var exception = SceneLog.Domain.Models.SceneException.WithSceneId(
            new InvalidDataException("journal illisible."), sceneId);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        _f.Prepare.Fail(0, exception);
        await _f.PumpOneAsync();

        vm.Message.Should().Be("journal illisible.");
        vm.Message.Should().NotContain(sceneId.ToString());
        var log = _f.Logger.Errors.Should().ContainSingle().Which;
        log.Message.Should().Contain(sceneId.ToString());
        log.Exception.Should().BeSameAs(exception);
    }

    // ---------------------------------------------------------------- Blocs copiés

    [Fact]
    public async Task BlocsCopies_EffacesParUnNouveauResultat()
    {
        _f.Session.SetFormat(ExportFormat.Discord);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        _f.Prepare.Complete(0, Fixture.Result(blocks: new[] { "bloc 1", "bloc 2" }));
        await _f.PumpOneAsync();

        vm.MarkBlockCopied(0);
        vm.IsBlockCopied(0).Should().BeTrue();
        vm.FirstUncopiedBlock.Should().Be(1);
        vm.CopiedBlockCount.Should().Be(1);

        // Nouveau résultat (changement de style) : les marques sont effacées.
        vm.ChangeStyle(ExportStyle.Journal);
        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Complete(1, Fixture.Result(blocks: new[] { "bloc 1", "bloc 2" }));
        await _f.PumpOneAsync();

        vm.CopiedBlockCount.Should().Be(0);
        vm.IsBlockCopied(0).Should().BeFalse();
        vm.FirstUncopiedBlock.Should().Be(0);
    }

    // ---------------------------------------------------------------- État calculé

    [Fact]
    public async Task CanExport_Et_CanCopyBlock_EtatNominal()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        vm.CanExport.Should().BeTrue();
        vm.CanCopyBlock.Should().BeTrue();
    }

    [Fact]
    public async Task CanExport_PendantGeneration_Faux()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        vm.ChangeStyle(ExportStyle.Journal);
        await _f.Prepare.WaitForCallsAsync(2);

        vm.IsGenerating.Should().BeTrue();
        vm.CanExport.Should().BeFalse();
        vm.CanCopyBlock.Should().BeFalse();

        _f.Prepare.Complete(1, Fixture.Result());
        await _f.PumpOneAsync();
        vm.CanExport.Should().BeTrue();
    }

    [Fact]
    public async Task CanExport_PendantEnregistrement_Faux()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        // Enregistrement lancé (fichier absent) : IsSaving synchrone.
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        _f.Session.IsSaving.Should().BeTrue();
        vm.CanExport.Should().BeFalse();
        vm.CanCopyBlock.Should().BeFalse();

        await _f.PumpOneAsync();
        _f.Session.IsSaving.Should().BeFalse();
        vm.CanExport.Should().BeTrue();
    }

    [Fact]
    public async Task CanExport_EcrasementEnAttente_Faux()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        _f.Files.ExistingFiles.Add("/exports/scene.html");
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");

        _f.Session.HasPendingOverwrite.Should().BeTrue();
        vm.CanExport.Should().BeFalse();
        vm.CanCopyBlock.Should().BeFalse();

        _f.Session.CancelOverwrite();
        vm.CanExport.Should().BeTrue();
    }

    [Fact]
    public async Task CanExport_AucuneLigneVisible_Faux()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(hasVisibleLines: false));
        await _f.PumpOneAsync();

        vm.CanExport.Should().BeFalse();
        vm.CanCopyBlock.Should().BeFalse();
    }

    // ---------------------------------------------------------------- Aperçu Markdown

    [Fact]
    public async Task ApercuMarkdown_DecoupeSeulementEnMarkdown()
    {
        var longText = string.Join("\n", Enumerable.Range(1, 250).Select(i => $"ligne {i}"));

        // HTML : pas de découpe Markdown.
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(text: longText));
        await _f.PumpOneAsync();
        vm.MarkdownPreviewTruncated.Should().BeFalse();
        vm.MarkdownPreviewText.Should().BeEmpty();

        // Markdown : découpe à 200 lignes.
        vm.ChangeFormat(ExportFormat.Markdown);
        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Requests[1].Format.Should().Be(ExportFormat.Markdown);
        _f.Prepare.Complete(1, Fixture.Result(text: longText));
        await _f.PumpOneAsync();

        vm.MarkdownPreviewTruncated.Should().BeTrue();
        vm.MarkdownPreviewText.Split('\n').Should().HaveCount(200);
    }

    // ---------------------------------------------------------------- Deux scènes

    [Fact]
    public async Task DeuxScenesDeSuite_OptionsConservees_BlocsCopiesNon()
    {
        _f.Session.SetFormat(ExportFormat.Discord);
        var vm1 = _f.CreateVm("Première");
        vm1.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(blocks: new[] { "a", "b" }));
        await _f.PumpOneAsync();

        vm1.SetIncludeWorld(true); // relance une génération (appel 1)
        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Complete(1, Fixture.Result(blocks: new[] { "a", "b" }));
        await _f.PumpOneAsync();
        vm1.MarkBlockCopied(0);
        vm1.Dispose();

        // Nouvelle scène : même session, nouveau view model.
        var vm2 = _f.CreateVm("Seconde");
        vm2.Format.Should().Be(ExportFormat.Discord, "le choix du joueur est conservé");
        vm2.IncludeWorld.Should().BeTrue("les options sont conservées");
        vm2.CopiedBlockCount.Should().Be(0, "les blocs copiés ne sont pas conservés");

        vm2.Start();
        await _f.Prepare.WaitForCallsAsync(3);
        _f.Prepare.Requests[2].Options.IncludeWorld.Should().BeTrue();
        _f.Prepare.Complete(2, Fixture.Result(blocks: new[] { "a", "b" }));
        await _f.PumpOneAsync();

        vm2.FirstUncopiedBlock.Should().Be(0, "aucun bloc copié sur la nouvelle scène");
        vm2.Title.Should().Be("Titre préparé");
    }

    // ---------------------------------------------------------------- Messages

    [Fact]
    public async Task Generation_EffaceLesMessages()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        // Un message de succès d'enregistrement existe…
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();
        vm.Message.Should().Be("Enregistré : scene.html");

        // … effacé au lancement d'une nouvelle génération.
        vm.ChangeStyle(ExportStyle.Journal);
        vm.Message.Should().BeNull();

        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Complete(1, Fixture.Result());
        await _f.PumpOneAsync();
    }

    [Fact]
    public async Task Copie_AfficheLeMessageCopie()
    {
        _f.Session.SetFormat(ExportFormat.Discord);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(blocks: new[] { "bloc" }));
        await _f.PumpOneAsync();

        vm.MarkBlockCopied(0);
        vm.Message.Should().Be(Strings.ExportCopiedMessage);
        vm.IsMessageError.Should().BeFalse();
    }

    // ---------------------------------------------------------------- Message unique (session)

    [Fact]
    public async Task CopierPuisEnregistrer_LeSuccesSAffiche()
    {
        _f.Session.SetFormat(ExportFormat.Discord);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(blocks: new[] { "bloc" }));
        await _f.PumpOneAsync();

        vm.MarkBlockCopied(0);
        vm.Message.Should().Be(Strings.ExportCopiedMessage);

        // Enregistrer après avoir copié : le message de succès doit remplacer celui de copie.
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();

        vm.Message.Should().Be("Enregistré : scene.html");
        vm.IsMessageError.Should().BeFalse();
    }

    [Fact]
    public async Task CopierPuisEchecEnregistrement_LErreurSAffiche()
    {
        _f.Session.SetFormat(ExportFormat.Discord);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(blocks: new[] { "bloc" }));
        await _f.PumpOneAsync();

        vm.MarkBlockCopied(0);
        _f.Writer.Failure = new IOException("disque plein");

        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();

        vm.Message.Should().Be("disque plein", "l'erreur d'enregistrement doit remplacer le message de copie");
        vm.IsMessageError.Should().BeTrue();
    }

    [Fact]
    public async Task ErreurGenerationPuisEnregistrementReussi_LeSuccesSAffiche()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result());
        await _f.PumpOneAsync();

        // Une génération suivante échoue, avec un ancien résultat toujours enregistrable.
        vm.ChangeStyle(ExportStyle.Journal);
        await _f.Prepare.WaitForCallsAsync(2);
        _f.Prepare.Fail(1, new InvalidOperationException("génération cassée"));
        await _f.PumpOneAsync();
        vm.Message.Should().Be("génération cassée");
        vm.CanExport.Should().BeTrue("l'ancien résultat reste enregistrable");

        // Enregistrement réussi : le succès doit remplacer l'erreur de génération.
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();

        vm.Message.Should().Be("Enregistré : scene.html");
        vm.IsMessageError.Should().BeFalse();
    }

    [Fact]
    public async Task EnregistrementTerminePendantGeneration_LeSuccesResteApresLeResultat()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);
        _f.Prepare.Complete(0, Fixture.Result(text: "ancien"));
        await _f.PumpOneAsync();

        // Nouvelle génération en cours…
        vm.ChangeStyle(ExportStyle.Journal);
        await _f.Prepare.WaitForCallsAsync(2);

        // … pendant laquelle un enregistrement se termine.
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();
        vm.Message.Should().Be("Enregistré : scene.html");

        // L'arrivée du résultat ne doit PAS effacer ce message.
        _f.Prepare.Complete(1, Fixture.Result(text: "nouveau"));
        await _f.PumpOneAsync();

        vm.Message.Should().Be("Enregistré : scene.html");
        vm.IsMessageError.Should().BeFalse();
    }

    [Fact]
    public async Task ErreurGenerationApresDispose_LeMessageDeSessionNeChangePas()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Prepare.WaitForCallsAsync(1);

        // Un message de session existe (enregistrement réussi).
        _f.Session.OnPathChosen("/exports/scene", "contenu", ".html");
        await _f.PumpOneAsync();
        _f.Session.Message.Should().Be("Enregistré : scene.html");

        vm.Dispose();
        _f.Prepare.Fail(0, new InvalidOperationException("tardif"));
        await _f.PumpOneAsync();

        _f.Session.Message.Should().Be("Enregistré : scene.html",
            "un view model libéré n'écrit jamais dans la session");
        _f.Session.IsMessageError.Should().BeFalse();
    }
}
