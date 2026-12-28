using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using Xunit;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Tests des boutons « Utiliser », « - » et « + » de l'Inventaire.</summary>
public sealed class ChangeItemQuantityUseCaseTests
{
    /// <summary>La fiche est enregistrée seulement si la quantité a changé. Un objet unique et une arme ne se comptent pas.</summary>
    [Theory]
    [InlineData(ItemCategory.Item, 3, -1, 2, 1)]
    [InlineData(ItemCategory.Item, null, 1, null, 0)]
    [InlineData(ItemCategory.Item, 0, -1, 0, 0)]
    [InlineData(ItemCategory.Weapon, null, 1, null, 0)]
    public async Task Quantite_PuisEnregistrement(
        ItemCategory category, int? before, int delta, int? expected, int expectedSaves)
    {
        var item = new CharacterItem { Id = "objet", Category = category, Quantity = before };
        var repository = new FakeCharacterRepository();

        await new DefaultChangeItemQuantityUseCase(repository)
            .ExecuteAsync(new Sts.Domain.Character.Character { Inventory = [item] }, "objet", delta);

        item.Quantity.Should().Be(expected);
        repository.SaveCount.Should().Be(expectedSaves);
    }

    /// <summary>Un objet supprimé entre-temps est ignoré.</summary>
    [Fact]
    public async Task ObjetDisparu_RienAFaire()
    {
        var repository = new FakeCharacterRepository();

        await new DefaultChangeItemQuantityUseCase(repository).ExecuteAsync(new Sts.Domain.Character.Character(), "objet", -1);

        repository.SaveCount.Should().Be(0);
    }
}
