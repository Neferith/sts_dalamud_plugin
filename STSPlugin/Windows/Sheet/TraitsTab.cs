using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Onglet Traits : trait d'origine, traits équipés et traits à ajouter.</summary>
internal sealed class TraitsTab
{
    private const string BusyReason = "Opération en cours.";

    private readonly Plugin _plugin;
    private readonly CatalogFilter<TraitCategory> _filter;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal TraitsTab(Plugin plugin)
    {
        _plugin = plugin;
        _filter = new CatalogFilter<TraitCategory>(SheetCatalog.TraitCategories);
    }

    private Widgets Widgets => _plugin.Widgets;

    private bool IsBusy => _plugin.IsCharacterOperationRunning;

    /// <summary>Dessine l'onglet.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="isEditing">Indique si la fiche est en modification.</param>
    internal void Draw(Character character, bool isEditing)
    {
        SheetSection.DrawTitle(Widgets, "Passifs");
        DrawPassives(character, isEditing);
        SheetSection.DrawSeparator();

        DrawEquipped(character, isEditing);
        if (!isEditing)
            return;

        SheetSection.DrawSeparator();
        DrawCatalog(character);
    }

    private void DrawPassives(Character character, bool isEditing)
    {
        var passives = character.GetPassives(_plugin.TraitRepository);
        for (var i = 0; i < passives.Count; i++)
            DrawOwnedTrait(
                character,
                passives[i],
                // Un trait certifié s'enlève avec sa certification.
                isEditing && !character.HasCertificationForOriginTrait(passives[i]),
                () => SetOrigin(character.Id, null),
                separated: i > 0);
        if (passives.Count == 0)
            Widgets.ColoredText("Aucun passif.", UiColors.MutedText);
        if (isEditing && character.CanChooseOriginTrait())
            DrawOriginChoice(character);
    }

    private void DrawOriginChoice(Character character)
    {
        if (IsBusy)
        {
            Widgets.RowText("Enregistrement en cours.", UiColors.MutedText);
            return;
        }

        string? chosenId = null;
        var options = SheetCatalog.OriginTraits(character, _plugin.TraitRepository);
        if (Widgets.Select(
                "origin",
                "Choisir un trait d'origine…",
                UiTheme.Scale(280f),
                options.Select(trait => ((string?)trait.Id, trait.Name)),
                ref chosenId,
                id => id is null ? null : _plugin.TraitRepository.GetById(id)?.Description))
            SetOrigin(character.Id, chosenId);
    }

    private void DrawEquipped(Character character, bool isEditing)
    {
        var (count, tone) = SheetTexts.TraitSlots(character.EquippedTraitIds.Count, character.TraitSlots);
        SheetSection.DrawTitle(Widgets, "Traits équipés", count, UiColors.For(tone));
        if (character.EquippedTraitIds.Count == 0)
            Widgets.ColoredText("Aucun trait équipé.", UiColors.MutedText);
        for (var i = 0; i < character.EquippedTraitIds.Count; i++)
        {
            var traitId = character.EquippedTraitIds[i];
            DrawOwnedTrait(character, traitId, isEditing, () => Unequip(character.Id, traitId), separated: i > 0);
        }
    }

    private void DrawOwnedTrait(
        Character character, string traitId, bool isEditing, Action remove, bool separated = false)
    {
        var trait = _plugin.TraitRepository.GetById(traitId);
        var tags = new List<ItemRowTag>();
        if (character.HasCertificationForOriginTrait(traitId))
            tags.Add(ItemRowTag.Certified);
        if (trait is not null)
        {
            AddUsageTags(tags, trait);
            if (JobCompatibility.IsReservedToOthers(trait.RequiredJobIds, character.JobId))
                tags.Add(new ItemRowTag(
                    JobCompatibility.ReservedLabel(trait.RequiredJobIds, _plugin.JobRepository), UiColors.Warning));
        }

        Widgets.ItemRow(traitId, new ItemRowContent(
            trait?.Name ?? traitId,
            trait?.Description.Trim() ?? "Introuvable dans les règles chargées.")
        {
            Tags = tags,
            Actions = isEditing ? [SheetSection.RemoveAction(remove, IsBusy)] : [],
        }, separated);
    }

    private void DrawCatalog(Character character)
    {
        _filter.Draw(Widgets, "Ajouter un trait");
        var traits = SheetCatalog.AvailableTraits(
            character, _plugin.TraitRepository, _filter.Category, _filter.Query);
        if (traits.Count == 0)
            Widgets.ColoredText("Aucun trait à proposer.", UiColors.MutedText);
        for (var i = 0; i < traits.Count; i++)
        {
            var trait = traits[i];
            var refusal = EquipReasons.Describe(
                EquipTraitRules.Check(character, trait, _plugin.TraitRepository),
                character,
                trait,
                _plugin.TraitRepository);
            var tags = new List<ItemRowTag>();
            AddUsageTags(tags, trait);
            Widgets.ItemRow(trait.Id, new ItemRowContent(trait.Name, trait.Description.Trim())
            {
                Tags = tags,
                Refusal = refusal,
                Actions =
                [
                    new ItemRowAction(
                        "equip",
                        "Équiper",
                        ButtonKind.Normal,
                        () => Equip(character.Id, trait.Id),
                        refusal is null && !IsBusy,
                        refusal is null ? BusyReason : null),
                ],
            }, separated: i > 0);
        }
    }

    private static void AddUsageTags(List<ItemRowTag> tags, Trait trait)
    {
        if (trait.Stance is not null)
            tags.Add(new ItemRowTag("Posture", UiColors.LabelText));
        if (trait.UsageLimit != UsageLimit.None)
            tags.Add(new ItemRowTag(trait.UsageLimit.Label(), UiColors.Warning));
    }

    private void SetOrigin(Guid characterId, string? traitId)
    {
        var setOrigin = _plugin.SetOriginTrait;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await setOrigin.ExecuteAsync(copy, traitId);
            return null;
        });
    }

    private void Unequip(Guid characterId, string traitId)
    {
        var unequip = _plugin.UnequipTrait;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await unequip.ExecuteAsync(copy, traitId);
            return null;
        });
    }

    private void Equip(Guid characterId, string traitId)
    {
        var equip = _plugin.EquipTrait;
        var traits = _plugin.TraitRepository;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            var result = await equip.ExecuteAsync(copy, traitId);
            return EquipReasons.Describe(result, copy, traits.GetById(traitId), traits);
        });
    }
}
