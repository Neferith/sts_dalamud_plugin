using FluentAssertions;
using SceneLog.Domain.Export;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Tests d'ExportSession (instance unique partagée) : choix du joueur conservés,
/// enregistrement (fichier absent/existant, confirmation, annulation), extension
/// ajoutée AVANT le test d'existence, contenu du clic conservé, dossier mémorisé
/// et réglages sauvegardés après succès seulement, dossier de départ.
/// </summary>
public sealed class ExportSessionTests
{
    private readonly FakeExportWriter _writer = new();
    private readonly FakeExportFiles _files = new();
    private readonly FakeMainThread _mainThread = new();
    private readonly FakeSceneLogLogger _logger = new();
    private readonly SceneSettings _settings = new();
    private readonly FakeSettingsStore _settingsStore;
    private readonly ExportSession _session;

    public ExportSessionTests()
    {
        _settingsStore = new FakeSettingsStore(_settings);
        _session = new ExportSession(_writer, _files, _settingsStore, _mainThread, _logger);
    }

    private async Task PumpOneAsync()
    {
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();
    }

    // ---------------------------------------------------------------- Choix conservés

    [Fact]
    public void ChoixParDefaut_HtmlRecitEnTeteSansMonde()
    {
        _session.Format.Should().Be(ExportFormat.Html);
        _session.Style.Should().Be(ExportStyle.Narrative);
        _session.IncludeHeader.Should().BeTrue();
        _session.IncludeWorld.Should().BeFalse();
    }

    // ---------------------------------------------------------------- Enregistrement

    [Fact]
    public async Task FichierAbsent_EnregistreDirectement()
    {
        _session.OnPathChosen("/exports/scene", "CONTENU", ".html");

        _session.IsSaving.Should().BeTrue("l'enregistrement démarre de façon synchrone");
        _session.HasPendingOverwrite.Should().BeFalse();

        await PumpOneAsync();

        _writer.Writes.Should().ContainSingle();
        _writer.Writes[0].Path.Should().Be("/exports/scene.html", "l'extension est ajoutée");
        _writer.Writes[0].Content.Should().Be("CONTENU");
        _session.IsSaving.Should().BeFalse();
        _session.Message.Should().Be("Enregistré : scene.html");
        _session.IsMessageError.Should().BeFalse();
    }

    [Fact]
    public void FichierExistant_DemandeEcrasementSansEcrire()
    {
        _files.ExistingFiles.Add("/exports/scene.html");
        var requested = 0;
        _session.OverwriteRequested += () => requested++;

        _session.OnPathChosen("/exports/scene", "CONTENU", ".html");

        _session.HasPendingOverwrite.Should().BeTrue();
        _session.PendingOverwritePath.Should().Be("/exports/scene.html");
        requested.Should().Be(1, "l'événement permet à la fenêtre de se rouvrir");
        _writer.Writes.Should().BeEmpty("rien n'est écrit avant confirmation");
        _session.IsSaving.Should().BeFalse();
    }

    [Fact]
    public async Task Confirmation_EcritLeFichierExistant()
    {
        _files.ExistingFiles.Add("/exports/scene.html");
        _session.OnPathChosen("/exports/scene", "CONTENU", ".html");

        _session.ConfirmOverwrite();

        _session.HasPendingOverwrite.Should().BeFalse();
        _session.IsSaving.Should().BeTrue();
        await PumpOneAsync();
        _writer.Writes.Should().ContainSingle();
        _writer.Writes[0].Path.Should().Be("/exports/scene.html");
        _writer.Writes[0].Content.Should().Be("CONTENU");
    }

    [Fact]
    public void Annulation_EffaceLaDemandeSansEcrire()
    {
        _files.ExistingFiles.Add("/exports/scene.html");
        _session.OnPathChosen("/exports/scene", "CONTENU", ".html");

        _session.CancelOverwrite();

        _session.HasPendingOverwrite.Should().BeFalse();
        _session.PendingOverwritePath.Should().BeNull();
        _writer.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task ExtensionAjouteeAVANT_LeTestExistence()
    {
        // Sans extension : le test d'existence porte sur le chemin AVEC extension.
        _session.OnPathChosen("/exports/sans extension", "c", ".html");
        // Extension déjà présente, casse différente : pas de double extension.
        _session.OnPathChosen("/exports/deja.HTML", "c", ".html");

        _files.FileExistsChecks.Should().Equal(
            "/exports/sans extension.html",
            "/exports/deja.HTML");

        await _mainThread.WaitForPostsAsync(2);
        _mainThread.Pump();
        _writer.Writes.Select(w => w.Path).Should().Equal(
            "/exports/sans extension.html",
            "/exports/deja.HTML");
    }

    [Fact]
    public async Task ContenuDuClic_ConserveApresUnChangementDeScene()
    {
        _files.ExistingFiles.Add("/exports/scene.html");
        _session.OnPathChosen("/exports/scene", "CONTENU DU CLIC", ".html");

        // Entre-temps : une autre scène est ouverte, les options changent
        // (nouvelle génération qui efface les messages).
        _session.SetFormat(ExportFormat.Discord);
        _session.ClearMessage();

        _session.ConfirmOverwrite();
        await PumpOneAsync();

        _writer.Writes.Should().ContainSingle();
        _writer.Writes[0].Content.Should().Be("CONTENU DU CLIC",
            "le contenu enregistré est celui affiché au moment du clic");
    }

    // ---------------------------------------------------------------- Succès / échec

    [Fact]
    public async Task Succes_DossierMemoriseEtReglagesSauvegardes()
    {
        // Chemins Windows : Path.GetDirectoryName normalise les séparateurs.
        _session.OnPathChosen(@"C:\exports\scene.html", "c", ".html");
        await PumpOneAsync();

        _settings.LastExportDirectory.Should().Be(@"C:\exports");
        _settingsStore.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Echec_NiDossierNiSauvegarde_MessageErreur()
    {
        _writer.Failure = new IOException("disque plein");

        _session.OnPathChosen("/exports/scene.html", "c", ".html");
        await PumpOneAsync();

        _session.IsSaving.Should().BeFalse();
        _session.Message.Should().Be("disque plein");
        _session.IsMessageError.Should().BeTrue();
        _settings.LastExportDirectory.Should().BeNull("pas de dossier mémorisé après un échec");
        _settingsStore.SaveCount.Should().Be(0, "pas de sauvegarde des réglages après un échec");
        _logger.Errors.Should().ContainSingle("l'exception est journalisée, jamais le contenu");
    }

    // ---------------------------------------------------------------- Dossier de départ

    [Fact]
    public void DossierDepart_DernierDossierSIlExiste_SinonDocuments()
    {
        _settings.LastExportDirectory = "/ancien/dossier";

        _session.StartDirectory.Should().Be(_files.DocumentsDirectory,
            "le dossier configuré n'existe plus → Documents");

        _files.ExistingDirectories.Add("/ancien/dossier");
        _session.StartDirectory.Should().Be("/ancien/dossier");
    }

    [Fact]
    public void DossierDepart_JamaisChoisi_Documents()
    {
        _session.StartDirectory.Should().Be(_files.DocumentsDirectory);
    }
}
