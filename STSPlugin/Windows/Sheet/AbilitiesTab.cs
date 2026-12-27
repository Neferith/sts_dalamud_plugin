using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Onglet Compétences : compétences apprises et compétences à apprendre.</summary>
internal sealed class AbilitiesTab
{
    private const string BusyReason = "Opération en cours.";

    private readonly Plugin _plugin;
    private readonly CatalogFilter<AbilityCategory> _filter;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les opérations.</param>
    internal AbilitiesTab(Plugin plugin)
    {
        _plugin = plugin;
        _filter = new CatalogFilter<AbilityCategory>(SheetCatalog.AbilityCategories);
    }

    private Widgets Widgets => _plugin.Widgets;

    private bool IsBusy => _plugin.IsCharacterOperationRunning;

    /// <summary>Dessine l'onglet.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="isEditing">Indique si la fiche est en modification.</param>
    internal void Draw(Character character, bool isEditing)
    {
        var (points, tone) = SheetTexts.RemainingPoints(
            character.SkillPoints, _plugin.GetSkills(character).SpentPoints);
        SheetSection.DrawTitle(Widgets, "Compétences apprises", points, UiColors.For(tone));
        if (character.EquippedAbilities.Count == 0)
            Widgets.ColoredText("Aucune compétence apprise.", UiColors.MutedText);
        for (var i = 0; i < character.EquippedAbilities.Count; i++)
            DrawLearned(character, character.EquippedAbilities[i], isEditing, separated: i > 0);

        if (!isEditing)
            return;

        SheetSection.DrawSeparator();
        DrawCatalog(character);
    }

    private void DrawLearned(Character character, EquippedAbility equipped, bool isEditing, bool separated)
    {
        var abilityId = equipped.AbilityId;
        var ability = _plugin.AbilityRepository.GetById(abilityId);
        List<ItemRowAction> actions = [];
        if (isEditing)
        {
            if (ability is not null && equipped.Level < ability.MaxLevel)
                actions.Add(CreateLevelUp(character, ability, equipped.Level + 1));
            actions.Add(SheetSection.RemoveAction(() => Unequip(character.Id, abilityId), IsBusy));
        }

        if (ability is null)
        {
            Widgets.ItemRow(abilityId, new ItemRowContent(abilityId, "Introuvable dans les règles chargées.")
            {
                Actions = actions,
            }, separated);
            return;
        }

        var tags = CreateTags(character, ability, equipped.Level);
        if (ability.IsReservedToOthers(character.JobId))
            tags.Add(new ItemRowTag(
                JobCompatibility.ReservedLabel(ability.RequiredJobIds, _plugin.JobRepository), UiColors.Warning));
        Widgets.ItemRow(abilityId, new ItemRowContent(
            ability.Name.Trim(),
            SheetTexts.AbilityDescription(ability, equipped.Level, allLevels: !isEditing))
        {
            Gauge = (equipped.Level, ability.MaxLevel),
            Tags = tags,
            Actions = actions,
        }, separated);
    }

    private ItemRowAction CreateLevelUp(Character character, Ability ability, int level)
    {
        var refusal = Refuse(character, ability, level);
        return new ItemRowAction(
            "level_up",
            $"Niveau {level}",
            ButtonKind.Normal,
            () => Equip(character.Id, ability.Id, level),
            refusal is null && !IsBusy,
            refusal ?? BusyReason);
    }

    private void DrawCatalog(Character character)
    {
        _filter.Draw(Widgets, "Apprendre");
        var abilities = SheetCatalog.AvailableAbilities(
            character, _plugin.AbilityRepository, _filter.Category, _filter.Query);
        if (abilities.Count == 0)
            Widgets.ColoredText("Aucune compétence à proposer.", UiColors.MutedText);
        for (var i = 0; i < abilities.Count; i++)
        {
            var ability = abilities[i];
            var level = ability.StartLevel;
            var refusal = Refuse(character, ability, level);
            var tags = CreateTags(character, ability, level);
            tags.Insert(0, new ItemRowTag(
                SheetTexts.LearningCost(level, _plugin.GetSkills(character).Cost(ability, level)), UiColors.MutedText));
            Widgets.ItemRow(ability.Id, new ItemRowContent(
                ability.Name.Trim(),
                SheetTexts.AbilityDescription(ability, level, allLevels: false))
            {
                Tags = tags,
                Refusal = refusal,
                Actions =
                [
                    new ItemRowAction(
                        "learn",
                        "Apprendre",
                        ButtonKind.Normal,
                        () => Equip(character.Id, ability.Id, level),
                        refusal is null && !IsBusy,
                        refusal is null ? BusyReason : null),
                ],
            }, separated: i > 0);
        }
    }

    private List<ItemRowTag> CreateTags(Character character, Ability ability, int level)
    {
        var tags = new List<ItemRowTag>();
        var skills = _plugin.GetSkills(character);
        if (skills.IsJobWeapon(ability.Id))
            tags.Add(new ItemRowTag("Arme du job", UiColors.Text));
        var freePoints = skills.FreePoints(ability.Id);
        if (freePoints > 0)
            tags.Add(new ItemRowTag(SheetTexts.FreePoints(freePoints), UiColors.Warning, HasStar: true));
        var limit = ability.LimitAt(level);
        if (limit != UsageLimit.None)
            tags.Add(new ItemRowTag(limit.Label(), UiColors.Warning));
        return tags;
    }

    private string? Refuse(Character character, Ability ability, int level)
        => _plugin.GetSkills(character).FindProblem(ability, level);

    private void Equip(Guid characterId, string abilityId, int level)
    {
        var equip = _plugin.EquipAbility;
        var ability = _plugin.AbilityRepository.GetById(abilityId);
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            var result = await equip.ExecuteAsync(copy, abilityId, level);
            return _plugin.GetSkills(copy).Describe(result, ability, level);
        });
    }

    private void Unequip(Guid characterId, string abilityId)
    {
        var unequip = _plugin.UnequipAbility;
        _plugin.CharacterEditor.TryRun(characterId, async copy =>
        {
            await unequip.ExecuteAsync(copy, abilityId);
            return null;
        });
    }
}
