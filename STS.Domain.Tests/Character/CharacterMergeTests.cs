using System.Text.Json;
using FluentAssertions;
using Sts.Domain.Character;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests des avoirs, des quantités, et de leur protection quand une ancienne version enregistre la fiche.</summary>
public class CharacterMergeTests
{
    /// <summary>Un champ non envoyé est repris ; une valeur envoyée, même 0, l'emporte.</summary>
    [Theory]
    [InlineData(7, null, 7)]
    [InlineData(7, 0, 0)]
    [InlineData(7, 9, 9)]
    [InlineData(null, 2, 2)]
    [InlineData(null, null, null)]
    public void KeepUnsent_AvoirsEtQuantite(int? stored, int? received, int? expected)
    {
        var result = new CharacterModel { CompanyCredits = received, Inventory = [Item("potion", received)] };

        CharacterMerge.KeepUnsent(
            new CharacterModel { CompanyCredits = stored, Inventory = [Item("potion", stored)] }, result);

        result.CompanyCredits.Should().Be(expected);
        result.Inventory[0].Quantity.Should().Be(expected);
    }

    /// <summary>Les objets sont rapprochés par identifiant : ni l'ordre, ni un ajout, ni une suppression ne les mélangent.</summary>
    [Fact]
    public void KeepUnsent_ObjetsParIdentifiant()
    {
        var stored = new CharacterModel { Inventory = [Item("potion", 3), Item("elixir", 1), Item("remede", 2)] };
        var received = new CharacterModel { Inventory = [Item("remede", null), Item("nouveau", null), Item("potion", null)] };

        CharacterMerge.KeepUnsent(stored, received);

        received.Inventory.Select(item => (item.Id, item.Quantity)).Should()
            .Equal(("remede", 2), ("nouveau", null), ("potion", 3));
        stored.Inventory.Should().HaveCount(3);
    }

    /// <summary>Une fiche sans avoirs ni quantité garde le format d'avant : aucun champ de plus dans le fichier.</summary>
    [Fact]
    public void Json_ChampsAbsentsTantQuIlsNeServentPas()
    {
        var json = JsonSerializer.Serialize(
            new CharacterModel { Inventory = [Item("epee", null)] }, JsonSerializerOptions.Web);

        json.Should().NotContain("redits").And.NotContain("uantity").And.NotContain("isCounted");
    }

    /// <summary>La quantité reste entre 0 et le maximum, et un objet non compté part de 1.</summary>
    [Theory]
    [InlineData(null, 0, 1)]
    [InlineData(null, -1, 0)]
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
