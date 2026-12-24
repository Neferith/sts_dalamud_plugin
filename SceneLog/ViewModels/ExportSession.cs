using SceneLog.Domain.Export;
using SceneLog.Platform;
using SceneLog.Resources;
using System;
using System.IO;
using System.Threading.Tasks;

namespace SceneLog.ViewModels;

/// <summary>
/// Session d'export PARTAGÉE (une seule instance, dans le conteneur) : conserve
/// les choix du joueur (format, style, en-tête, monde) d'une scène à l'autre et
/// porte l'état de l'enregistrement (en cours, demande d'écrasement avec son
/// chemin ET son contenu, message de succès ou d'erreur).
///
/// Service partagé : n'hérite pas d'IDisposable. Aucun type Dalamud — testable
/// avec des faux IExportFiles/ISettingsStore/IMainThread. L'état n'est modifié
/// que sur le fil du jeu ; le travail disque revient par IMainThread.
/// </summary>
public sealed class ExportSession
{
    private readonly ISceneExportWriter _writer;
    private readonly IExportFiles _files;
    private readonly ISettingsStore _settingsStore;
    private readonly IMainThread _mainThread;
    private readonly ISceneLogLogger _logger;
    private string? _pendingOverwriteContent;

    /// <summary>Initialise la session d'export.</summary>
    public ExportSession(
        ISceneExportWriter writer,
        IExportFiles files,
        ISettingsStore settingsStore,
        IMainThread mainThread,
        ISceneLogLogger logger)
    {
        _writer = writer;
        _files = files;
        _settingsStore = settingsStore;
        _mainThread = mainThread;
        _logger = logger;
    }

    /// <summary>Levée quand un écrasement est demandé : la fenêtre se rouvre si elle
    /// a été fermée pendant le choix du fichier.</summary>
    public event Action? OverwriteRequested;

    // --- Choix du joueur, conservés d'une scène à l'autre ---

    /// <summary>Format choisi (HTML par défaut).</summary>
    public ExportFormat Format { get; private set; } = ExportFormat.Html;

    /// <summary>Style choisi (Récit par défaut).</summary>
    public ExportStyle Style { get; private set; } = ExportStyle.Narrative;

    /// <summary>En-tête (titre et participants) inclus, vrai par défaut.</summary>
    public bool IncludeHeader { get; private set; } = true;

    /// <summary>Monde des personnages inclus, faux par défaut.</summary>
    public bool IncludeWorld { get; private set; }

    /// <summary>Change le format.</summary>
    public void SetFormat(ExportFormat format) => Format = format;

    /// <summary>Change le style.</summary>
    public void SetStyle(ExportStyle style) => Style = style;

    /// <summary>Inclut ou non l'en-tête.</summary>
    public void SetIncludeHeader(bool include) => IncludeHeader = include;

    /// <summary>Inclut ou non le monde.</summary>
    public void SetIncludeWorld(bool include) => IncludeWorld = include;

    // --- Enregistrement ---

    /// <summary>Une écriture de fichier est en cours.</summary>
    public bool IsSaving { get; private set; }

    /// <summary>Chemin de la demande d'écrasement en attente, null s'il n'y en a pas.</summary>
    public string? PendingOverwritePath { get; private set; }

    /// <summary>Une demande d'écrasement est en attente.</summary>
    public bool HasPendingOverwrite => PendingOverwritePath is not null;

    /// <summary>Message de succès ou d'erreur, null s'il n'y en a pas. UN SEUL message :
    /// le dernier écrit gagne (copie, génération, enregistrement).</summary>
    public string? Message { get; private set; }

    /// <summary>Le message courant est une erreur.</summary>
    public bool IsMessageError { get; private set; }

    /// <summary>
    /// Dossier de départ du dialogue : dernier dossier utilisé s'il existe
    /// encore, sinon le dossier Documents.
    /// </summary>
    public string StartDirectory
    {
        get
        {
            var configured = _settingsStore.Settings.LastExportDirectory;
            return !string.IsNullOrEmpty(configured) && _files.DirectoryExists(configured)
                ? configured
                : _files.DocumentsDirectory;
        }
    }

    /// <summary>Efface le message courant (au lancement d'une génération ou d'une sauvegarde).</summary>
    public void ClearMessage()
    {
        Message = null;
        IsMessageError = false;
    }

    /// <summary>Affiche un message de succès (copie, enregistrement réussi).</summary>
    public void ShowSuccess(string text)
    {
        Message = text;
        IsMessageError = false;
    }

    /// <summary>Affiche un message d'erreur (génération, enregistrement).</summary>
    public void ShowError(string text)
    {
        Message = text;
        IsMessageError = true;
    }

    /// <summary>
    /// Retour du dialogue de fichiers. Le contenu est celui affiché AU CLIC :
    /// il est capturé par l'appelant et conservé ici jusqu'à l'écriture, même si
    /// la scène ou une option change ensuite. L'extension est ajoutée AVANT le
    /// test d'existence du fichier.
    /// </summary>
    public void OnPathChosen(string path, string content, string extension)
    {
        path = ExportFileName.EnsureExtension(path, extension);

        // Le dialogue Dalamud ne confirme PAS l'écrasement : la session le demande.
        if (_files.FileExists(path))
        {
            PendingOverwritePath = path;
            _pendingOverwriteContent = content;
            OverwriteRequested?.Invoke();
            return;
        }
        StartSave(path, content);
    }

    /// <summary>Confirme l'écrasement : écrit le contenu conservé avec le chemin en attente.</summary>
    public void ConfirmOverwrite()
    {
        if (PendingOverwritePath is not { } path)
            return;
        var content = _pendingOverwriteContent!;
        PendingOverwritePath = null;
        _pendingOverwriteContent = null;
        StartSave(path, content);
    }

    /// <summary>Annule la demande d'écrasement : rien n'est écrit.</summary>
    public void CancelOverwrite()
    {
        PendingOverwritePath = null;
        _pendingOverwriteContent = null;
    }

    private void StartSave(string path, string content)
    {
        IsSaving = true;
        ClearMessage();
        var directory = Path.GetDirectoryName(path);

        _ = Task.Run(async () =>
        {
            try
            {
                await _writer.WriteAsync(path, content);
                _mainThread.Post(() =>
                {
                    IsSaving = false;
                    ShowSuccess(string.Format(Strings.ExportSavedFileLabel, Path.GetFileName(path)));

                    // Dernier dossier utilisé, persisté — seulement après un succès.
                    if (!string.IsNullOrEmpty(directory))
                    {
                        _settingsStore.Settings.LastExportDirectory = directory;
                        _settingsStore.Save();
                    }
                });
            }
            catch (Exception ex)
            {
                // Jamais le contenu dans le log.
                _logger.Error(ex, "[SceneLog] Échec de l'enregistrement d'un export (contenu non journalisé).");
                _mainThread.Post(() =>
                {
                    IsSaving = false;
                    ShowError(ex.Message);
                });
            }
        });
    }
}
