using System.Text.Json;
using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.DataSource;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests des avoirs, des quantités, et de leur protection quand une ancienne version enregistre la fiche.</summary>
public class CharacterMergeTests
{
    /// <summary>La 25.5 ne connaît pas ces champs : ils sont repris, sans mélanger les objets.</summary>
    [Fact]
    public void KeepUnknown_FicheDeLa255_ReprendLesChamps()
    {
        var effects = new List<TraitEffectData> { new() { Type = "Successes", Value = 1 } };
        var stored = new CharacterModel
        {
            CompanyCredits = 7,
            Inventory = [Item("potion", 3), new CharacterItem { Id = "talisman", Effects = effects }, Item("elixir", 1)],
        };
        var received = new CharacterModel
        {
            Inventory = [Item("talisman", null), Item("nouveau", null), Item("potion", null)],
        };

        CharacterMerge.KeepUnknown(stored, received);

        received.CompanyCredits.Should().Be(7);
        received.Inventory.Select(item => (item.Id, item.Quantity)).Should()
            .Equal(("talisman", null), ("nouveau", null), ("potion", 3));
        received.Inventory[0].Effects.Should().BeSameAs(effects);
        stored.Inventory.Should().HaveCount(3);
    }

    /// <summary>La 26 et les suivantes connaissent ces champs : vides, ils ont été vidés exprès.</summary>
    [Theory]
    [InlineData(26)]
    [InlineData(27)]
    public void KeepUnknown_FicheRecente_LaisseVide(int format)
    {
        var received = new CharacterModel { Format = format, Inventory = [Item("potion", null)] };

        CharacterMerge.KeepUnknown(
            new CharacterModel { CompanyCredits = 7, Inventory = [Item("potion", 3)] }, received);

        received.CompanyCredits.Should().BeNull();
        received.Inventory[0].Quantity.Should().BeNull();
    }

    /// <summary>Une fiche sans avoirs ni quantité n'écrit que son format en plus.</summary>
    [Fact]
    public void Json_ChampsAbsentsTantQuIlsNeServentPas()
    {
        var json = JsonSerializer.Serialize(
            new CharacterModel { Inventory = [Item("epee", null)] }, JsonSerializerOptions.Web);

        json.Should().NotContain("redits").And.NotContain("uantity").And.NotContain("isCounted").And.NotContain("effects")
            .And.Contain("\"format\":26");
    }

    /// <summary>La quantité reste entre 0 et le maximum.</summary>
    [Theory]
    [InlineData(3, -1, 2)]
    [InlineData(0, -1, 0)]
    [InlineData(CharacterItem.MaxQuantity, 1, CharacterItem.MaxQuantity)]
    public void ChangeQuantity_Bornee(int? before, int delta, int expected)
    {
        var item = Item("potion", before);

        item.ChangeQuantity(delta);

        item.Quantity.Should().Be(expected);
    }

    /// <summary>Le nom montre la quantité d'un objet compté, jamais celle d'une arme.</summary>
    [Theory]
    [InlineData(ItemCategory.Item, 3, "Potion ×3")]
    [InlineData(ItemCategory.Item, 0, "Potion ×0")]
    [InlineData(ItemCategory.Item, null, "Potion")]
    [InlineData(ItemCategory.Weapon, 3, "Potion")]
    public void NameWithQuantity_ObjetsComptes(ItemCategory category, int? quantity, string expected)
        => new CharacterItem { Name = "Potion", Category = category, Quantity = quantity }
            .NameWithQuantity.Should().Be(expected);

    /// <summary>Les avoirs restent entre 0 et le maximum.</summary>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(5, 5)]
    [InlineData(5000, CharacterModel.MaxCompanyCredits)]
    public void Credits_Bornes(int value, int expected)
        => new CharacterModel { Credits = value }.CompanyCredits.Should().Be(expected);

    private static CharacterItem Item(string id, int? quantity) => new() { Id = id, Name = id, Quantity = quantity };
}
