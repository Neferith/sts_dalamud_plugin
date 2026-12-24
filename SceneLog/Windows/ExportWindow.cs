using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Di;
using SceneLog.Domain.Export;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.IO;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre d'export d'une scène — VUE au sens de l'architecture : elle dessine
/// l'état du view model et appelle ses actions. Pas de use case, pas de Task.Run,
/// pas de règle métier. Elle garde le dialogue de fichiers, le presse-papiers et
/// l'état purement graphique (cache de hauteurs de l'aperçu HTML).
///
/// Une seule instance qui change de scène. À chaque ouverture, un NOUVEAU
/// <see cref="ExportViewModel"/> est créé par la factory et l'ancien est libéré ;
/// les choix du joueur et l'enregistrement vivent dans <see cref="ExportSession"/>,
/// partagée. Fermer la fenêtre ne libère pas le view model : le plugin libère la
/// fenêtre (donc le view model) à la fermeture du plugin, avant le writer.
///
/// Le dialogue Dalamud ne confirme PAS l'écrasement : une bande ambre dans la
/// fenêtre le fait (via la session), et l'événement OverwriteRequested rouvre la
/// fenêtre si elle a été fermée pendant le choix du fichier. Changer de scène ou
/// d'option n'efface pas la demande d'écrasement (elle vit dans la session, avec
/// son contenu et son chemin). Succès et erreurs affichés ici ; jamais le contenu
/// dans le log.
/// </summary>
public sealed class ExportWindow : Window, IDisposable
{
    private readonly IViewModelFactory _viewModelFactory;
    private readonly ExportSession _session;
    private readonly FileDialogManager _fileDialogManager;
    private readonly ExportHtmlPreviewView _htmlPreviewView = new();

    private ExportViewModel? _viewModel;

