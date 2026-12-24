using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Export;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre d'export d'une scène (lots 7.2 et 8.4). Une seule instance qui change de
/// scène, ouverte depuis la bibliothèque et la vue lecture (scène en cours comprise :
/// l'export prend l'état du moment). Disposition (8.4) : titre en haut (alias
/// remplacés), panneau de réglages de 250 px à gauche (fond #1B1B1E), résultat à
/// droite, pied de fenêtre toujours visible. Défaut : HTML, Récit, avec en-tête,
/// sans monde. Tout changement d'option régénère en arrière-plan avec un numéro de
/// version (<see cref="LatestResult{T}"/>) : seul le dernier résultat est affiché,
/// les boutons sont désactivés pendant ce temps et l'ancien aperçu reste visible,
/// grisé. Aperçu HTML MIS EN FORME (lot 8.5) : éléments construits dans le use case
/// depuis le PreparedExport exposé, rendus par <see cref="ExportHtmlPreviewView"/>
/// (proche de la page, palette sombre du CSS partagée) ; Markdown garde son texte
/// brut (découpe calculée UNE fois par résultat, <see cref="ExportWindowModel"/>). Enregistrement via FileDialogManager (Draw()
/// appelé à chaque image par le plugin, même fenêtre masquée) ; le contenu enregistré
/// est celui affiché au moment du clic. Le dialogue Dalamud ne confirme PAS
/// l'écrasement : une bande ambre dans la fenêtre le fait, et la fenêtre est rouverte
/// si elle a été fermée pendant le choix du fichier. Changer de scène ou d'option ne
/// efface pas la demande d'écrasement (elle garde son contenu et son chemin).
/// Succès et erreurs affichés ici ; jamais le contenu dans le log.
/// </summary>
public sealed class ExportWindow : Window
{
    private readonly Plugin _plugin;
    private readonly LatestResult<PreparedSceneExport> _latest = new();

    private Guid? _sceneId;
    private string _sceneTitle = "";

    // Options — défauts (8.4) : HTML, Récit, avec en-tête, sans monde.
    private ExportFormat _format = ExportFormat.Html;
    private ExportStyle _style = ExportStyle.Narrative;
    private bool _includeHeader = true;
    private bool _includeWorld;

    private bool _generating;
    private string? _error;
    private string? _success;
    private PreparedSceneExport? _result;
    private readonly HashSet<int> _copiedBlocks = new();
    private readonly ExportHtmlPreviewView _htmlPreviewView = new();

    // Aperçu découpé UNE fois à l'application d'un résultat (pas à chaque image).
    private string _previewText = "";
    private bool _previewTruncated;

    // Enregistrement
    private bool _saving;
    private string? _pendingOverwritePath;
    private string? _pendingOverwriteContent;

    /// <summary>Initialise une nouvelle instance de la fenêtre d'export.</summary>
    /// <remarks>
    /// Pas de facteur ImGuiHelpers.GlobalScale ici : Window l'applique DÉJÀ à Size et
    /// SizeConstraints (WindowHost.cs). Le facteur ne sert que pour les tailles dans Draw().
    /// </remarks>
    public ExportWindow(Plugin plugin)
        : base(Strings.ExportWindowTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(980, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
        // Fond presque opaque : on ne lit plus les autres fenêtres à travers.
        BgAlpha = 0.97f;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Marges de fenêtre 16 x 12 (à l'échelle) : poussées AVANT Draw (dans Draw,
    /// ce serait trop tard pour la fenêtre elle-même), retirées dans PostDraw.
    /// </remarks>
    public override void PreDraw()
    {
        base.PreDraw();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 12) * ImGuiHelpers.GlobalScale);
    }

    /// <inheritdoc/>
    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        base.PostDraw();
    }

