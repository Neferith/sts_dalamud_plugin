using System;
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

        Widgets.RowLabel("Nom", LabelWidth);
        var name = _draft.Name;
        if (Widgets.TextField("name", ref name, "Nom de la certification", width, NameMaxLength))
            _draft.Name = name;

        Widgets.RowLabel("Trait d'origine", LabelWidth);
        var traitId = _draft.OriginTraitId;
        var traits = _plugin.TraitRepository;
        if (Widgets.Select(
                "origin",
                traitId is null ? "Aucun" : traits.GetById(traitId)?.Name ?? traitId,
                width,
                traits.GetByCategory(TraitCategory.Origine)
                    .Select(trait => ((string?)trait.Id, trait.Name))
                    .Prepend((null, "Aucun")),
                ref traitId))
            _draft.OriginTraitId = traitId;

        Widgets.RowLabel("Arme", LabelWidth);
        var weaponId = _draft.WeaponAbilityId;
        var abilities = _plugin.AbilityRepository;
        if (Widgets.Select(
                "weapon",
                weaponId is null ? "Aucune" : abilities.GetById(weaponId)?.Name ?? weaponId,
                width,
                abilities.GetWeapons()
                    .Select(ability => ((string?)ability.Id, ability.Name))
                    .Prepend((null, "Aucune")),
                ref weaponId))
            _draft.WeaponAbilityId = weaponId;

        if (weaponId is not null)
        {
            Widgets.RowLabel("Points offerts", LabelWidth);
            var points = _draft.FreePoints;
            if (Widgets.Counter("points", ref points, 1, MaxFreePoints))
                _draft.FreePoints = points;
        }

        var editor = _plugin.CharacterEditor;
        if (editor.Error is { } error && editor.ErrorCharacterId == characterId)
            Widgets.WrappedText(error, UiColors.Error, UiTheme.Scale(ModalPopup.ContentWidth));

        return _modal.DrawButtons(
            Widgets, "Ajouter", ButtonKind.Primary, isBusy, _draft.CanAdd, "Donnez un nom à la certification.");
    }

    private void Add(Guid characterId)
    {
        var add = _plugin.AddCertification;
        var name = _draft.Name;
        var traitId = _draft.OriginTraitId;
        var weaponId = _draft.WeaponAbilityId;
        var points = _draft.GrantedPoints;
        _plugin.CharacterEditor.TryRun(
            characterId,
            async copy =>
            {
                await add.ExecuteAsync(copy, name, traitId, weaponId, points);
                return null;
            },
            _modal.Close);
    }
}