    /// <summary>Initialise une nouvelle instance de la fenêtre d'export.</summary>
    /// <remarks>
    /// Pas de facteur ImGuiHelpers.GlobalScale ici : Window l'applique DÉJÀ à Size et
    /// SizeConstraints (WindowHost.cs). Le facteur ne sert que pour les tailles dans Draw().
    /// </remarks>
    public ExportWindow(IViewModelFactory viewModelFactory, ExportSession session, FileDialogManager fileDialogManager)
        : base(Strings.ExportWindowTitle)
    {
        _viewModelFactory = viewModelFactory;
        _session = session;
        _fileDialogManager = fileDialogManager;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(980, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
        // Fond presque opaque : on ne lit plus les autres fenêtres à travers.
        BgAlpha = 0.97f;

        // Une demande d'écrasement rouvre la fenêtre si elle a été fermée pendant
        // le choix du fichier — sinon la demande est invisible et rien n'est enregistré.
        _session.OverwriteRequested += OnOverwriteRequested;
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

    /// <summary>
    /// Ouvre la fenêtre sur une scène : libère l'ancien view model, en crée un
    /// nouveau par la factory et le démarre. La demande d'écrasement en attente
    /// n'est PAS effacée : elle vit dans la session, avec son contenu et son chemin.
    /// </summary>
    public void OpenScene(Guid sceneId, string title)
    {
        _viewModel?.Dispose();
        _viewModel = _viewModelFactory.MakeExportViewModel(sceneId, title);
        _viewModel.Start();
        IsOpen = true;
    }

    /// <summary>
    /// Libère la fenêtre : désabonne la session et libère le view model courant.
    /// Appelée par le plugin à la fermeture, avant le writer. Fermer la fenêtre
    /// (IsOpen = false) ne libère RIEN.
    /// </summary>
    public void Dispose()
    {
        _session.OverwriteRequested -= OnOverwriteRequested;
        _viewModel?.Dispose();
        _viewModel = null;
    }

    private void OnOverwriteRequested() => IsOpen = true;

    /// <inheritdoc/>
    public override void Draw()
    {
        // Thème commun : poussé autour de tout le contenu, retiré quoi qu'il arrive.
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
        if (_viewModel is not { } vm)
            return;

        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var frameH = ImGui.GetFrameHeight();

        // Titre en haut : titre PRÉPARÉ (alias remplacés) dès qu'il est disponible.
        var title = vm.Title;
        DrawEllipsized(title, ImGui.GetContentRegionAvail().X, UiColors.CellTitleText, title);

        // Réserve du pied (une ligne de boutons) et de la bande d'écrasement.
        var footerH = frameH + style.ItemSpacing.Y;
        var bandH = _session.HasPendingOverwrite ? frameH + 16f * s + style.ItemSpacing.Y : 0f;
        var bodyH = ImGui.GetContentRegionAvail().Y - footerH - bandH;
        if (bodyH < 100f * s)
            bodyH = 100f * s;

        // Panneau de réglages à gauche (250 px, fond #1B1B1E, défilant).
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        ImGui.BeginChild("##export_settings", new Vector2(250f * s, bodyH), true,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        ImGui.PopStyleColor();
        DrawSettings(vm);
        ImGui.EndChild();

        ImGui.SameLine();

        // Résultat à droite.
        ImGui.BeginChild("##export_result", new Vector2(0, bodyH), false);
        DrawResultArea(vm);
        ImGui.EndChild();

        if (_session.HasPendingOverwrite)
            DrawOverwriteBand();

        DrawFooter(vm);
    }

    // ---------------------------------------------------------------- Réglages

    private void DrawSettings(ExportViewModel vm)
    {
        ImGui.TextUnformatted(Strings.ExportFormatLabel);
        if (UiTheme.Radio("##export_fmt_html", Strings.ExportFormatHtml, vm.Format == ExportFormat.Html))
            vm.ChangeFormat(ExportFormat.Html);
        if (UiTheme.Radio("##export_fmt_discord", Strings.ExportFormatDiscord, vm.Format == ExportFormat.Discord))
            vm.ChangeFormat(ExportFormat.Discord);
        if (UiTheme.Radio("##export_fmt_markdown", Strings.ExportFormatMarkdown, vm.Format == ExportFormat.Markdown))
            vm.ChangeFormat(ExportFormat.Markdown);

        ImGui.Separator();

        ImGui.TextUnformatted(Strings.ExportStyleLabel);
        if (UiTheme.Radio("##export_style_narrative", Strings.ExportStyleNarrative, vm.Style == ExportStyle.Narrative))
            vm.ChangeStyle(ExportStyle.Narrative);
        if (UiTheme.Radio("##export_style_journal", Strings.ExportStyleJournal, vm.Style == ExportStyle.Journal))
            vm.ChangeStyle(ExportStyle.Journal);

        ImGui.Separator();

        ImGui.TextUnformatted(Strings.ExportContentLabel);
        var header = vm.IncludeHeader;
        if (ImGui.Checkbox(Strings.ExportHeaderLabel, ref header))
            vm.SetIncludeHeader(header);
        var world = vm.IncludeWorld;
        if (ImGui.Checkbox(Strings.ExportWorldLabel, ref world))
            vm.SetIncludeWorld(world);

        ImGui.Separator();

        // Encadré ambre permanent (confidentialité des alias).
        DrawAmberNote(Strings.ExportAliasNote);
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

    // ---------------------------------------------------------------- Résultat

    private void DrawResultArea(ExportViewModel vm)
    {
        // Copie locale : l'état ne doit pas être relu entre le Push et le Pop.
        var generating = vm.IsGenerating;
        if (generating)
            ImGui.TextUnformatted(Strings.ExportGeneratingLabel);

        if (vm.Result is not { } result)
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
            if (vm.Format == ExportFormat.Discord)
                DrawDiscordBlocks(vm, result);
            else if (vm.Format == ExportFormat.Html)
                DrawHtmlPreview(result);
            else
                DrawTextPreview(vm);
        }
        finally
        {
            if (generating)
                ImGui.PopStyleVar();
        }
    }

    /// <summary>
    /// Aperçu HTML mis en forme : éléments construits dans le use case depuis la
    /// préparation, rendus par ExportHtmlPreviewView (proche de la page).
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

    private void DrawTextPreview(ExportViewModel vm)
    {
        if (vm.MarkdownPreviewTruncated)
            ImGui.TextUnformatted(Strings.ExportPreviewLimited);

        ImGui.BeginChild("##export_preview", Vector2.Zero, false,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        // Retour à la ligne sur toute la largeur disponible. TextUnformatted :
        // le texte n'est JAMAIS interprété comme un format ImGui.
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
        ImGui.TextUnformatted(vm.MarkdownPreviewText);
        ImGui.PopTextWrapPos();
        ImGui.EndChild();
    }

    private void DrawDiscordBlocks(ExportViewModel vm, PreparedSceneExport result)
    {
        var blocks = result.DiscordBlocks;
        if (blocks.Count == 0)
            return;

        ImGui.TextUnformatted(ExportWindowModel.BlocksToCopyLabel(blocks.Count));

        var firstUncopied = vm.FirstUncopiedBlock;
        var disabled = !vm.CanCopyBlock;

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
            var copied = vm.IsBlockCopied(index);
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
                vm.MarkBlockCopied(index);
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
        var path = _session.PendingOverwritePath!;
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
            _session.CancelOverwrite();
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportOverwriteConfirm))
            _session.ConfirmOverwrite();
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    // ---------------------------------------------------------------- Pied de fenêtre

    private void DrawFooter(ExportViewModel vm)
    {
        var result = vm.Result;
        var isDiscord = vm.Format == ExportFormat.Discord;
        var saveLabel = isDiscord ? Strings.ExportSaveTxtButton : Strings.ExportSaveAsButton;
        var rightWidth = isDiscord
            ? UiTheme.MeasureButtonsWidth(saveLabel)
            : UiTheme.MeasureButtonsWidth(Strings.ExportCopyButton, saveLabel);

        // À gauche : compteur Discord puis message (succès ou erreur).
        var leftWidth = ImGui.GetContentRegionAvail().X - rightWidth - ImGui.GetStyle().ItemSpacing.X;
        var drewLeft = false;
        if (isDiscord && result is { DiscordBlocks.Count: > 0 })
        {
            var countLabel = ExportWindowModel.CopiedCountLabel(vm.CopiedBlockCount, result.DiscordBlocks.Count);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(countLabel);
            leftWidth -= ImGui.CalcTextSize(countLabel).X + ImGui.GetStyle().ItemSpacing.X;
            ImGui.SameLine();
            drewLeft = true;
        }
        var message = vm.Message;
        if (message is not null)
        {
            ImGui.AlignTextToFramePadding();
            DrawEllipsized(message, leftWidth > 40f ? leftWidth : 40f,
                vm.IsMessageError ? UiColors.Error : UiColors.CellDimText, message);
            drewLeft = true;
        }

        // À droite : les boutons. SANS élément dessiné à gauche, commencer une
        // NOUVELLE ligne à droite (AlignRight et son SameLine remonteraient sur
        // la ligne de la zone de résultat ou de la bande ambre).
        if (drewLeft)
            UiTheme.AlignRight(rightWidth);
        else
            UiTheme.AlignRightNewLine(rightWidth);

        if (!isDiscord)
        {
            ImGui.BeginDisabled(!vm.CanCopyBlock);
            if (ImGui.Button(Strings.ExportCopyButton))
            {
                ImGui.SetClipboardText(result!.Text);
                vm.NotifyCopied();
            }
            ImGui.EndDisabled();
            ImGui.SameLine();

            // Bouton principal rouge foncé (un seul par écran) : l'enregistrement.
            // En Discord, le bouton principal est le « Copier » du premier bloc non copié.
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        }
        ImGui.BeginDisabled(!vm.CanExport);
        if (ImGui.Button(saveLabel))
            StartSave(vm, result!);
        ImGui.EndDisabled();
        if (!isDiscord)
            ImGui.PopStyleColor(3);
    }

    // ---------------------------------------------------------------- Enregistrement

    /// <summary>
    /// Ouvre le dialogue d'enregistrement. Le contenu enregistré est celui AFFICHÉ
    /// au moment du clic : il est capturé ici et passé à la session, qui le
    /// conserve même si la scène ou une option change pendant le dialogue.
    /// </summary>
    private void StartSave(ExportViewModel vm, PreparedSceneExport result)
    {
        var content = result.Text;
        var fileName = result.FileName;
        var extension = Path.GetExtension(fileName);

        // Nom COMPLET, extension comprise, comme nom par défaut : avec les filtres
        // à accolades, le dialogue Dalamud n'ajoute JAMAIS l'extension.
        // (Un filtre simple « .html » couperait le nom au dernier point.)
        _fileDialogManager.SaveFileDialog(
            Strings.ExportDialogTitle,
            Filters(vm.Format),
            fileName,
            extension,
            (isOk, path) =>
            {
                // Annuler le dialogue : aucun message d'erreur.
                if (!isOk || string.IsNullOrEmpty(path))
                    return;
                _session.OnPathChosen(path, content, extension);
            },
            _session.StartDirectory);
    }

    private static string Filters(ExportFormat format) => format switch
    {
        ExportFormat.Markdown => "Markdown (*.md){.md}",
        ExportFormat.Html => "HTML (*.html){.html}",
        _ => "Texte (*.txt){.txt}",
    };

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
