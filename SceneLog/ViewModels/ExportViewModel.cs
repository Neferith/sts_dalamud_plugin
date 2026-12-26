using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Platform;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SceneLog.ViewModels;

/// <summary>View model d'export recréé à chaque ouverture ; les résultats tardifs atteignent une instance libérée qui les ignore.</summary>
/// <remarks>L'état change sur le fil du jeu et la vérification de Dispose a lieu dans l'action postée. Les choix et l'enregistrement sont portés par ExportSession.</remarks>
public sealed class ExportViewModel : IDisposable
{
    private readonly Guid _sceneId;
    private readonly string _sceneTitle;
    private readonly IPrepareSceneExportUseCase _prepareExport;
    private readonly ExportSession _session;
    private readonly IMainThread _mainThread;
    private readonly ISceneLogLogger _logger;
    private readonly LatestResult<PreparedSceneExport> _latest = new();
    private readonly HashSet<int> _copiedBlocks = new();

    private bool _disposed;

    /// <summary>Initialise le view model sans lancer de génération : <see cref="Start"/> le fait.</summary>
    public ExportViewModel(
        Guid sceneId,
        string title,
        IPrepareSceneExportUseCase prepareExport,
        ExportSession session,
        IMainThread mainThread,
        ISceneLogLogger logger)
    {
        _sceneId = sceneId;
        _sceneTitle = title;
        _prepareExport = prepareExport;
        _session = session;
        _mainThread = mainThread;
        _logger = logger;
    }

    /// <summary>Format courant.</summary>
    public ExportFormat Format => _session.Format;

    /// <summary>Style courant.</summary>
    public ExportStyle Style => _session.Style;

    /// <summary>En-tête inclus.</summary>
    public bool IncludeHeader => _session.IncludeHeader;

    /// <summary>Monde inclus.</summary>
    public bool IncludeWorld => _session.IncludeWorld;

    /// <summary>Une génération est en cours.</summary>
    public bool IsGenerating { get; private set; }

    /// <summary>Dernier résultat appliqué, null tant qu'aucun n'est arrivé (ou scène supprimée).</summary>
    public PreparedSceneExport? Result { get; private set; }

    /// <summary>Aperçu Markdown découpé (rempli seulement pour le format Markdown).</summary>
    public string MarkdownPreviewText { get; private set; } = "";

    /// <summary>L'aperçu Markdown est tronqué à 200 lignes.</summary>
    public bool MarkdownPreviewTruncated { get; private set; }

    /// <summary>Titre affiché : titre préparé (alias remplacés) dès qu'il est disponible.</summary>
    public string Title => Result?.Title ?? _sceneTitle;

    /// <summary>Message unique porté par la session ; le dernier écrit gagne.</summary>
    public string? Message => _session.Message;

    /// <summary>Le message courant est une erreur.</summary>
    public bool IsMessageError => _session.IsMessageError;

    /// <summary>L'enregistrement est possible (boutons « Enregistrer »).</summary>
    public bool CanExport => CanAct;

    /// <summary>La copie est possible (boutons « Copier », blocs Discord compris).</summary>
    public bool CanCopyBlock => CanAct;

    private bool CanAct => Result is { HasVisibleLines: true }
        && !IsGenerating
        && !_session.IsSaving
        && !_session.HasPendingOverwrite;

    /// <summary>Index du premier bloc Discord non copié, null s'il n'y a pas de blocs ou si tous sont copiés.</summary>
    public int? FirstUncopiedBlock => Result is { DiscordBlocks.Count: > 0 } result
        ? ExportWindowModel.FirstUncopiedBlock(result.DiscordBlocks.Count, _copiedBlocks)
        : null;

    /// <summary>Nombre de blocs Discord copiés (compteur du pied de fenêtre).</summary>
    public int CopiedBlockCount => _copiedBlocks.Count;

    /// <summary>Le bloc d'index donné a été copié.</summary>
    public bool IsBlockCopied(int index) => _copiedBlocks.Contains(index);

