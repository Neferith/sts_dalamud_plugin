using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Fenêtre de création et de modification d'un objet.</summary>
internal sealed class ItemPopup
{
    private const float ContentWidth = 468f;
    private const float LabelWidth = 130f;
    private const int NameMaxLength = 128;
    private const int DescriptionMaxLength = 4096;

    private static readonly string[] CountLabels = ["Objet unique", "Se compte"];

    private static readonly ItemEffectKind[] Kinds =
        [ItemEffectKind.None, ItemEffectKind.Successes, ItemEffectKind.Advantage, ItemEffectKind.Reroll];

    private static readonly string[] KindLabels = ["Aucun", "Réussites", "Avantage", "Reroll"];

    private readonly Plugin _plugin;
    private readonly ModalPopup _modal = new("Objet", "sts_item", ContentWidth);
    private ItemDraft _draft = new(ItemCategory.Item);

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal ItemPopup(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    private ActionCatalog Catalog => _plugin.ActionRepository.Catalog;

    private bool IsWeapon => _draft.Category == ItemCategory.Weapon;

    /// <summary>Demande l'ouverture pour un nouvel objet.</summary>
    /// <param name="category">Arme ou objet.</param>
    internal void Open(ItemCategory category)
        => Open(new ItemDraft(category), category == ItemCategory.Weapon ? "Nouvelle arme" : "Nouvel objet");

    /// <summary>Demande l'ouverture pour modifier un objet.</summary>
    /// <param name="item">Objet de la fiche.</param>
    internal void Open(CharacterItem item)
        => Open(new ItemDraft(item), item.Category == ItemCategory.Weapon ? "Modifier l'arme" : "Modifier l'objet");

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="character">Fiche affichée.</param>
    internal void Draw(Character character)
    {
        var isBusy = _plugin.IsCharacterOperationRunning;
        if (_modal.Draw(isBusy, () => DrawContent(character, isBusy)))
            Save(character.Id);
    }

    private void Open(ItemDraft draft, string title)
    {
        _draft = draft;
        _plugin.CharacterEditor.ClearError();
        _modal.Open(title);
    }

    private bool DrawContent(Character character, bool isBusy)
    {
        var width = UiTheme.Scale(ContentWidth - LabelWidth);
        DrawTexts(width);
        if (IsWeapon)
            DrawLinkedAbility(character);
        else
            DrawQuantity(width);
        ImGui.Separator();
        DrawEffect(width);

        var editor = _plugin.CharacterEditor;
        if (editor.Error is { } error && editor.ErrorCharacterId == character.Id)
            Widgets.WrappedText(error, UiColors.Error, UiTheme.Scale(ContentWidth));

        return _modal.DrawButtons(
            Widgets,
            _draft.IsNew ? "Ajouter" : "Enregistrer",
            ButtonKind.Primary,
            isBusy,
            _draft.CanSave,
            IsWeapon ? "Donnez un nom à l'arme." : "Donnez un nom à l'objet.");
    }

    private void DrawTexts(float width)
    {
        Widgets.RowLabel("Nom", LabelWidth);
        var name = _draft.Name;
        if (Widgets.TextField("name", ref name, IsWeapon ? "Nom de l'arme" : "Nom de l'objet", width, NameMaxLength))
            _draft.Name = name;

        Widgets.RowLabel("Description", LabelWidth);
        var description = _draft.Description;
        if (Widgets.TextArea("description", ref description, new Vector2(width, UiTheme.Scale(64f)), DescriptionMaxLength))
            _draft.Description = description;
    }

    private void DrawLinkedAbility(Character character)
    {
        Widgets.RowLabel("Compétence liée", LabelWidth);
        var abilityId = _draft.WeaponAbilityId;
        var abilities = _plugin.AbilityRepository;
        if (Widgets.Select(
                "ability",
                abilityId is null ? "Aucune" : abilities.GetById(abilityId)?.Name ?? abilityId,
                UiTheme.Scale(200f),
                abilities.GetWeapons().Select(ability => ((string?)ability.Id, ability.Name)).Prepend((null, "Aucune")),
                ref abilityId))
            _draft.WeaponAbilityId = abilityId;
        if (abilityId is null)
            return;

        var isMastered = _plugin.GetSkills(character).IsMastered(abilityId);
        ImGui.SameLine();
        Widgets.RowText(
            isMastered ? "Maîtrisée" : "Non maîtrisée",
            isMastered ? UiColors.Success : UiColors.Warning);
    }

    private void DrawQuantity(float width)
    {
        Widgets.RowLabel("Quantité", LabelWidth);
        var kind = _draft.IsCounted ? 1 : 0;
        if (Widgets.SegmentedChoice("counted", CountLabels, ref kind, width))
            _draft.IsCounted = kind == 1;
        if (!_draft.IsCounted)
            return;

        Widgets.RowLabel("Exemplaires", LabelWidth);
        var count = _draft.Count;
        if (Widgets.Counter("count", ref count, _draft.IsNew ? 1 : 0, CharacterItem.MaxQuantity))
            _draft.Count = count;
    }

    private void DrawEffect(float width)
    {
        Widgets.RowLabel("Effet", LabelWidth);
        if (!_draft.CanHaveEffect)
        {
            Widgets.WrappedText(
                "Un objet compté n'agit pas tout seul. En l'utilisant, saisissez son effet à la ligne « Bonus » de l'onglet Dés.",
                UiColors.MutedText,
                width);
            return;
        }

        if (_draft.EffectKind is not { } selected)
        {
            Widgets.WrappedText("Fait avec une autre version du plugin. Il reste tel quel.", UiColors.MutedText, width);
            if (Widgets.Button("Choisir un autre effet"))
                _draft.EffectKind = ItemEffectKind.None;
            return;
        }

        var kind = Array.IndexOf(Kinds, selected);
        if (Widgets.SegmentedChoice("effect", KindLabels, ref kind, width))
            _draft.EffectKind = Kinds[kind];

        if (_draft.EffectKind == ItemEffectKind.Successes)
        {
            Widgets.RowLabel("Réussites", LabelWidth);
            var successes = _draft.Successes;
            if (Widgets.Counter(
                    "successes", ref successes, -ItemDraft.MaxSuccesses, ItemDraft.MaxSuccesses, RollDisplay.Signed))
                _draft.Successes = successes;
        }

        if (_draft.HasTarget)
            DrawTarget(width);
        if (_draft.DescribeEffect(Catalog) is not { } summary)
            return;

        var full = UiTheme.Scale(ContentWidth);
        Widgets.WrappedText(summary, UiColors.Success, full);
        Widgets.WrappedText(
            (IsWeapon ? "Tant que l'arme est en main." : "Tant que l'objet est sur la fiche.") + " À valider avec le MJ.",
            UiColors.LabelText,
            full);
    }

    private void DrawTarget(float width)
    {
        Widgets.RowLabel("Sur les jets", LabelWidth);
        var typeId = _draft.TypeId;
        if (Widgets.Select("type", _draft.TypeName(Catalog), width, ItemDraft.Types(Catalog), ref typeId))
            _draft.SelectType(typeId);

        foreach (var field in _draft.Fields(Catalog))
        {
            Widgets.RowLabel(field.Name, LabelWidth);
            var value = field.Selected;
            if (Widgets.Select("field_" + field.CharacteristicId, field.Preview, width, field.Options, ref value))
                _draft.SelectValue(field.CharacteristicId, value);
        }
    }

    private void Save(Guid characterId)
    {
        var save = _plugin.SaveInventoryItem;
        var item = _draft.Create();
        _plugin.CharacterEditor.TryRun(
            characterId,
            async copy =>
            {
                await save.ExecuteAsync(copy, item);
                return null;
            },
            _modal.Close);
    }
}
