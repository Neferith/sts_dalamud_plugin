using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Export;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre d'export d'une scène (lot 7.2). Une seule instance qui change de scène,
/// ouverte depuis la bibliothèque et la vue lecture (scène en cours comprise :
/// l'export prend l'état du moment). Tout changement d'option régénère en
/// arrière-plan avec un numéro de version (<see cref="LatestResult{T}"/>) : seul le
/// dernier résultat est affiché, « Enregistrer » et « Copier » sont désactivés
/// pendant ce temps. Aperçu limité à 200 lignes (version Markdown pour le HTML).
/// Enregistrement via FileDialogManager (Draw() appelé à chaque image par le plugin,
/// même fenêtre masquée) ; le contenu enregistré est celui affiché au moment du
/// clic. Le dialogue Dalamud ne confirme PAS l'écrasement : la fenêtre le fait.
/// Succès et erreurs affichés ici ; jamais le contenu dans le log.
/// </summary>
public sealed class ExportWindow : Window
{
    private const int MaxPreviewLines = 200;
    private static readonly Vector4 ColError = new(0.64f, 0.17f, 0.17f, 1f);

    private readonly Plugin _plugin;
    private readonly LatestResult<PreparedSceneExport> _latest = new();

    private Guid? _sceneId;
    private string _sceneTitle = "";

    // Options — défauts : Markdown, Récit, avec en-tête, sans monde.
    private ExportFormat _format = ExportFormat.Markdown;
    private ExportStyle _style = ExportStyle.Narrative;
    private bool _includeHeader = true;
    private bool _includeWorld;

    private bool _generating;
    private string? _error;
    private string? _success;
    private PreparedSceneExport? _result;
    private readonly HashSet<int> _copiedBlocks = new();

    // Enregistrement
    private bool _saving;
    private string? _pendingOverwritePath;
    private string? _pendingOverwriteContent;