    /// <summary>Lance la première génération. À appeler une fois, après la construction.</summary>
    public void Start() => StartGeneration();

    /// <summary>Change le format ; un choix identique ne relance rien.</summary>
    public void ChangeFormat(ExportFormat format)
    {
        if (_session.Format == format)
            return;
        _session.SetFormat(format);
        StartGeneration();
    }

    /// <summary>Change le style ; un choix identique ne relance rien.</summary>
    public void ChangeStyle(ExportStyle style)
    {
        if (_session.Style == style)
            return;
        _session.SetStyle(style);
        StartGeneration();
    }

    /// <summary>Inclut ou non l'en-tête ; un choix identique ne relance rien.</summary>
    public void SetIncludeHeader(bool include)
    {
        if (_session.IncludeHeader == include)
            return;
        _session.SetIncludeHeader(include);
        StartGeneration();
    }

    /// <summary>Inclut ou non le monde ; un choix identique ne relance rien.</summary>
    public void SetIncludeWorld(bool include)
    {
        if (_session.IncludeWorld == include)
            return;
        _session.SetIncludeWorld(include);
        StartGeneration();
    }

    /// <summary>Marque un bloc Discord comme copié (après SetClipboardText par la vue).</summary>
    public void MarkBlockCopied(int index)
    {
        if (_disposed)
            return;
        _copiedBlocks.Add(index);
        NoticeCopy();
    }

    /// <summary>Signale la copie du texte complet (HTML, Markdown).</summary>
    public void NotifyCopied()
    {
        if (_disposed)
            return;
        NoticeCopy();
    }

    private void NoticeCopy() => _session.ShowSuccess(Strings.ExportCopiedMessage);

    /// <summary>Ignore les résultats et erreurs ultérieurs, vérifiés sur le fil du jeu dans l'action postée.</summary>
    public void Dispose() => _disposed = true;

    private void StartGeneration()
    {
        if (_disposed)
            return;

        var version = _latest.Begin();
        var format = _session.Format;
        var options = new ExportOptions(_session.Style, _session.IncludeHeader, _session.IncludeWorld);

        IsGenerating = true;
        _session.ClearMessage();

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _prepareExport.ExecuteAsync(_sceneId, format, options);
                _mainThread.Post(() => ApplyResult(version, result));
            }
            catch (Exception ex)
            {
                // Ne jamais journaliser le contenu ; seul l'identifiant technique est ajouté.
                var sceneSuffix = SceneException.GetSceneId(ex) is { } sceneId
                    ? $" (scène {sceneId})"
                    : string.Empty;
                _logger.Error(ex, $"[SceneLog] Échec de la génération d'un export (contenu non journalisé){sceneSuffix}.");
                _mainThread.Post(() => ApplyError(version, ex));
            }
        });
    }

    private void ApplyResult(int version, PreparedSceneExport? result)
    {
        // Sur le fil du jeu, ignorer une instance libérée ou un résultat périmé.
        if (_disposed)
            return;
        if (!_latest.TryApply(version, result))
            return;

        IsGenerating = false;
        Result = result;
        _copiedBlocks.Clear(); // Le texte a changé : effacer les marques.

        if (result is null)
        {
            _session.ShowError(Strings.ExportSceneDeletedError);
            return;
        }

        // Conserver le succès d'un enregistrement terminé pendant la génération.

        // Découper l'aperçu Markdown au changement de résultat, pas à chaque image.
        if (_session.Format == ExportFormat.Markdown)
        {
            var (lines, truncated) = ExportWindowModel.PreviewLines(result.Text);
            MarkdownPreviewText = string.Join("\n", lines);
            MarkdownPreviewTruncated = truncated;
        }
    }

    private void ApplyError(int version, Exception ex)
    {
        if (_disposed)
            return;
        if (version != _latest.Version)
            return;

        IsGenerating = false;
        _session.ShowError(ex.Message);
    }
}
