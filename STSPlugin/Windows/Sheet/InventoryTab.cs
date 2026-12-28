using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Onglet Inventaire : armes en main, armes, objets et ajout.</summary>
internal sealed class InventoryTab
{
    private const string BusyReason = "Opération en cours.";
    private const string AddLabel = "Ajouter";
    private const string NoneLeftReason = "Il n'en reste plus.";
    private const float LabelWidth = 150f;
    private const float ChoiceWidth = 280f;
    private const int NameMaxLength = 128;
    private const int DescriptionMaxLength = 4096;

    private static readonly ItemCategory[] Categories = [ItemCategory.Item, ItemCategory.Weapon];
    private static readonly string[] CategoryLabels = ["Objet", "Arme"];
    private static readonly string[] CountLabels = ["Objet unique", "Se compte"];

    private readonly Plugin _plugin;
    private readonly ConfirmPopup _deletePopup = new("Supprimer un objet", "sts_delete_item");
    private ItemDraft _draft = new();
    private string _deleteId = string.Empty;
    private string _deleteName = string.Empty;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal InventoryTab(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    private bool IsBusy => _plugin.IsCharacterOperationRunning;

    /// <summary>Dessine l'onglet.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="isEditing">Indique si la fiche est en modification.</param>
    internal void Draw(Character character, bool isEditing)
    {
        var weapons = GetItems(character, ItemCategory.Weapon);
        SheetSection.DrawTitle(Widgets, "En main");
        DrawHand(character, EquipSlot.MainHand, weapons, isEditing);
        DrawHand(character, EquipSlot.OffHand, weapons, isEditing);
        if (!_plugin.GetSkills(character).HasMasteredWeapon)
            Widgets.WrappedText(
                "Attaque et défense au palier 8 : aucune arme maîtrisée en main.",
                UiColors.Warning,
                ImGui.GetContentRegionAvail().X);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "Armes");
        DrawItems(character, weapons, "Aucune arme.", isEditing);
        SheetSection.DrawSeparator();

        SheetSection.DrawTitle(Widgets, "Objets");
        DrawItems(character, GetItems(character, ItemCategory.Item), "Aucun objet.", isEditing);
        if (!isEditing)
            return;

        SheetSection.DrawSeparator();
        DrawCreation(character);
    }

    /// <summary>Dessine la confirmation. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="character">Fiche affichée.</param>
    internal void DrawPopups(Character character)
    {
        var editor = _plugin.CharacterEditor;
        var confirmed = _deletePopup.Draw(Widgets, new ConfirmPopupContent(
            $"Supprimer {_deleteName} de l'inventaire ?",
            "C'est définitif.",
            "Supprimer",
            ButtonKind.Destructive,
            IsBusy: IsBusy,
            Error: editor.ErrorCharacterId == character.Id ? editor.Error : null));
        if (confirmed)
            Delete(character.Id, _deleteId);
    }

    private static List<CharacterItem> GetItems(Character character, ItemCategory category)
        => character.Inventory.Where(item => item.Category == category).OrderBy(item => item.SortIndex).ToList();

    // ------------------------------------------------------------------ Armes en main

    private void DrawHand(Character character, EquipSlot slot, List<CharacterItem> weapons, bool isEditing)
    {
        var label = slot == EquipSlot.MainHand ? "Main principale" : "Main secondaire";
        var itemId = slot == EquipSlot.MainHand ? character.MainHandItemId : character.OffHandItemId;
        var name = weapons.Find(weapon => weapon.Id == itemId)?.Name;
        if (!isEditing)
        {
            SheetSection.DrawValue(Widgets, label, name, "Vide", LabelWidth);
            return;
        }

        Widgets.RowLabel(label, LabelWidth);
        ImGui.BeginDisabled(IsBusy);
        try
        {
            if (Widgets.Select(
                    slot.ToString(),
                    name ?? "Vide",
                    UiTheme.Scale(ChoiceWidth),
                    weapons.Select(weapon => ((string?)weapon.Id, weapon.Name)).Prepend((null, "Vide")),
                    ref itemId))
                SetSlot(character.Id, slot, itemId);
        }
        finally
        {
            ImGui.EndDisabled();
        }
    }

    // ------------------------------------------------------------------ Listes

