using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Fenêtre d'ajout d'une certification.</summary>
internal sealed class CertificationPopup
{
    private const float LabelWidth = 130f;
    private const int NameMaxLength = 128;
    private const int MaxFreePoints = 9;

    private static readonly CertificationKind[] Kinds =
        [CertificationKind.Origin, CertificationKind.Knowledge, CertificationKind.Weapon];

    private static readonly string[] KindLabels = ["Origine", "Connaissance", "Arme"];

    private readonly Plugin _plugin;
    private readonly ModalPopup _modal = new("Nouvelle certification", "sts_new_certification");
    private CertificationDraft _draft = new();

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal CertificationPopup(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    /// <summary>Demande l'ouverture, avec des champs vides.</summary>
    internal void Open()
    {
        _draft = new CertificationDraft();
        _plugin.CharacterEditor.ClearError();
        _modal.Open();
    }

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="character">Fiche affichée.</param>
    internal void Draw(Character character)
    {
        var isBusy = _plugin.IsCharacterOperationRunning;
        if (_modal.Draw(isBusy, () => DrawContent(character.Id, isBusy)))
            Add(character.Id);
    }

    private bool DrawContent(Guid characterId, bool isBusy)
    {
        var width = UiTheme.Scale(ModalPopup.ContentWidth - LabelWidth);

        Widgets.RowLabel("Donne", LabelWidth);
        var kind = Array.IndexOf(Kinds, _draft.Kind);
        if (Widgets.SegmentedChoice("kind", KindLabels, ref kind, width))
            _draft.Kind = Kinds[kind];

        switch (_draft.Kind)
        {
            case CertificationKind.Knowledge:
                _draft.Topic = SelectTrait("Sujet", TraitCategory.Connaissance, _draft.Topic, width);
                DrawDetail(width);
                break;
            case CertificationKind.Weapon:
                DrawWeapon(width);
                DrawName(_draft.Weapon?.Name, width);
                break;
            default:
                _draft.Origin = SelectTrait("Trait d'origine", TraitCategory.Origine, _draft.Origin, width);
                DrawName(_draft.Origin?.Name, width);
                break;
        }

        var editor = _plugin.CharacterEditor;
        if (editor.Error is { } error && editor.ErrorCharacterId == characterId)
            Widgets.WrappedText(error, UiColors.Error, UiTheme.Scale(ModalPopup.ContentWidth));

        return _modal.DrawButtons(
            Widgets, "Ajouter", ButtonKind.Primary, isBusy, _draft.CanAdd, _draft.MissingReason);
    }

    private void DrawName(string? defaultName, float width)
    {
        Widgets.RowLabel("Nom", LabelWidth);
        var name = _draft.Name;
        if (Widgets.TextField("name", ref name, defaultName ?? "Nom de la certification", width, NameMaxLength))
            _draft.Name = name;
    }

    private void DrawDetail(float width)
    {
        Widgets.RowLabel("Limitée à", LabelWidth);
        var detail = _draft.Detail;
        if (Widgets.TextField("detail", ref detail, "Tout le sujet, ou « Eorzea »", width, NameMaxLength))
            _draft.Detail = detail;
    }

    private CertificationTarget? SelectTrait(
        string label, TraitCategory category, CertificationTarget? selected, float width)
    {
        Widgets.RowLabel(label, LabelWidth);
        return SelectTarget(
            "trait",
            "Aucun",
            _plugin.TraitRepository.GetByCategory(category).Select(trait => new CertificationTarget(trait.Id, trait.Name)),
            selected,
            width);
    }

    private CertificationTarget? SelectTarget(
        string id, string none, IEnumerable<CertificationTarget> targets, CertificationTarget? selected, float width)
    {
        Widgets.Select(
            id,
            selected?.Name ?? none,
            width,
            targets.Select(target => ((CertificationTarget?)target, target.Name)).Prepend((null, none)),
            ref selected);
        return selected;
    }

    private void DrawWeapon(float width)
    {
        Widgets.RowLabel("Arme", LabelWidth);
        _draft.Weapon = SelectTarget(
            "weapon",
            "Aucune",
            _plugin.AbilityRepository.GetWeapons().Select(ability => new CertificationTarget(ability.Id, ability.Name)),
            _draft.Weapon,
            width);
        if (_draft.Weapon is null)
            return;

        Widgets.RowLabel("Points offerts", LabelWidth);
        var points = _draft.FreePoints;
        if (Widgets.Counter("points", ref points, 1, MaxFreePoints))
            _draft.FreePoints = points;
    }

    private void Add(Guid characterId)
    {
        var add = _plugin.AddCertification;
        var certification = _draft.Create();
        _plugin.CharacterEditor.TryRun(
            characterId,
            async copy =>
            {
                await add.ExecuteAsync(
                    copy,
                    certification.Name,
                    certification.LinkedOriginTraitId,
                    certification.LinkedAbilityId,
                    certification.FreePoints);
                return null;
            },
            _modal.Close);
    }
}
