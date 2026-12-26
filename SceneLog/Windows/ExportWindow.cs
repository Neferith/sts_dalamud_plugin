using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Utility;
using SceneLog.Di;
using SceneLog.Domain.Export;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.IO;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Vue d'export qui dessine le view model et conserve le dialogue, le presse-papiers et les caches graphiques.</summary>
/// <remarks>Chaque ouverture crée un view model ; les choix et demandes d'écrasement sont partagés par ExportSession. Le plugin libère la fenêtre avant le writer et le contenu n'est jamais journalisé.</remarks>
public sealed class ExportWindow : SceneLogWindow, IDisposable
{
    private readonly IViewModelFactory _viewModelFactory;
    private readonly ExportSession _session;
    private readonly FileDialogManager _fileDialogManager;
    private readonly ExportHtmlPreviewView _htmlPreviewView = new();

    private ExportViewModel? _viewModel;

    /// <summary>Initialise une nouvelle instance de la fenêtre d'export.</summary>
    /// <remarks>Window applique déjà ImGuiHelpers.GlobalScale à Size et SizeConstraints ; le facteur ne sert que dans Draw.</remarks>
    public ExportWindow(IViewModelFactory viewModelFactory, ExportSession session, FileDialogManager fileDialogManager)
        : base(Strings.ExportWindowTitle, new Vector2(620, 420), new Vector2(980, 660))
    {
        _viewModelFactory = viewModelFactory;
        _session = session;
        _fileDialogManager = fileDialogManager;

        // Rouvrir la fenêtre pour rendre la demande d'écrasement visible.
        _session.OverwriteRequested += OnOverwriteRequested;
    }

    /// <summary>Crée et démarre un nouveau view model sans effacer la demande d'écrasement portée par la session.</summary>
    public void OpenScene(Guid sceneId, string title)
    {
        _viewModel?.Dispose();
        _viewModel = _viewModelFactory.MakeExportViewModel(sceneId, title);
        _viewModel.Start();
        IsOpen = true;
    }

    /// <summary>Désabonne la session et libère le view model. Fermer la fenêtre ne le libère pas ; le plugin appelle Dispose avant le writer.</summary>
    public void Dispose()
    {
        _session.OverwriteRequested -= OnOverwriteRequested;
        _viewModel?.Dispose();
        _viewModel = null;
    }

    private void OnOverwriteRequested() => IsOpen = true;

    /// <inheritdoc/>
    protected override void DrawContent()
    {
        if (_viewModel is not { } vm)
            return;

        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var frameH = ImGui.GetFrameHeight();

        var title = vm.Title;
        DrawEllipsized(title, ImGui.GetContentRegionAvail().X, UiColors.CellTitleText, title);

        var footerH = frameH + style.ItemSpacing.Y;
        var bandH = _session.HasPendingOverwrite ? frameH + 16f * s + style.ItemSpacing.Y : 0f;
        var bodyH = ImGui.GetContentRegionAvail().Y - footerH - bandH;
        if (bodyH < 100f * s)
            bodyH = 100f * s;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        ImGui.BeginChild("##export_settings", new Vector2(250f * s, bodyH), true,
            ImGuiWindowFlags.AlwaysVerticalScrollbar);
        ImGui.PopStyleColor();
        DrawSettings(vm);
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("##export_result", new Vector2(0, bodyH), false);
        DrawResultArea(vm);
        ImGui.EndChild();

        if (_session.HasPendingOverwrite)
            DrawOverwriteBand();

        DrawFooter(vm);
    }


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

