using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Services;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Onglet Aperçu : identité, histoire et certifications.</summary>
internal sealed class OverviewTab
{
    private const string BusyReason = "Opération en cours.";
    private const string CancelLabel = "Annuler";
    private const string SaveLabel = "Enregistrer";
    private const string AddLabel = "Ajouter…";
    private const string RemoveLabel = "Retirer";
    private const float LabelWidth = 150f;
    private const float ChoiceWidth = 200f;
    private const float CounterWidth = 120f;
    private const int NameMaxLength = 64;
    private const int HistoireMaxLength = 4096;
    private const int MinReputation = -5;
    private const int MaxReputation = 10;
    private const int MaxSkillPoints = 999;

    private static readonly RankKey[] Ranks = Enum.GetValues<RankKey>();
    private static readonly string[] RankLabels = Ranks.Select(key => Rank.Get(key).Label).ToArray();

    private readonly Plugin _plugin;
    private readonly CertificationPopup _certificationPopup;
    private readonly FileDialogManager _fileDialog = new();
    private string? _portraitError;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal OverviewTab(Plugin plugin)
    {
        _plugin = plugin;
        _certificationPopup = new CertificationPopup(plugin);
    }

    private Widgets Widgets => _plugin.Widgets;

    private bool IsBusy => _plugin.IsCharacterOperationRunning;

    /// <summary>Dessine l'onglet.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="draft">Brouillon en cours, ou null en lecture.</param>
    internal void Draw(Character character, CharacterDraft? draft)
    {
        if (draft is null)
        {
            DrawReading(character);
            return;
        }

        DrawFields(character, draft);
        if (draft.IsModified)
            DrawSaveBar(character, draft);
        SheetSection.DrawSeparator();
        DrawCertificationsEditor(character);
    }

    /// <summary>Dessine les fenêtres de l'onglet. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="character">Fiche affichée.</param>
    internal void DrawPopups(Character character)
    {
        _certificationPopup.Draw(character);
        _fileDialog.Draw();
    }

    // ------------------------------------------------------------------ Lecture