    /// <summary>Ouvre la fenêtre sur une scène. Une seule fenêtre, qui change de scène.</summary>
    /// <remarks>
    /// La demande d'écrasement en attente N'est PAS effacée : elle garde son propre
    /// contenu et son propre chemin, même si la scène ou les options changent.
    /// </remarks>
    public void OpenScene(Guid sceneId, string title)
    {
        _sceneId = sceneId;
        _sceneTitle = title;
        _result = null;
        _error = null;
        _success = null;
        _copiedBlocks.Clear();
        IsOpen = true;
        StartGeneration();
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        // Thème commun (lot 8) : poussé autour de tout le contenu, retiré quoi qu'il arrive.
        UiTheme.Push();
        try
        {
            DrawContent();
        }
        finally
        {
            UiTheme.Pop();
        }
    }

    private void DrawContent()
    {
        if (_sceneId is not { } sceneId)
            return;

        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var frameH = ImGui.GetFrameHeight();

        // Titre en haut : titre PRÉPARÉ (alias remplacés) dès qu'il est disponible.
        var title = _result?.Title ?? _sceneTitle;
        DrawEllipsized(title, ImGui.GetContentRegionAvail().X, UiColors.CellTitleText, title);

        // Réserve du pied (une ligne de boutons) et de la bande d'écrasement.
        var footerH = frameH + style.ItemSpacing.Y;
        var bandH = _pendingOverwritePath is null ? 0f : frameH + 16f * s + style.ItemSpacing.Y;
        var bodyH = ImGui.GetContentRegionAvail().Y - footerH - bandH;
        if (bodyH < 100f * s)
            bodyH = 100f * s;

        // Panneau de réglages à gauche (250 px, fond #1B1B1E, défilant).
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        ImGui.BeginChild("##export_settings", new Vector2(250f * s, bodyH), true,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        ImGui.PopStyleColor();
        DrawSettings();
        ImGui.EndChild();

        ImGui.SameLine();

        // Résultat à droite.
        ImGui.BeginChild("##export_result", new Vector2(0, bodyH), false);
        DrawResultArea();
        ImGui.EndChild();

        if (_pendingOverwritePath is not null)
            DrawOverwriteBand();

        DrawFooter();
    }

    // ---------------------------------------------------------------- Réglages

    private void DrawSettings()
    {
        ImGui.TextUnformatted(Strings.ExportFormatLabel);
        if (UiTheme.Radio("##export_fmt_html", Strings.ExportFormatHtml, _format == ExportFormat.Html))
            ChangeFormat(ExportFormat.Html);
        if (UiTheme.Radio("##export_fmt_discord", Strings.ExportFormatDiscord, _format == ExportFormat.Discord))
            ChangeFormat(ExportFormat.Discord);
        if (UiTheme.Radio("##export_fmt_markdown", Strings.ExportFormatMarkdown, _format == ExportFormat.Markdown))
            ChangeFormat(ExportFormat.Markdown);

        ImGui.Separator();

        ImGui.TextUnformatted(Strings.ExportStyleLabel);
        if (UiTheme.Radio("##export_style_narrative", Strings.ExportStyleNarrative, _style == ExportStyle.Narrative))
            ChangeStyle(ExportStyle.Narrative);
        if (UiTheme.Radio("##export_style_journal", Strings.ExportStyleJournal, _style == ExportStyle.Journal))
            ChangeStyle(ExportStyle.Journal);

        ImGui.Separator();

        ImGui.TextUnformatted(Strings.ExportContentLabel);
        var header = _includeHeader;
        if (ImGui.Checkbox(Strings.ExportHeaderLabel, ref header))
        {
            _includeHeader = header;
            StartGeneration();
        }
        var world = _includeWorld;
        if (ImGui.Checkbox(Strings.ExportWorldLabel, ref world))
        {
            _includeWorld = world;
            StartGeneration();
        }

        ImGui.Separator();

        // Encadré ambre permanent (confidentialité des alias).
        DrawAmberNote(Strings.ExportAliasNote);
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

    /// <summary>Encadré ambre (fond #3A2C10, texte #FFDF9B) autour d'un texte long.</summary>
    private static void DrawAmberNote(string text)
    {
        var s = ImGuiHelpers.GlobalScale;
        var padding = 8f * s;
        var width = ImGui.GetContentRegionAvail().X;
        var textSize = ImGui.CalcTextSize(text, false, width - 2f * padding);
        var pos = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(pos, pos + textSize + new Vector2(2f * padding, 2f * padding),
            ImGui.GetColorU32(UiColors.InterruptedBackground), 4f * s);
        ImGui.SetCursorScreenPos(pos + new Vector2(padding, padding));
        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.InterruptedText);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 2f * padding);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
        // Reserve la hauteur totale de l'encadré.
        ImGui.SetCursorScreenPos(pos + new Vector2(0f, textSize.Y + 2f * padding));
        ImGui.Dummy(new Vector2(width, 0f));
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
                    {
                        _error = Strings.ExportSceneDeletedError;
                        return;
                    }
                    // Découpe de l'aperçu Markdown UNE fois, au changement de résultat
                    // (le texte brut EST l'aperçu Markdown ; l'aperçu HTML mis en forme
                    // vient du use case, construit depuis le PreparedExport — lot 8.5).
                    var (lines, truncated) = ExportWindowModel.PreviewLines(result.Text);
                    _previewText = string.Join("\n", lines);
                    _previewTruncated = truncated;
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

    // ---------------------------------------------------------------- Résultat

    private void DrawResultArea()
    {
        // Copie locale : l'état ne doit pas être relu entre le Push et le Pop.
        var generating = _generating;
        if (generating)
            ImGui.TextUnformatted(Strings.ExportGeneratingLabel);

        if (_result is not { } result)
            return;

        if (!result.HasVisibleLines)
        {
            ImGui.TextUnformatted(Strings.ExportNoVisibleLines);
            return;
        }

        // Pendant une génération, l'ancien aperçu reste visible, grisé.
        if (generating)
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 0.45f);
        try
        {
            if (_format == ExportFormat.Discord)
                DrawDiscordBlocks(result);
            else if (_format == ExportFormat.Html)
                DrawHtmlPreview(result);
            else
                DrawTextPreview();
        }
        finally
        {
            if (generating)
                ImGui.PopStyleVar();
        }
    }

