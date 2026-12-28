using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.DataSource;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests de la saisie d'un objet, commune au plugin et au site.</summary>
public class ItemDraftTests
{
    /// <summary>Le nom est obligatoire.</summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("Trousse", true)]
    public void CanSave_ExigeUnNom(string name, bool expected)
        => new ItemDraft(ItemCategory.Item) { Name = name }.CanSave.Should().Be(expected);

    /// <summary>Chaque genre ne garde que ce qui le concerne.</summary>
    [Fact]
    public void Create_SelonLeGenre()
    {
        var weapon = Fill(new ItemDraft(ItemCategory.Weapon)).Create();
        (weapon.LinkedAbilityId, weapon.Quantity, weapon.Effects?.Count).Should().Be(("arc", null, 1));

        var item = Fill(new ItemDraft(ItemCategory.Item)).Create();
        (item.LinkedAbilityId, item.Quantity, item.Effects?.Count).Should().Be((null, 3, null));

        static ItemDraft Fill(ItemDraft draft)
        {
            draft.WeaponAbilityId = "arc";
            draft.IsCounted = true;
            draft.Count = 3;
            draft.EffectKind = ItemEffectKind.Advantage;
            return draft;
        }
    }

    /// <summary>Le compteur saute 0, dans les deux sens, et reste dans ses limites.</summary>
    [Theory]
    [InlineData(1, -1, -1)]
    [InlineData(-1, 1, 1)]
    [InlineData(3, 1, 3)]
    [InlineData(-3, -1, -3)]
    public void Successes_SauteZero(int before, int step, int expected)
    {
        var draft = new ItemDraft(ItemCategory.Item) { Successes = before };

        draft.Successes += step;

        draft.Successes.Should().Be(expected);
    }

    /// <summary>Modifier un objet garde son identifiant, sa place, son icône et son emplacement en main.</summary>
    [Fact]
    public void Modification_GardeLeReste()
    {
        var character = new CharacterModel
        {
            Inventory =
            [
                new CharacterItem { Id = "a", Name = "Autre" },
                new CharacterItem { Id = "arc", Name = "Arc", Category = ItemCategory.Weapon, IsEquipped = true, IconId = 5, SortIndex = 1 },
            ],
        };

        character.SaveItem(new ItemDraft(character.Inventory[1]) { Name = "Arc long" }.Create());

        character.Inventory.Should().HaveCount(2);
        character.Inventory[1].Should().BeEquivalentTo(new CharacterItem
        {
            Id = "arc", Name = "Arc long", Category = ItemCategory.Weapon, IsEquipped = true, IconId = 5, SortIndex = 1,
        });
    }

    /// <summary>Un nouvel objet se place à la fin.</summary>
    [Fact]
    public void Ajout_ALaFin()
    {
        var character = new CharacterModel { Inventory = [new CharacterItem { Id = "a" }] };

        character.SaveItem(new ItemDraft(ItemCategory.Item) { Name = "Corde" }.Create());

        character.Inventory.Select(item => (item.Name, item.SortIndex)).Should().Equal(("", 0), ("Corde", 1));
    }

    /// <summary>Un objet compté redevient unique, et un effet se retire.</summary>
    [Fact]
    public void Modification_RetireQuantiteEtEffet()
    {
        new ItemDraft(new CharacterItem { Name = "Potion", Quantity = 0 }) { IsCounted = false }
            .Create().Quantity.Should().BeNull();
        new ItemDraft(new CharacterItem { Name = "Bague", Effects = [new() { Type = "Successes", Value = 1 }] })
            { EffectKind = ItemEffectKind.None }
            .Create().Effects.Should().BeNull();
    }

    /// <summary>Un effet que le formulaire ne sait pas montrer reste tel quel, tant que le joueur n'en choisit pas un autre.</summary>
    [Fact]
    public void EffetDUneAutreVersion_Garde()
    {
        List<TraitEffectData>[] others =
        [
            [new() { Type = "Successes", Value = 1, Trigger = "OnReroll" }],
            [new() { Type = "Successes", Value = 9 }],
            [new() { Type = "Successes", Value = 1 }, new() { Type = "Rerolls", Value = 1 }],
        ];
        foreach (var effects in others)
        {
            var draft = new ItemDraft(new CharacterItem { Name = "Relique", Effects = effects });

            draft.EffectKind.Should().BeNull();
            draft.HasTarget.Should().BeFalse();
            draft.Create().Effects.Should().BeSameAs(effects);
        }
    }

    /// <summary>Changer de type d'action oublie les précisions du précédent.</summary>
    [Fact]
    public void SelectType_VideLesPrecisions()
    {
        var draft = new ItemDraft(ItemCategory.Item) { Name = "Bague", EffectKind = ItemEffectKind.Advantage };
        draft.SelectType("defense");
        draft.SelectValue("creature", "aerienne");

        draft.SelectType("attaque");

        draft.Create().Effects![0].When!.Values.Should().BeNull();
    }
}