    private void DrawItems(Character character, List<CharacterItem> items, string emptyText, bool isEditing)
    {
        if (items.Count == 0)
            Widgets.ColoredText(emptyText, UiColors.MutedText);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            Widgets.ItemRow(item.Id, new ItemRowContent(item.NameWithQuantity, item.Description.Trim())
            {
                Tags = item.Category == ItemCategory.Weapon ? CreateTags(character, item) : [],
                Actions = CreateActions(character.Id, item, isEditing),
            }, separated: i > 0);
        }
    }

    private List<ItemRowAction> CreateActions(Guid characterId, CharacterItem item, bool isEditing)
    {
        var actions = new List<ItemRowAction>();
        var isEmpty = item.Quantity == 0;
        if (!isEditing)
        {
            if (item.IsCounted)
                actions.Add(CreateQuantityAction("use", "Utiliser", -1, !isEmpty, NoneLeftReason));
            return actions;
        }

        if (item.IsCounted)
        {
            actions.Add(CreateQuantityAction("less", "-", -1, !isEmpty, NoneLeftReason));
            actions.Add(CreateQuantityAction(
                "more", "+", 1, item.Quantity < CharacterItem.MaxQuantity, "Quantité maximale atteinte."));
        }
        else if (item.Category == ItemCategory.Item)
        {
            actions.Add(CreateQuantityAction("count", "Compter", 0, isAllowed: true, BusyReason));
        }

        actions.Add(new ItemRowAction(
            "delete", "Supprimer…", ButtonKind.GhostDestructive, () => AskDelete(item), !IsBusy, BusyReason));
        return actions;

        ItemRowAction CreateQuantityAction(string id, string label, int delta, bool isAllowed, string refusal)
            => new(
                id,
                label,
                isEditing ? ButtonKind.Normal : ButtonKind.Ghost,
                () => ChangeQuantity(characterId, item.Id, delta),
                isAllowed && !IsBusy,
                isAllowed ? BusyReason : refusal);
    }

    private List<ItemRowTag> CreateTags(Character character, CharacterItem weapon)
    {
        var tags = WeaponRules.Describe(character, _plugin.GetSkills(character), weapon)
            .Select(state => new ItemRowTag(state.Text, UiColors.For(state.Tone)))
            .ToList();
        if (weapon.LinkedAbilityId is { } abilityId)
            tags.Insert(0, new ItemRowTag(
                _plugin.AbilityRepository.GetById(abilityId)?.Name ?? abilityId, UiColors.MutedText));
        return tags;
    }

    private void AskDelete(CharacterItem item)
    {
        _deleteId = item.Id;
        _deleteName = item.Name;
        _plugin.CharacterEditor.ClearError();
        _deletePopup.Open();
    }

    // ------------------------------------------------------------------ Ajout

    private void DrawCreation(Character character)
    {
        SheetSection.DrawTitle(Widgets, "Ajouter à l'inventaire");

        Widgets.RowLabel("Type", LabelWidth);
        var category = Array.IndexOf(Categories, _draft.Category);
        if (Widgets.SegmentedChoice("category", CategoryLabels, ref category))
            _draft.Category = Categories[category];

        Widgets.RowLabel("Nom", LabelWidth);
        var name = _draft.Name;
        if (Widgets.TextField("name", ref name, "Nom de l'objet", ImGui.GetContentRegionAvail().X, NameMaxLength))
            _draft.Name = name;

        if (_draft.Category == ItemCategory.Weapon)
            DrawLinkedAbility(character);
        else
            DrawQuantity();

        Widgets.RowLabel("Description", LabelWidth);
        var description = _draft.Description;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, UiTheme.Scale(64f));
        if (Widgets.TextArea("description", ref description, size, DescriptionMaxLength))
            _draft.Description = description;

        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Widgets.ButtonWidth(AddLabel));
        if (Widgets.Button(
                AddLabel,
                ButtonKind.Primary,
                enabled: !IsBusy && _draft.CanAdd,
                disabledReason: IsBusy ? BusyReason : "Donnez un nom à l'objet."))
            Add(character.Id);
    }

    private void DrawQuantity()
    {
        Widgets.RowLabel("Quantité", LabelWidth);
        var kind = _draft.IsCounted ? 1 : 0;
        if (Widgets.SegmentedChoice("counted", CountLabels, ref kind))
            _draft.IsCounted = kind == 1;
        if (!_draft.IsCounted)
            return;

        Widgets.RowLabel("Exemplaires", LabelWidth);
        var count = _draft.Count;
        if (Widgets.Counter("count", ref count, 1, CharacterItem.MaxQuantity))
            _draft.Count = count;
    }

    private void DrawLinkedAbility(Character character)
    {
        Widgets.RowLabel("Compétence liée", LabelWidth);
        var abilityId = _draft.WeaponAbilityId;
        var abilities = _plugin.AbilityRepository;
        if (Widgets.Select(
                "ability",
                abilityId is null ? "Aucune" : abilities.GetById(abilityId)?.Name ?? abilityId,
                UiTheme.Scale(ChoiceWidth),
                abilities.GetWeapons()
                    .Select(ability => ((string?)ability.Id, ability.Name))
                    .Prepend((null, "Aucune")),
                ref abilityId))
            _draft.WeaponAbilityId = abilityId;
        if (abilityId is null)
            return;

        var isMastered = character.GetAbilityLevel(abilityId) > 0;
        ImGui.SameLine();
        Widgets.RowText(
            isMastered ? "Maîtrisée" : "Non maîtrisée",
            isMastered ? UiColors.Success : UiColors.Warning);
    }

    // ------------------------------------------------------------------ Opérations

    private void SetSlot(Guid characterId, EquipSlot slot, string? itemId)
    {
        var setSlot = _plugin.SetItemSlot;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await setSlot.ExecuteAsync(copy, slot, itemId);
            return null;
        });
    }

    private void ChangeQuantity(Guid characterId, string itemId, int delta)
    {
        var change = _plugin.ChangeItemQuantity;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await change.ExecuteAsync(copy, itemId, delta);
            return null;
        });
    }

    private void Delete(Guid characterId, string itemId)
    {
        var remove = _plugin.RemoveInventoryItem;
        _plugin.CharacterEditor.TryRun(
            characterId,
            async copy =>
            {
                await remove.ExecuteAsync(copy, itemId);
                return null;
            },
            _deletePopup.Close);
    }

    private void Add(Guid characterId)
    {
        var add = _plugin.AddInventoryItem;
        var name = _draft.Name;
        var description = _draft.Description;
        var category = _draft.Category;
        var abilityId = _draft.LinkedAbilityId;
        var quantity = _draft.Quantity;
        _plugin.CharacterEditor.TryRun(
            characterId,
            async copy =>
            {
                await add.ExecuteAsync(copy, name, description, category, abilityId, quantity: quantity);
                return null;
            },
            () => _draft = new ItemDraft { Category = category });
    }
}
