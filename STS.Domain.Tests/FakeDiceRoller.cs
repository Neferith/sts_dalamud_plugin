using Sts.Domain.Dice;

namespace STS.Domain.Tests;

internal sealed class FakeDiceRoller : IDiceRoller
{
    private readonly Queue<DiceSet> _sets;

    public FakeDiceRoller(params DiceSet[] sets)
        => _sets = new Queue<DiceSet>(sets);

    public int Calls { get; private set; }

    public DiceSet Roll()
    {
        Calls++;
        if (_sets.Count == 0)
            throw new InvalidOperationException("Aucun set de dés configuré dans FakeDiceRoller.");
        return _sets.Dequeue();
    }
}
