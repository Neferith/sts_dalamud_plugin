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

/// <summary>Onglet Inventaire : armes en main, armes et objets.</summary>
internal sealed class InventoryTab
{
    private const string BusyReason = "Opération en cours.";
    private const string AddLabel = "Ajouter…";
    private const string NoneLeftReason = "Il n'en reste plus.";
    private const float LabelWidth = 150f;
    private const float ChoiceWidth = 280f;

    private readonly Plugin _plugin;
    private readonly ItemPopup _itemPopup;
    private readonly ConfirmPopup _deletePopup = new("Supprimer un objet", "sts_delete_item");
    private string _deleteId = string.Empty;
    private string _deleteName = string.Empty;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal InventoryTab(Plugin plugin)
    {
        _plugin = plugin;
        _itemPopup = new ItemPopup(plugin);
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

        DrawListTitle("Armes", ItemCategory.Weapon, isEditing);
        DrawItems(character, weapons, "Aucune arme.", isEditing);
        SheetSection.DrawSeparator();

        DrawListTitle("Objets", ItemCategory.Item, isEditing);
        DrawItems(character, GetItems(character, ItemCategory.Item), "Aucun objet.", isEditing);
    }

    /// <summary>Dessine les fenêtres de l'onglet. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="character">Fiche affichée.</param>
    internal void DrawPopups(Character character)
    {
        _itemPopup.Draw(character);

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

    private void DrawListTitle(string title, ItemCategory category, bool isEditing)
    {
        if (!isEditing)
            SheetSection.DrawTitle(Widgets, title);
        else if (SheetSection.DrawTitle(Widgets, title, AddLabel, IsBusy))
            _itemPopup.Open(category);
    }

    private void DrawItems(Character character, List<CharacterItem> items, string emptyText, bool isEditing)
    {
        if (items.Count == 0)
            Widgets.ColoredText(emptyText, UiColors.MutedText);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            Widgets.ItemRow(item.Id, new ItemRowContent(item.NameWithQuantity, item.Description.Trim())
            {
                Highlight = character.DescribeEffect(item, _plugin.ActionRepository.Catalog) is { } effect
                    ? (effect.Text, effect.IsActive ? UiColors.Success : UiColors.MutedText)
                    : null,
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

        actions.Add(new ItemRowAction(
            "edit", "Modifier…", ButtonKind.Normal, () => _itemPopup.Open(item), !IsBusy, BusyReason));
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
}
