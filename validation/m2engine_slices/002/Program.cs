using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var random = new SequenceRandom(0, 1, 98, 99, 0, 51, 99);
var runtime = new FakeRuntime(random)
{
    CloseDefenseUseScale = true,
    DefenseIgnorePercent = 99
};
Check(!DefenseDamage.CanCloseDefense(runtime), "scale 99% does not fully close defense");
runtime.DefenseIgnorePercent = 100;
Check(DefenseDamage.CanCloseDefense(runtime), "scale 100% closes defense");
runtime.DefenseIgnorePercent = int.MaxValue;
Check(DefenseDamage.CanCloseDefense(runtime), "scale above 100% closes defense");
Equal(0, random.Calls, "scale branch does not draw randomness");

runtime.CloseDefenseUseScale = false;
runtime.DefenseIgnorePercent = 0;
Check(!DefenseDamage.CanCloseDefense(runtime), "zero chance never closes defense");
Equal(0, random.Calls, "nonpositive defense chance skips random draw");
runtime.DefenseIgnorePercent = 1;
Check(DefenseDamage.CanCloseDefense(runtime), "inclusive chance accepts random zero");
runtime.DefenseIgnorePercent = 1;
Check(DefenseDamage.CanCloseDefense(runtime), "inclusive chance accepts random one");
runtime.DefenseIgnorePercent = 98;
Check(DefenseDamage.CanCloseDefense(runtime), "inclusive chance accepts equal random");
runtime.DefenseIgnorePercent = 98;
Check(!DefenseDamage.CanCloseDefense(runtime), "chance rejects random above percent");
runtime.DefenseIgnorePercent = 100;
Check(DefenseDamage.CanCloseDefense(runtime), "chance 100 accepts zero draw");
runtime.DefenseIgnorePercent = 50;
Check(!DefenseDamage.CanCloseDefense(runtime), "chance compares against generated 50");
runtime.DefenseIgnorePercent = 99;
Check(DefenseDamage.CanCloseDefense(runtime), "chance 99 accepts final 99 draw");
Equal(7, random.Calls, "chance mode draw count");

runtime.ReboundUseScale = true;
runtime.ReboundPercent = 0;
Equal(0, DefenseDamage.DamageReboundPower(runtime, 1000), "scale zero rebound disabled");
Equal(7, random.Calls, "scale trigger skips random draw");
runtime.ReboundPercent = 1;
Equal(0, DefenseDamage.DamageReboundPower(runtime, 0), "zero power exits");
Equal(0, DefenseDamage.DamageReboundPower(runtime, -50), "negative power exits");
Equal(7, random.Calls, "nonpositive power exits before random draw");
Equal(2, DefenseDamage.DamageReboundPower(runtime, 150), "1.5 rounds to even two");
Equal(2, DefenseDamage.DamageReboundPower(runtime, 250), "2.5 rounds to even two");
Equal(0, DefenseDamage.DamageReboundPower(runtime, 50), "0.5 rounds to even zero");

runtime.ReboundPercent = 100;
Equal(int.MaxValue, DefenseDamage.DamageReboundPower(runtime, int.MaxValue), "scale percentage saturation");

runtime.ReboundUseScale = false;
runtime.ReboundPercent = 1;
runtime.DamageReboundRate = 1;
random.Enqueue(2, 1);
Equal(0, DefenseDamage.DamageReboundPower(runtime, 150), "failed inclusive chance has no rebound");
Equal(2, DefenseDamage.DamageReboundPower(runtime, 150), "successful chance uses configured fixed rate and bankers rounding");
Equal(9, random.Calls, "chance-mode rebound draws once per positive ability attempt");

runtime.ReboundPercent = 100;
runtime.DamageReboundRate = 300_000_000;
random.Enqueue(99);
Equal(2_147_483_647, DefenseDamage.DamageReboundPower(runtime, 1_000), "fixed rate result is capped to High(Integer)");

// LongWord(Round(...)) wraps at 32 bits before the High(Integer) minimum.
runtime.ReboundPercent = 1;
runtime.DamageReboundRate = uint.MaxValue;
random.Enqueue(0);
Equal(1_997_159_793, DefenseDamage.DamageReboundPower(runtime, int.MaxValue), "LongWord wrap before signed integer cap");

Console.WriteLine("M2Engine defense/damage compatibility checks passed.");

sealed class FakeRuntime(SequenceRandom random) : IDefenseDamageRuntime
{
    public bool CloseDefenseUseScale { get; set; }
    public int DefenseIgnorePercent { get; set; }
    public bool ReboundUseScale { get; set; }
    public int ReboundPercent { get; set; }
    public uint DamageReboundRate { get; set; }
    public int NextRandom(int exclusiveUpperBound) => random.Next(exclusiveUpperBound);
}

sealed class SequenceRandom(params int[] values)
{
    private readonly Queue<int> _values = new(values);
    public int Calls { get; private set; }

    public int Next(int exclusiveUpperBound)
    {
        Calls++;
        if (_values.Count == 0)
            throw new InvalidOperationException("Unexpected random draw.");
        int value = _values.Dequeue();
        if (value < 0 || value >= exclusiveUpperBound)
            throw new InvalidOperationException("Configured random value is outside the Delphi Random range.");
        return value;
    }

    public void Enqueue(params int[] values)
    {
        foreach (int value in values) _values.Enqueue(value);
    }
}