    private void DrawReading(Character character)
    {
        var width = ImGui.GetContentRegionAvail().X;

        SheetSection.DrawTitle(Widgets, "Histoire");
        if (string.IsNullOrWhiteSpace(character.Histoire))
            Widgets.ColoredText("Pas encore d'histoire.", UiColors.MutedText);
        else
            Widgets.WrappedText(character.Histoire, UiColors.Text, width);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "Passifs");
        DrawPassives(character);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "Connaissances");
        DrawKnowledge(character, width);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "Certifications");
        var certifications = character.GetOtherCertifications(_plugin.TraitRepository);
        if (certifications.Count == 0)
            Widgets.ColoredText("Aucune certification.", UiColors.MutedText);
        foreach (var certification in certifications)
            DrawCertification(certification);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "En main");
        DrawHand(character, "Main principale", character.MainHandItemId);
        DrawHand(character, "Main secondaire", character.OffHandItemId);
    }

    private void DrawPassives(Character character)
    {
        var passives = character.GetPassives(_plugin.TraitRepository);
        if (passives.Count == 0)
            Widgets.ColoredText("Aucun passif.", UiColors.MutedText);
        for (var i = 0; i < passives.Count; i++)
        {
            var traitId = passives[i];
            var trait = _plugin.TraitRepository.GetById(traitId);
            Widgets.ItemRow(
                "passive_" + traitId,
                new ItemRowContent(trait?.Name ?? traitId, trait?.Description.Trim() ?? string.Empty)
                {
                    Tags = character.HasCertificationForOriginTrait(traitId) ? [ItemRowTag.Certified] : [],
                },
                separated: i > 0);
        }
    }

    private void DrawKnowledge(Character character, float width)
    {
        var knowledge = character.GetKnowledge(_plugin.TraitRepository);
        if (knowledge.Count == 0)
            Widgets.ColoredText("Aucune connaissance certifiée.", UiColors.MutedText);
        else
            Widgets.WrappedText("Avantage sur : " + string.Join(", ", knowledge), UiColors.Text, width);
    }

    private void DrawCertification(Certification certification)
    {
        var grant = SheetTexts.CertificationGrant(
            certification, _plugin.TraitRepository, _plugin.AbilityRepository);
        var width = ImGui.GetContentRegionAvail().X;
        var right = ImGui.GetCursorPosX() + width;
        var grantWidth = Math.Min(ImGui.CalcTextSize(grant).X, width / 2f);

        Widgets.Star();
        ImGui.SameLine();
        Widgets.SingleLineText(
            certification.Name,
            UiColors.Text,
            right - grantWidth - ImGui.GetStyle().ItemSpacing.X - ImGui.GetCursorPosX());
        if (grant.Length == 0)
            return;

        ImGui.SameLine();
        ImGui.SetCursorPosX(right - grantWidth);
        Widgets.SingleLineText(grant, UiColors.LabelText, grantWidth);
    }

    private void DrawHand(Character character, string label, string? itemId)
        => SheetSection.DrawValue(
            Widgets, label, character.Inventory.Find(item => item.Id == itemId)?.Name, "Vide", LabelWidth);

    // ------------------------------------------------------------------ Modification

    private void DrawFields(Character character, CharacterDraft draft)
    {
        Widgets.RowLabel("Nom", LabelWidth);
        var name = draft.Name;
        if (Widgets.TextField("name", ref name, "Nom du personnage", ImGui.GetContentRegionAvail().X, NameMaxLength))
            draft.Name = name;

        Widgets.RowLabel("Race", LabelWidth);
        var race = draft.Race;
        if (Widgets.Select(
                "race",
                race.Label(),
                UiTheme.Scale(ChoiceWidth),
                Enum.GetValues<CharacterRace>().Select(value => (value, value.Label())),
                ref race))
            draft.Race = race;

        DrawJob(character, draft);

        Widgets.RowLabel("Rang", LabelWidth);
        var rank = Array.IndexOf(Ranks, draft.RankKey);
        if (Widgets.SegmentedChoice("rank", RankLabels, ref rank))
            draft.RankKey = Ranks[rank];

        Widgets.RowLabel("Réputation", LabelWidth);
        var reputation = draft.ReputationLevel;
        if (Widgets.Counter(
                "reputation",
                ref reputation,
                MinReputation,
                MaxReputation,
                level => SheetTexts.ReputationLevel(level).Text,
                CounterWidth))
            draft.ReputationLevel = reputation;

        Widgets.RowLabel("Points du MJ", LabelWidth);
        var points = draft.SkillPoints;
        if (Widgets.Counter("points", ref points, 0, MaxSkillPoints, valueWidth: CounterWidth))
            draft.SkillPoints = points;
        ImGui.SameLine();
        Widgets.RowText(SheetTexts.SpentPoints(_plugin.GetSkills(character).SpentPoints), UiColors.MutedText);

        Widgets.RowLabel("Avoirs", LabelWidth);
        var credits = draft.Credits;
        if (Widgets.Counter("credits", ref credits, 0, Character.MaxCompanyCredits, valueWidth: CounterWidth))
            draft.Credits = credits;
        ImGui.SameLine();
        Widgets.RowText("À signaler dans updates-rp.", UiColors.MutedText);

        DrawPortrait(character);

        Widgets.ColoredText("Histoire", UiColors.LabelText);
        var histoire = draft.Histoire;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, UiTheme.Scale(84f));
        if (Widgets.TextArea("histoire", ref histoire, size, HistoireMaxLength))
            draft.Histoire = histoire;
    }

    private void DrawJob(Character character, CharacterDraft draft)
    {
        Widgets.RowLabel("Job", LabelWidth);
        var fieldX = ImGui.GetCursorPosX();
        var jobId = draft.JobId;
        var preview = jobId is null ? "Aucun" : _plugin.JobRepository.GetById(jobId)?.Name ?? jobId;
        if (Widgets.Select(
                "job",
                preview,
                UiTheme.Scale(ChoiceWidth),
                _plugin.JobRepository.GetAll()
                    .Select(job => ((string?)job.Id, job.Name))
                    .Prepend((null, "Aucun")),
                ref jobId))
            draft.JobId = jobId;

        var newWeaponId = draft.JobId is null ? null : _plugin.JobRepository.GetById(draft.JobId)?.PrimaryWeaponId;
        string?[] warnings =
        [
            JobCompatibility.Describe(character, draft.JobId, _plugin.TraitRepository, _plugin.AbilityRepository),
            JobCompatibility.DescribePoints(
                draft.SkillPoints, _plugin.GetSkills(character), new CharacterSkills(character, newWeaponId)),
        ];
        foreach (var warning in warnings.OfType<string>())
        {
            ImGui.SetCursorPosX(fieldX);
            Widgets.WrappedText(warning, UiColors.Warning, ImGui.GetContentRegionAvail().X);
        }
    }

    private void DrawPortrait(Character character)
    {
        Widgets.RowLabel("Portrait", LabelWidth);
        var fieldX = ImGui.GetCursorPosX();
        if (Widgets.Button("Changer…", enabled: !IsBusy, disabledReason: BusyReason))
            ChoosePortrait(character.Id);
        ImGui.SameLine();
        Widgets.RowText(
            "PNG, JPG ou WebP, 5 Mo au plus", UiColors.MutedText, ImGui.GetContentRegionAvail().X);

        if (_portraitError is null)
            return;

        ImGui.SetCursorPosX(fieldX);
        Widgets.WrappedText(_portraitError, UiColors.Error, ImGui.GetContentRegionAvail().X);
    }

    private void ChoosePortrait(Guid characterId)
    {
        _portraitError = null;
        _fileDialog.OpenFileDialog(
            "Choisir un portrait",
            "Images{.png,.jpg,.jpeg,.webp}",
            (accepted, path) =>
            {
                if (!accepted || string.IsNullOrEmpty(path))
                    return;

                var upload = _plugin.UploadCharacterImage;
                var started = _plugin.CharacterEditor.TryRun(
                    characterId,
                    copy => PortraitUploader.UploadAsync(path, copy, upload),
                    () => _plugin.CharacterImages.Invalidate(characterId));
                if (!started)
                    _portraitError = "Un enregistrement était en cours. Choisissez à nouveau le portrait.";
            });
    }

    private void DrawSaveBar(Character character, CharacterDraft draft)
    {
        Widgets.Card("save_bar", UiTheme.Scale(56f), () =>
        {
            var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
            var saveX = right - Widgets.ButtonWidth(SaveLabel);
            var cancelX = saveX - ImGui.GetStyle().ItemSpacing.X - Widgets.ButtonWidth(CancelLabel);

            Widgets.RowText("Modifications non enregistrées", UiColors.Warning);
            ImGui.SameLine();
            ImGui.SetCursorPosX(cancelX);
            if (Widgets.Button(CancelLabel, ButtonKind.Ghost, enabled: !IsBusy, disabledReason: BusyReason))
                draft.Reset();
            ImGui.SameLine();
            ImGui.SetCursorPosX(saveX);
            if (Widgets.Button(
                    SaveLabel,
                    ButtonKind.Primary,
                    enabled: !IsBusy && draft.CanSave,
                    disabledReason: IsBusy ? BusyReason : "Donnez un nom au personnage."))
                Save(character.Id, draft);
        });
    }

    private void Save(Guid characterId, CharacterDraft draft)
    {
        var patch = draft.CreatePatch();
        var update = _plugin.UpdateCharacter;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            patch(copy);
            await update.ExecuteAsync(copy);
            return null;
        });
    }

    // ------------------------------------------------------------------ Certifications

    private void DrawCertificationsEditor(Character character)
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var addX = right - Widgets.ButtonWidth(AddLabel);

        Widgets.RowText("Certifications", UiColors.LabelText);
        ImGui.SameLine();
        Widgets.RowText(
            "Accordées par un officier, enregistrées au clic",
            UiColors.MutedText,
            addX - spacing - ImGui.GetCursorPosX());
        ImGui.SameLine();
        ImGui.SetCursorPosX(addX);
        if (Widgets.Button(AddLabel, enabled: !IsBusy, disabledReason: BusyReason))
            _certificationPopup.Open();
        SheetSection.EndTitle();

        var removeX = right - Widgets.ButtonWidth(RemoveLabel);
        foreach (var certification in character.Certifications)
        {
            ImGui.PushID(certification.Id);
            try
            {
                Widgets.AlignRow();
                Widgets.Star();
                ImGui.SameLine();
                Widgets.RowText(certification.Name, UiColors.Text, removeX - spacing - ImGui.GetCursorPosX());
                ImGui.SameLine();
                ImGui.SetCursorPosX(removeX);
                if (Widgets.Button(
                        RemoveLabel, ButtonKind.GhostDestructive, enabled: !IsBusy, disabledReason: BusyReason))
                    RemoveCertification(character.Id, certification.Id);
            }
            finally
            {
                ImGui.PopID();
            }
        }
    }

    private void RemoveCertification(Guid characterId, string certificationId)
    {
        var remove = _plugin.RemoveCertification;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await remove.ExecuteAsync(copy, certificationId);
            return null;
        });
    }
}
