using FluentAssertions;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests du tireur aléatoire de dés.</summary>
public class RandomDiceRollerTests
{
    /// <summary>Vérifie que chaque tirage contient trois dés dans les bornes attendues.</summary>
    [Fact]
    public void Roll_RetourneToujoursTroisDesEntre1Et10()
    {
        var roller = new RandomDiceRoller();

        for (var i = 0; i < 50; i++)
        {
            var dice = roller.Roll();
            dice.Values.Should().HaveCount(3);
            dice.Values.Should().OnlyContain(v => v >= 1 && v <= 10);
        }
    }
}
