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
        => WeaponRules.ForcedPalier(new RollAction { Id = "a", Name = "A" }, new Character()).Should().BeNull();

    /// <summary>Comportement figé : les mains vides imposent le palier 8.</summary>
    [Fact]
    public void ForcedPalier_MainsVides_Huit()
    {
        WeaponRules.ForcedPalier(Attack, new Character()).Should().Be(8);
        WeaponRules.ForcedPalier(Attack, WithWeapons(("arc", false))).Should().Be(8);
    }

    /// <summary>Comportement figé : une seule arme maîtrisée en main suffit.</summary>
    [Fact]
    public void ForcedPalier_SelonLaMaitrise()
    {
        WeaponRules.ForcedPalier(Attack, WithWeapons(("arc", true))).Should().Be(8);
        WeaponRules.ForcedPalier(Attack, WithWeapons(("arc", true), ("dague", true))).Should().Be(8);
        WeaponRules.ForcedPalier(Attack, WithWeapons(("arc", true), ("arme_a_feu", true))).Should().BeNull();
        WeaponRules.ForcedPalier(Attack, WithWeapons((null, true))).Should().BeNull();
        WeaponRules.ForcedPalier(Attack, WithWeapons(("arc", true), ("arme_a_feu", false))).Should().Be(8);
    }

    /// <summary>Un objet équipé n'est pas une arme.</summary>
    [Fact]
    public void ForcedPalier_ObjetEquipe_NeComptePas()
    {
        var character = WithWeapons((null, true));
        character.Inventory[0].Category = ItemCategory.Item;

        WeaponRules.ForcedPalier(Attack, character).Should().Be(8);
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

        WeaponRules.Describe(character, gun).Should().Equal(("En main principale", TextTone.Success));
        WeaponRules.Describe(character, bow).Should().Equal(
            ("En main secondaire", TextTone.Success), ("Non maîtrisée", TextTone.Warning));

        character.OffHandItemId = null;
        WeaponRules.Describe(character, bow).Should().Equal(("Non maîtrisée", TextTone.Warning));
        character.OffHandItemId = gun.Id;
        WeaponRules.Describe(character, gun).Select(state => state.Text)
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