    /// <summary>Initialise une nouvelle instance de la fenêtre d'export.</summary>
    public ExportWindow(Plugin plugin)
        : base(Strings.ExportWindowTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(720, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <summary>Ouvre la fenêtre sur une scène. Une seule fenêtre, qui change de scène.</summary>
    public void OpenScene(Guid sceneId, string title)
    {
        _sceneId = sceneId;
        _sceneTitle = title;
        _result = null;
        _error = null;
        _success = null;
        _copiedBlocks.Clear();
        _pendingOverwritePath = null;
        _pendingOverwriteContent = null;
        IsOpen = true;
        StartGeneration();
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        if (_sceneId is not { } sceneId)
            return;

        ImGui.TextUnformatted(_sceneTitle);

        DrawOptions();

        // Message permanent sur les alias (confidentialité).
        ImGui.TextWrapped(Strings.ExportAliasNote);

        if (_error is not null)
            ImGui.TextColored(ColError, _error);
        if (_success is not null)
            ImGui.TextUnformatted(_success);
        if (_generating)
            ImGui.TextUnformatted(Strings.ExportGeneratingLabel);

        DrawOverwriteConfirm();

        if (_result is not { } result)
            return;

        if (!result.HasVisibleLines)
            ImGui.TextUnformatted(Strings.ExportNoVisibleLines);

        if (_format == ExportFormat.Html)
            ImGui.TextWrapped(Strings.ExportHtmlPreviewNote);

        DrawPreview(result);
        DrawButtons(result);
    }

    // ---------------------------------------------------------------- Options

    private void DrawOptions()
    {
        ImGui.TextUnformatted(Strings.ExportFormatLabel);
        ImGui.SameLine();
        if (ImGui.RadioButton(Strings.ExportFormatMarkdown, _format == ExportFormat.Markdown))
            ChangeFormat(ExportFormat.Markdown);
        ImGui.SameLine();
        if (ImGui.RadioButton(Strings.ExportFormatHtml, _format == ExportFormat.Html))
            ChangeFormat(ExportFormat.Html);
        ImGui.SameLine();
        if (ImGui.RadioButton(Strings.ExportFormatDiscord, _format == ExportFormat.Discord))
            ChangeFormat(ExportFormat.Discord);

        ImGui.TextUnformatted(Strings.ExportStyleLabel);
        ImGui.SameLine();
        if (ImGui.RadioButton(Strings.ExportStyleNarrative, _style == ExportStyle.Narrative))
            ChangeStyle(ExportStyle.Narrative);
        ImGui.SameLine();
        if (ImGui.RadioButton(Strings.ExportStyleJournal, _style == ExportStyle.Journal))
            ChangeStyle(ExportStyle.Journal);

        var header = _includeHeader;
        if (ImGui.Checkbox(Strings.ExportHeaderLabel, ref header))
        {
            _includeHeader = header;
            StartGeneration();
        }
        ImGui.SameLine();
        var world = _includeWorld;
        if (ImGui.Checkbox(Strings.ExportWorldLabel, ref world))
        {
            _includeWorld = world;
            StartGeneration();
        }
    }

    private void ChangeFormat(ExportFormat format)
    {
        if (_format == format)
            return;
        _format = format;
        StartGeneration();
    }

    private void ChangeStyle(ExportStyle style)
    {
        if (_style == style)
            return;
        _style = style;
        StartGeneration();
    }

    // ---------------------------------------------------------------- Génération

    /// <summary>
    /// Relance la génération en arrière-plan. Seul le DERNIER résultat est affiché :
    /// un résultat périmé (option changée pendant la génération) est jeté.
    /// </summary>
    private void StartGeneration()
    {
        if (_sceneId is not { } sceneId)
            return;
        var version = _latest.Begin();
        var format = _format;
        var options = new ExportOptions(_style, _includeHeader, _includeWorld);
        _generating = true;
        _error = null;
        _success = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _plugin.PrepareSceneExport.ExecuteAsync(sceneId, format, options);
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (!_latest.TryApply(version, result))
                        return; // périmé : jeté
                    _generating = false;
                    _result = result;
                    _copiedBlocks.Clear(); // le texte a changé : marques effacées
                    if (result is null)
                        _error = Strings.ExportSceneDeletedError;
                });
            }
            catch (Exception ex)
            {
                // Jamais le contenu dans le log.
                Plugin.Log.Error(ex, "[SceneLog] Échec de la génération d'un export (contenu non journalisé).");
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (version != _latest.Version)
                        return; // périmé
                    _generating = false;
                    _error = ex.Message;
                });
            }
        });
    }

    // ---------------------------------------------------------------- Aperçu

    private static void DrawPreview(PreparedSceneExport result)
    {
        var lines = result.PreviewText.Split('\n');
        if (lines.Length > MaxPreviewLines)
            ImGui.TextUnformatted(Strings.ExportPreviewLimited);

        if (ImGui.BeginChild("##export_preview", new Vector2(0, 220), true,
                ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            // TextUnformatted : le texte n'est JAMAIS interprété comme un format ImGui.
            ImGui.TextUnformatted(string.Join("\n", lines.Take(MaxPreviewLines)));
        }
        ImGui.EndChild();
    }

    // ---------------------------------------------------------------- Boutons

    private void DrawButtons(PreparedSceneExport result)
    {
        var disabled = _generating || _saving || !result.HasVisibleLines;
        ImGui.BeginDisabled(disabled);

        if (ImGui.Button(Strings.ExportSaveButton))
            StartSave(result);

        if (_format == ExportFormat.Discord && result.DiscordBlocks.Count > 0)
        {
            // Un bouton par bloc, avec une marque sur les blocs déjà copiés.
            for (var i = 0; i < result.DiscordBlocks.Count; i++)
            {
                var index = i;
                if (i % 3 != 0)
                    ImGui.SameLine();
                var label = Strings.ExportCopyBlockLabel(index + 1, result.DiscordBlocks.Count)
                    + (_copiedBlocks.Contains(index) ? " " + Strings.ExportCopiedMark : "");
                if (ImGui.Button(label))
                {
                    ImGui.SetClipboardText(result.DiscordBlocks[index]);
                    _copiedBlocks.Add(index);
                    _success = Strings.ExportCopiedMessage;
                    _error = null;
                }
            }
        }
        else if (_format != ExportFormat.Discord)
        {
            ImGui.SameLine();
            if (ImGui.Button(Strings.ExportCopyAllButton))
            {
                ImGui.SetClipboardText(result.Text);
                _success = Strings.ExportCopiedMessage;
                _error = null;
            }
        }

        ImGui.EndDisabled();
    }

    // ---------------------------------------------------------------- Enregistrement

    /// <summary>
    /// Ouvre le dialogue d'enregistrement. Le contenu enregistré est celui AFFICHÉ
    /// au moment du clic, même si une option change pendant que le dialogue est ouvert.
    /// </summary>
    private void StartSave(PreparedSceneExport result)
    {
        var content = result.Text;
        var fileName = result.FileName;
        var extension = Path.GetExtension(fileName);

        // Nom COMPLET, extension comprise, comme nom par défaut : avec les filtres
        // à accolades, le dialogue Dalamud n'ajoute JAMAIS l'extension (fix lot 7.2).
        // (Un filtre simple « .html » couperait le nom au dernier point.)
        _plugin.FileDialogManager.SaveFileDialog(
            Strings.ExportDialogTitle,
            Filters(_format),
            fileName,
            extension,
            (isOk, path) => OnDialogResult(isOk, path, content, extension),
            GetStartPath());
    }

    private static string Filters(ExportFormat format) => format switch
    {
        ExportFormat.Markdown => "Markdown (*.md){.md}",
        ExportFormat.Html => "HTML (*.html){.html}",
        _ => "Texte (*.txt){.txt}",
    };

    /// <summary>Dernier dossier utilisé (Configuration) ; Documents s'il n'existe plus.</summary>
    private string GetStartPath()
    {
        var configured = _plugin.Configuration.LastExportDirectory;
        if (!string.IsNullOrEmpty(configured) && Directory.Exists(configured))
            return configured;
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private void OnDialogResult(bool isOk, string path, string content, string extension)
    {
        // Annuler le dialogue : aucun message d'erreur.
        if (!isOk || string.IsNullOrEmpty(path))
            return;

        // Ajouter l'extension si absente (casse ignorée), AVANT File.Exists et
        // avant l'écriture — le dialogue ne l'ajoute pas avec les filtres à accolades.
        path = ExportFileName.EnsureExtension(path, extension);

        // Le dialogue Dalamud ne confirme PAS l'écrasement (flags.None vérifié dans
        // les sources) : la fenêtre le fait avant d'écrire.
        if (File.Exists(path))
        {
            _pendingOverwritePath = path;
            _pendingOverwriteContent = content;
            return;
        }
        StartSaveAsync(path, content);
    }

    private void DrawOverwriteConfirm()
    {
        if (_pendingOverwritePath is null)
            return;

        ImGui.TextColored(ColError, Strings.ExportOverwriteTitle);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportOverwriteConfirm))
        {
            var path = _pendingOverwritePath;
            var content = _pendingOverwriteContent!;
            _pendingOverwritePath = null;
            _pendingOverwriteContent = null;
            StartSaveAsync(path, content);
        }
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportOverwriteCancel))
        {
            _pendingOverwritePath = null;
            _pendingOverwriteContent = null;
        }
    }

    /// <summary>
    /// Enregistre en arrière-plan (aucune I/O sur le fil du jeu) ; la mise à jour
    /// de l'état de la fenêtre passe par RunOnTick.
    /// </summary>
    private void StartSaveAsync(string path, string content)
    {
        _saving = true;
        _error = null;
        _success = null;
        _ = Task.Run(async () =>
        {
            try
            {
                await _plugin.ExportWriter.WriteAsync(path, content);
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    _saving = false;
                    _success = Strings.ExportSavedMessage;

                    // Dernier dossier utilisé, persisté dans la Configuration.
                    var directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        _plugin.Configuration.LastExportDirectory = directory;
                        _plugin.Configuration.Save();
                    }
                });
            }
            catch (Exception ex)
            {
                // Jamais le contenu dans le log.
                Plugin.Log.Error(ex, "[SceneLog] Échec de l'enregistrement d'un export (contenu non journalisé).");
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    _saving = false;
                    _error = ex.Message;
                });
            }
        });
    }
}
