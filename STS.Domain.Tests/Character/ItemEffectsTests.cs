using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.DataSource;
using Sts.Domain.Dice;
using STS.Domain;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests des objets qui agissent sur les jets.</summary>
public class ItemEffectsTests
{
    private static readonly ActionCatalog Catalog = new(
        [
            new("type_attaque", "Type d'attaque", [new("melee", "Mêlée"), new("a_distance", "À distance"), new("magique", "Magique")]),
            new("creature", "Créature", [new("ordinaire", "Ordinaire"), new("aerienne", "Aérienne")]),
        ],
        [
            new("attaque", "Attaque", [new("type_attaque")], []),
            new("defense", "Défense", [new("type_attaque"), new("creature", "ordinaire")], []),
        ]);

    /// <summary>Le Talisman des Plumes : +1 réussite en défense contre une créature aérienne, quel que soit le type d'attaque.</summary>
    [Theory]
    [InlineData("defense", "melee", "aerienne", 1)]
    [InlineData("defense", "a_distance", "aerienne", 1)]
    [InlineData("defense", "magique", "aerienne", 1)]
    [InlineData("defense", "melee", "ordinaire", 0)]
    [InlineData("attaque", "melee", "aerienne", 0)]
    public void Talisman_SelonLeJet(string type, string attack, string creature, int expected)
    {
        var action = Roll(type, attack, creature);
        var traits = Sheet(Talisman()).GetItemTraits(Catalog);

        var effects = TraitEffectResolver.Resolve(traits, action, new DiceSet([7, 3, 2]), NullStsLogger.Instance);

        effects.BonusSuccesses.Should().Be(expected);
        effects.BonusTraitNames.Should().BeEquivalentTo(expected > 0 ? ["Talisman des Plumes"] : Array.Empty<string>());
    }

    /// <summary>Il s'ajoute aux traits : le malus d'un Spécialiste compte toujours.</summary>
    [Fact]
    public void Talisman_AvecUnSpecialiste()
    {
        var specialist = new Trait("specialiste", "Spécialiste", "", TraitCategory.RoleDps)
        {
            Effects = [new TraitEffect(TraitEffectType.Successes, -1, When: new ActionCondition("defense", new Dictionary<string, string>()))],
        };

        var effects = TraitEffectResolver.Resolve(
            [specialist, .. Sheet(Talisman()).GetItemTraits(Catalog)],
            Roll("defense", "melee", "aerienne"),
            new DiceSet([7, 3, 2]),
            NullStsLogger.Instance);

        (effects.BonusSuccesses, effects.MalusSuccesses).Should().Be((1, 1));
    }

    /// <summary>Une arme agit seulement en main, principale ou secondaire. Un objet compté, jamais.</summary>
    [Fact]
    public void GetItemTraits_SeulementCeQuiAgit()
    {
        var sword = Talisman(ItemCategory.Weapon);
        var character = Sheet(sword);
        character.GetItemTraits(Catalog).Should().BeEmpty();
        character.DescribeEffect(sword, Catalog)
            .Should().Be(new ItemEffectText("+1 réussite : Défense · Aérienne (une fois en main)", false));

        character.OffHandItemId = sword.Id;
        character.GetItemTraits(Catalog).Should().ContainSingle();
        character.DescribeEffect(sword, Catalog)!.IsActive.Should().BeTrue();

        var counted = Talisman();
        counted.Quantity = 2;
        Sheet(counted).GetItemTraits(Catalog).Should().BeEmpty();
        Sheet(counted).DescribeEffect(counted, Catalog).Should().BeNull();
    }

    /// <summary>Un effet que cette version ne comprend pas est coupé et signalé, jamais appliqué à moitié.</summary>
    [Theory]
    [InlineData("Inconnu", "defense", null)]
    [InlineData("Successes", "disparu", null)]
    [InlineData("Successes", "defense", "OnReroll")]
    [InlineData("ReplacementDie", "defense", "OnFailure")]
    public void EffetIllisible_NonApplique(string type, string rollType, string? trigger)
    {
        var item = new CharacterItem
        {
            Name = "Relique",
            Effects = [new TraitEffectData { Type = type, Value = 3, Trigger = trigger, When = new ActionDetailsData { Type = rollType } }],
        };

        Sheet(item).GetItemTraits(Catalog).Should().BeEmpty();
        Sheet(item).DescribeEffect(item, Catalog)
            .Should().Be(new ItemEffectText("Effet inconnu de cette version, non appliqué", false));
    }

    /// <summary>Vérifie chaque effet saisi, et son texte.</summary>
    [Theory]
    [InlineData(ItemEffectKind.Successes, -2, "attaque", "melee", "-2 réussites : Attaque · Mêlée")]
    [InlineData(ItemEffectKind.Advantage, 1, "attaque", null, "Avantage : Attaque")]
    [InlineData(ItemEffectKind.Reroll, 1, null, null, "1 reroll par event : Tous les jets")]
    public void Saisie_EnregistreePuisRelue(
        ItemEffectKind kind, int successes, string? type, string? attack, string expected)
    {
        var draft = new ItemDraft(ItemCategory.Item) { Name = " Bague ", EffectKind = kind, Successes = successes };
        draft.SelectType(type);
        if (attack is not null) draft.SelectValue("type_attaque", attack);
        draft.DescribeEffect(Catalog).Should().Be(expected);

        var item = draft.Create();
        var again = new ItemDraft(item);

        item.Name.Should().Be("Bague");
        Sheet(item).DescribeEffect(item, Catalog).Should().Be(new ItemEffectText(expected, true));
        (again.IsNew, again.EffectKind, again.TypeId).Should().Be((false, kind, type));
        again.Create().Should().BeEquivalentTo(item);
    }

    /// <summary>Un reroll sur tous les jets compte dans le total de l'event ; lié à une action, il reste à part.</summary>
    [Theory]
    [InlineData(null, 3)]
    [InlineData("defense", 2)]
    public void Reroll_TotalDeLEvent(string? type, int expected)
    {
        var draft = new ItemDraft(ItemCategory.Item) { Name = "Trèfle", EffectKind = ItemEffectKind.Reroll };
        draft.SelectType(type);

        RerollRules.Total(Rank.Get(RankKey.Veteran), Sheet(draft.Create()).GetItemTraits(Catalog)).Should().Be(expected);
    }

    private static CharacterModel Sheet(params CharacterItem[] items) => new() { Inventory = [.. items] };

    private static CharacterItem Talisman(ItemCategory category = ItemCategory.Item)
    {
        var draft = new ItemDraft(category) { Name = "Talisman des Plumes", EffectKind = ItemEffectKind.Successes };
        draft.SelectType("defense");
        draft.SelectValue("creature", "aerienne");
        return draft.Create();
    }

    private static RollAction Roll(string type, string attack, string creature) => new()
    {
        Details = new ActionDetails(type, new Dictionary<string, string> { ["type_attaque"] = attack, ["creature"] = creature }),
    };
}
