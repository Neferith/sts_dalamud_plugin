using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des règles de l'inventaire.</summary>
public sealed class InventoryRulesTests
{
    private static readonly RollAction Attack = new()
    {
        Id = "attaque",
        Name = "Attaque",
        Requirements = [ActionRequirementType.Weapon],
    };

    /// <summary>Comportement figé : une action sans condition ne change pas le palier.</summary>
    [Fact]
    public void ForcedPalier_ActionSansCondition_Null()
        => WeaponRules.ForcedPalier(
                new RollAction { Id = "a", Name = "A" }, new CharacterSkills(new Character(), null), isTraining: false)
            .Should().BeNull();

    /// <summary>Sans arme maîtrisée, le palier passe à 8, sauf à l'entraînement.</summary>
    [Fact]
    public void ForcedPalier_SelonLaMaitriseEtLEntrainement()
    {
        ForcedPalier(WithWeapons(("arc", true))).Should().Be(8);
        ForcedPalier(WithWeapons(("arc", true)), isTraining: true).Should().BeNull();
        ForcedPalier(WithWeapons(("arc", true)), jobWeaponId: "arc").Should().BeNull();
        ForcedPalier(WithWeapons(("arc", true), ("arme_a_feu", true))).Should().BeNull();
        ForcedPalier(WithWeapons(("arc", true), ("arme_a_feu", false))).Should().Be(8);
    }

    /// <summary>Vérifie l'état affiché d'une arme.</summary>
    [Fact]
    public void Describe_MainsPuisMaitrise()
    {
        var character = WithWeapons(("arc", true), ("arme_a_feu", true));
        var bow = character.Inventory[0];
        var gun = character.Inventory[1];
        character.MainHandItemId = gun.Id;
        character.OffHandItemId = bow.Id;

        WeaponRules.Describe(character, new CharacterSkills(character, null), gun).Should().Equal(("En main principale", TextTone.Success));
        WeaponRules.Describe(character, new CharacterSkills(character, null), bow).Should().Equal(
            ("En main secondaire", TextTone.Success), ("Non maîtrisée", TextTone.Warning));

        character.OffHandItemId = null;
        WeaponRules.Describe(character, new CharacterSkills(character, null), bow).Should().Equal(("Non maîtrisée", TextTone.Warning));
        character.OffHandItemId = gun.Id;
        WeaponRules.Describe(character, new CharacterSkills(character, null), gun).Select(state => state.Text)
            .Should().Equal("En main principale", "En main secondaire");
    }

    /// <summary>Le nom est obligatoire.</summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("Trousse", true)]
    public void CanAdd_ExigeUnNom(string name, bool expected)
        => new ItemDraft { Name = name }.CanAdd.Should().Be(expected);

    /// <summary>Repasser de « Arme » à « Objet » ne garde pas la compétence.</summary>
    [Fact]
    public void LinkedAbilityId_SeulementPourUneArme()
    {
        var draft = new ItemDraft { Category = ItemCategory.Weapon, WeaponAbilityId = "arc" };
        draft.LinkedAbilityId.Should().Be("arc");

        draft.Category = ItemCategory.Item;
        draft.LinkedAbilityId.Should().BeNull();
    }

    /// <summary>Une arme ou un objet unique n'a pas de quantité, même si un nombre a été saisi avant.</summary>
    [Theory]
    [InlineData(ItemCategory.Item, true, 3)]
    [InlineData(ItemCategory.Item, false, null)]
    [InlineData(ItemCategory.Weapon, true, null)]
    public void Quantity_SeulementPourUnObjetCompte(ItemCategory category, bool isCounted, int? expected)
        => new ItemDraft { Category = category, IsCounted = isCounted, Count = 3 }.Quantity.Should().Be(expected);

    private static int? ForcedPalier(Character character, string? jobWeaponId = null, bool isTraining = false)
        => WeaponRules.ForcedPalier(Attack, new CharacterSkills(character, jobWeaponId), isTraining);

    private static Character WithWeapons(params (string? AbilityId, bool IsEquipped)[] weapons) => new()
    {
        EquippedAbilities = [new EquippedAbility { AbilityId = "arme_a_feu", Level = 1 }],
        Inventory = weapons.Select(weapon => new CharacterItem
        {
            Category = ItemCategory.Weapon,
            LinkedAbilityId = weapon.AbilityId,
            IsEquipped = weapon.IsEquipped,
        }).ToList(),
    };
}
