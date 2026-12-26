namespace Sts.Domain.Dice;

/// <summary>Tire un set de dés pour le moteur STS.</summary>
public interface IDiceRoller
{
    /// <summary>Tire un set de trois dés.</summary>
    /// <returns>Le set de dés tiré.</returns>
    DiceSet Roll();
}

/// <summary>Tire aléatoirement les sets de dés.</summary>
public class RandomDiceRoller : IDiceRoller
{
    private static readonly Random Rng = new();
    private static int Roll1() => Rng.Next(1, 11);
    private static DiceSet Roll3() => new([Roll1(), Roll1(), Roll1()]);

    /// <inheritdoc/>
    public DiceSet Roll() => Roll3();
}
