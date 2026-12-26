using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using System;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de copie profonde des fiches personnage.</summary>
public sealed class CharacterCopierTests
{
    /// <summary>Toutes les propriétés et collections sont copiées en profondeur.</summary>
    [Fact]
    public void Copy_FicheComplete_CopieToutesLesValeursEnProfondeur()
    {
        var source = NewCompleteCharacter();

        var copy = CharacterCopier.Copy(source);

        copy.Should().NotBeSameAs(source);
        copy.Should().BeEquivalentTo(source);
        copy.EquippedTraitIds.Should().NotBeSameAs(source.EquippedTraitIds);
        copy.CustomActions.Should().NotBeSameAs(source.CustomActions);
        copy.CustomActions[0].Should().NotBeSameAs(source.CustomActions[0]);
        copy.CustomActions[0].Contexts.Should().NotBeSameAs(source.CustomActions[0].Contexts);
        copy.CustomActions[0].Requirements.Should().NotBeSameAs(source.CustomActions[0].Requirements);
        copy.QuickbarActionIds.Should().NotBeSameAs(source.QuickbarActionIds);
        copy.EquippedAbilities.Should().NotBeSameAs(source.EquippedAbilities);
        copy.EquippedAbilities[0].Should().NotBeSameAs(source.EquippedAbilities[0]);
        copy.Certifications.Should().NotBeSameAs(source.Certifications);
        copy.Certifications[0].Should().NotBeSameAs(source.Certifications[0]);
        copy.Inventory.Should().NotBeSameAs(source.Inventory);
        copy.Inventory[0].Should().NotBeSameAs(source.Inventory[0]);

        copy.Name = "Changed";
        copy.EquippedTraitIds[0] = "changed";
        copy.CustomActions[0].Name = "changed";
        copy.CustomActions[0].Contexts[0] = "changed";
        copy.EquippedAbilities[0].Level = 3;
        copy.Certifications[0].FreePoints = 5;
        copy.Inventory[0].Name = "changed";

        source.Name.Should().Be("Alisa");
        source.EquippedTraitIds[0].Should().Be("trait1");
        source.CustomActions[0].Name.Should().Be("Action");
        source.CustomActions[0].Contexts[0].Should().Be("context");
        source.EquippedAbilities[0].Level.Should().Be(2);
        source.Certifications[0].FreePoints.Should().Be(2);
        source.Inventory[0].Name.Should().Be("Item");
    }

    private static Character NewCompleteCharacter() => new()
    {
        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        ImageUrl = "image.png",
        Name = "Alisa",
        RankKey = RankKey.Veteran,
        JobId = "job",
        Race = CharacterRace.Miqote,
        Histoire = "Histoire",
        ReputationLevel = 7,
        UserId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        OriginTraitId = "origin",
        EquippedTraitIds = ["trait1", "trait2"],
        CustomActions =
        [
            new RollAction
            {
                Id = "action",
                Name = "Action",
                Contexts = ["context"],
                Requirements = [ActionRequirementType.Weapon],
                IsPredefined = true,
            },
        ],
        QuickbarActionIds = ["action"],
        SkillPoints = 4,
        EquippedAbilities =
        [
            new EquippedAbility { AbilityId = "ability", Level = 2 },
        ],
        Certifications =
        [
            new Certification
            {
                Id = "cert",
                Name = "Cert",
                LinkedOriginTraitId = "origin",
                LinkedAbilityId = "ability",
                FreePoints = 2,
            },
        ],
        Inventory =
        [
            new CharacterItem
            {
                Id = "item",
                Name = "Item",
                Description = "Description",
                Category = ItemCategory.Weapon,
                LinkedAbilityId = "ability",
                IsEquipped = true,
                IconId = 123,
                SortIndex = 4,
            },
        ],
        MainHandItemId = "item",
        OffHandItemId = "offhand",
    };
}