    /// <summary>
    /// Aperçu HTML MIS EN FORME (lot 8.5) : éléments construits dans le use case
    /// depuis le PreparedExport, rendus par ExportHtmlPreviewView (proche de la
    /// page). Plus de Markdown brut ni de mention « navigateur ».
    /// </summary>
    private void DrawHtmlPreview(PreparedSceneExport result)
    {
        var preview = result.HtmlPreview;
        if (preview is null)
            return;

        ImGui.TextUnformatted(preview.Truncated
            ? Strings.ExportPreviewTruncatedLabel
            : Strings.ExportPreviewLabel);

        ImGui.BeginChild("##export_html_preview", Vector2.Zero, false,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        // Largeur mesurée DANS le child (AlwaysVerticalScrollbar : elle ne change pas).
        var width = ImGui.GetContentRegionAvail().X;
        if (width > 0)
            _htmlPreviewView.Draw(preview, width, ImGui.GetWindowHeight());
        ImGui.EndChild();
    }

    private void DrawTextPreview()
    {
        if (_previewTruncated)
            ImGui.TextUnformatted(Strings.ExportPreviewLimited);

        ImGui.BeginChild("##export_preview", Vector2.Zero, false,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        // Retour à la ligne sur toute la largeur disponible. TextUnformatted :
        // le texte n'est JAMAIS interprété comme un format ImGui.
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
        ImGui.TextUnformatted(_previewText);
        ImGui.PopTextWrapPos();
        ImGui.EndChild();
    }

    private void DrawDiscordBlocks(PreparedSceneExport result)
    {
        var blocks = result.DiscordBlocks;
        if (blocks.Count == 0)
            return;

        ImGui.TextUnformatted(ExportWindowModel.BlocksToCopyLabel(blocks.Count));

        var firstUncopied = ExportWindowModel.FirstUncopiedBlock(blocks.Count, _copiedBlocks);
        var disabled = _generating || _saving || _pendingOverwritePath is not null;

        ImGui.BeginChild("##export_blocks", Vector2.Zero, false,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var padX = 10f * s;
        var padY = 8f * s;
        var gap = 6f * s;
        for (var i = 0; i < blocks.Count; i++)
        {
            var index = i;
            var copied = _copiedBlocks.Contains(index);
            var highlight = firstUncopied == index;
            var buttonLabel = copied ? Strings.ExportRecopyButton : Strings.ExportCopyButton;

            // Ligne avec marge intérieure 10 x 8 (fond compris) et 6 px entre les lignes.
            var rowPos = ImGui.GetCursorScreenPos();
            var rowWidth = ImGui.GetContentRegionAvail().X;
            var rowH = ImGui.GetFrameHeight() + 2f * padY;
            var background = highlight ? UiColors.RowHoverBackground : UiColors.ColumnBackground;
            ImGui.GetWindowDrawList().AddRectFilled(rowPos,
                rowPos + new Vector2(rowWidth, rowH),
                ImGui.GetColorU32(background), 4f * s);

            // Contenu DANS la marge intérieure.
            ImGui.SetCursorScreenPos(rowPos + new Vector2(padX, padY));

            // Index « 3 / 6 » puis début du texte (marques de mise en forme retirées).
            var indexLabel = string.Format(Strings.ExportBlockIndexLabel, index + 1, blocks.Count);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(indexLabel);
            ImGui.SameLine();

            var copiedWidth = copied
                ? ImGui.CalcTextSize(Strings.ExportCopiedLabel).X + style.ItemSpacing.X
                : 0f;
            var buttonWidth = UiTheme.MeasureButtonsWidth(buttonLabel);
            var rightWidth = copiedWidth + buttonWidth + padX; // marge droite comprise
            var indexWidth = ImGui.CalcTextSize(indexLabel).X;
            var previewMax = rowWidth - 2f * padX - indexWidth - copiedWidth - buttonWidth
                - 3f * style.ItemSpacing.X;
            var preview = ExportWindowModel.BlockPreview(blocks[index]);
            ImGui.TextUnformatted(MainWindowModel.FitText(preview,
                previewMax > 20f ? previewMax : 20f, t => ImGui.CalcTextSize(t).X));

            // À droite : marque « Copié » verte puis le bouton.
            UiTheme.AlignRight(rightWidth);
            if (copied)
            {
                ImGui.TextColored(UiColors.CopiedGreen, Strings.ExportCopiedLabel);
                ImGui.SameLine();
            }

            ImGui.BeginDisabled(disabled);
            if (highlight)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
            }
            if (ImGui.Button(buttonLabel + "##export_blk_" + index))
            {
                ImGui.SetClipboardText(blocks[index]);
                _copiedBlocks.Add(index);
                _success = Strings.ExportCopiedMessage;
                _error = null;
            }
            if (highlight)
                ImGui.PopStyleColor(3);
            ImGui.EndDisabled();

            // Curseur pour la ligne suivante : sous le fond, plus l'espace de 6 px.
            ImGui.SetCursorScreenPos(rowPos + new Vector2(0f, rowH + gap));
        }
        ImGui.EndChild();
    }

    // ---------------------------------------------------------------- Bande d'écrasement

    private void DrawOverwriteBand()
    {
        var s = ImGuiHelpers.GlobalScale;
        var path = _pendingOverwritePath!;
        var height = ImGui.GetFrameHeight() + 16f * s;

        // Marge intérieure 12 x 8 poussée AVANT le BeginChild (comme le bandeau de
        // la fenêtre principale) : sans elle, le child hérite de 16 x 12 et son
        // contenu est trop bas.
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.InterruptedBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * s);
        ImGui.BeginChild("##export_overwrite", new Vector2(0, height), true,
            ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar);
        ImGui.PopStyleColor();

        var label = string.Format(Strings.ExportOverwriteBandLabel, Path.GetFileName(path));
        var buttonsWidth = UiTheme.MeasureButtonsWidth(Strings.ExportOverwriteCancel, Strings.ExportOverwriteConfirm);
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.InterruptedText);
        ImGui.TextUnformatted(MainWindowModel.FitText(label,
            ImGui.GetContentRegionAvail().X - buttonsWidth - ImGui.GetStyle().ItemSpacing.X,
            t => ImGui.CalcTextSize(t).X));
        ImGui.PopStyleColor();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(path); // chemin complet au survol

        UiTheme.AlignRight(buttonsWidth);
        if (ImGui.Button(Strings.ExportOverwriteCancel))
        {
            _pendingOverwritePath = null;
            _pendingOverwriteContent = null;
        }
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportOverwriteConfirm))
        {
            var confirmedPath = _pendingOverwritePath;
            var content = _pendingOverwriteContent!;
            _pendingOverwritePath = null;
            _pendingOverwriteContent = null;
            StartSaveAsync(confirmedPath!, content);
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    // ---------------------------------------------------------------- Pied de fenêtre

    private void DrawFooter()
    {
        var result = _result;
        var hasVisible = result?.HasVisibleLines == true;
        var disabled = _generating || _saving || !hasVisible || _pendingOverwritePath is not null;
        var isDiscord = _format == ExportFormat.Discord;
        var saveLabel = isDiscord ? Strings.ExportSaveTxtButton : Strings.ExportSaveAsButton;
        var rightWidth = isDiscord
            ? UiTheme.MeasureButtonsWidth(saveLabel)
            : UiTheme.MeasureButtonsWidth(Strings.ExportCopyButton, saveLabel);

        // À gauche : compteur Discord puis message (succès ou erreur).
        var leftWidth = ImGui.GetContentRegionAvail().X - rightWidth - ImGui.GetStyle().ItemSpacing.X;
        var drewLeft = false;
        if (isDiscord && result is { DiscordBlocks.Count: > 0 })
        {
            var countLabel = ExportWindowModel.CopiedCountLabel(_copiedBlocks.Count, result.DiscordBlocks.Count);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(countLabel);
            leftWidth -= ImGui.CalcTextSize(countLabel).X + ImGui.GetStyle().ItemSpacing.X;
            ImGui.SameLine();
            drewLeft = true;
        }
        var message = _error ?? _success;
        if (message is not null)
        {
            ImGui.AlignTextToFramePadding();
            DrawEllipsized(message, leftWidth > 40f ? leftWidth : 40f,
                _error is not null ? UiColors.Error : UiColors.CellDimText, message);
            drewLeft = true;
        }

        // À droite : les boutons. SANS élément dessiné à gauche, commencer une
        // NOUVELLE ligne à droite (AlignRight et son SameLine remonteraient sur
        // la ligne de la zone de résultat ou de la bande ambre).
        if (drewLeft)
            UiTheme.AlignRight(rightWidth);
        else
            UiTheme.AlignRightNewLine(rightWidth);
        ImGui.BeginDisabled(disabled);
        if (!isDiscord)
        {
            if (ImGui.Button(Strings.ExportCopyButton))
            {
                ImGui.SetClipboardText(result!.Text);
                _success = Strings.ExportCopiedMessage;
                _error = null;
            }
            ImGui.SameLine();
        }
        // Bouton principal rouge foncé (un seul par écran) : l'enregistrement.
        // En Discord, le bouton principal est le « Copier » du premier bloc non copié.
        if (!isDiscord)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        }
        if (ImGui.Button(saveLabel))
            StartSave(result!);
        if (!isDiscord)
            ImGui.PopStyleColor(3);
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
            // Rouvrir si la fenêtre a été fermée pendant le choix du fichier :
            // sinon la demande est invisible et rien n'est enregistré.
            IsOpen = true;
            return;
        }
        StartSaveAsync(path, content);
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
                    _success = string.Format(Strings.ExportSavedFileLabel, Path.GetFileName(path));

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

    // ---------------------------------------------------------------- Texte coupé

    /// <summary>
    /// Texte coupé par « … » s'il dépasse la largeur (MainWindowModel.FitText,
    /// fonction commune avec protection des emojis), complet au survol (tooltip).
    /// </summary>
    private static void DrawEllipsized(string text, float maxWidth, Vector4 color, string tooltip)
    {
        var shown = MainWindowModel.FitText(text, maxWidth, t => ImGui.CalcTextSize(t).X);
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
        if (shown.Length != text.Length && ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
    }
}