        // Rappeler en permanence la confidentialité des alias.
        DrawAmberNote(Strings.ExportAliasNote);
    }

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
        // Réserve la hauteur totale de l'encadré.
        ImGui.SetCursorScreenPos(pos + new Vector2(0f, textSize.Y + 2f * padding));
        ImGui.Dummy(new Vector2(width, 0f));
    }


    private void DrawResultArea(ExportViewModel vm)
    {
        // Ne pas relire l'état entre le Push et le Pop.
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

        // Pendant une génération, conserver l'ancien aperçu visible en grisé.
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
        // Mesurer dans le child ; la barre verticale permanente stabilise la largeur.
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
        // TextUnformatted évite toute interprétation du texte comme format ImGui.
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

            var rowPos = ImGui.GetCursorScreenPos();
            var rowWidth = ImGui.GetContentRegionAvail().X;
            var rowH = ImGui.GetFrameHeight() + 2f * padY;
            var background = highlight ? UiColors.RowHoverBackground : UiColors.ColumnBackground;
            ImGui.GetWindowDrawList().AddRectFilled(rowPos,
                rowPos + new Vector2(rowWidth, rowH),
                ImGui.GetColorU32(background), 4f * s);

            ImGui.SetCursorScreenPos(rowPos + new Vector2(padX, padY));

            var indexLabel = string.Format(Strings.ExportBlockIndexLabel, index + 1, blocks.Count);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(indexLabel);
            ImGui.SameLine();

            var copiedWidth = copied
                ? ImGui.CalcTextSize(Strings.ExportCopiedLabel).X + style.ItemSpacing.X
                : 0f;
            var buttonWidth = UiTheme.MeasureButtonsWidth(buttonLabel);
            var rightWidth = copiedWidth + buttonWidth + padX;
            var indexWidth = ImGui.CalcTextSize(indexLabel).X;
            var previewMax = rowWidth - 2f * padX - indexWidth - copiedWidth - buttonWidth
                - 3f * style.ItemSpacing.X;
            var preview = ExportWindowModel.BlockPreview(blocks[index]);
            ImGui.TextUnformatted(DisplayText.FitText(preview,
                previewMax > 20f ? previewMax : 20f, t => ImGui.CalcTextSize(t).X));

            UiTheme.AlignRight(rightWidth);
            if (copied)
            {
                ImGui.TextColored(UiColors.CopiedGreen, Strings.ExportCopiedLabel);
                ImGui.SameLine();
            }

            ImGui.BeginDisabled(disabled);
            if (highlight)
            {
                UiTheme.PushMainButton();
            }
            if (ImGui.Button(buttonLabel + "##export_blk_" + index))
            {
                ImGui.SetClipboardText(blocks[index]);
                vm.MarkBlockCopied(index);
            }
            if (highlight)
                UiTheme.PopMainButton();
            ImGui.EndDisabled();

            ImGui.SetCursorScreenPos(rowPos + new Vector2(0f, rowH + gap));
        }
        ImGui.EndChild();
    }


    private void DrawOverwriteBand()
    {
        var s = ImGuiHelpers.GlobalScale;
        var path = _session.PendingOverwritePath!;
        var height = ImGui.GetFrameHeight() + 16f * s;

        // Pousser la marge avant BeginChild : sinon le child hérite du padding par défaut et son contenu est trop bas.
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.InterruptedBackground);
        UiTheme.BeginBox("##export_overwrite", height, border: true);
        ImGui.PopStyleColor();

        var label = string.Format(Strings.ExportOverwriteBandLabel, Path.GetFileName(path));
        var buttonsWidth = UiTheme.MeasureButtonsWidth(Strings.ExportOverwriteCancel, Strings.ExportOverwriteConfirm);
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.InterruptedText);
        ImGui.TextUnformatted(DisplayText.FitText(label,
            ImGui.GetContentRegionAvail().X - buttonsWidth - ImGui.GetStyle().ItemSpacing.X,
            t => ImGui.CalcTextSize(t).X));
        ImGui.PopStyleColor();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(path);

        UiTheme.AlignRight(buttonsWidth);
        if (ImGui.Button(Strings.ExportOverwriteCancel))
            _session.CancelOverwrite();
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportOverwriteConfirm))
            _session.ConfirmOverwrite();
        UiTheme.EndBox();
    }


    private void DrawFooter(ExportViewModel vm)
    {
        var result = vm.Result;
        var isDiscord = vm.Format == ExportFormat.Discord;
        var saveLabel = isDiscord ? Strings.ExportSaveTxtButton : Strings.ExportSaveAsButton;
        var rightWidth = isDiscord
            ? UiTheme.MeasureButtonsWidth(saveLabel)
            : UiTheme.MeasureButtonsWidth(Strings.ExportCopyButton, saveLabel);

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

        // Sans élément à gauche, commencer une nouvelle ligne : AlignRight et SameLine remonteraient sur la zone précédente.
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

            // Un seul bouton principal par écran : enregistrement, ou copie du premier bloc en Discord.
            UiTheme.PushMainButton();
        }
        ImGui.BeginDisabled(!vm.CanExport);
        if (ImGui.Button(saveLabel))
            StartSave(vm, result!);
        ImGui.EndDisabled();
        if (!isDiscord)
            UiTheme.PopMainButton();
    }


    /// <summary>Capture le contenu affiché au clic pour que la session le conserve pendant le dialogue.</summary>
    private void StartSave(ExportViewModel vm, PreparedSceneExport result)
    {
        var content = result.Text;
        var fileName = result.FileName;
        var extension = Path.GetExtension(fileName);

        // Fournir le nom complet, extension comprise : les filtres à accolades empêchent Dalamud de l'ajouter ; un filtre simple couperait au dernier point.
        _fileDialogManager.SaveFileDialog(
            Strings.ExportDialogTitle,
            Filters(vm.Format),
            fileName,
            extension,
            (isOk, path) =>
            {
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


    /// <summary>Coupe le texte avec protection des emojis et affiche le texte complet au survol.</summary>
    private static void DrawEllipsized(string text, float maxWidth, Vector4 color, string tooltip)
    {
        var shown = DisplayText.FitText(text, maxWidth, t => ImGui.CalcTextSize(t).X);
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
        if (shown.Length != text.Length && ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
    }
}
