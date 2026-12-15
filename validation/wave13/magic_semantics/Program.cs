using GameOfGeeM2.CSharp.M2Engine;

CheckCappedLuckRandomPower();
CheckHealingGaugeVisibility();
Console.WriteLine("Wave13 Magic semantic regression checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckCappedLuckRandomPower()
{
    var random = new ThrowingRandom();
    int power = MagicMath.RandomPower(luck: 10, luckCap: 10, minimum: 2, maximum: 4, random);
    Check(power == 5 && random.Calls == 0,
        "capped luck preserves Delphi GetRPow's one-past-maximum result without consuming randomness");
}

static void CheckHealingGaugeVisibility()
{
    var friendWhenVisible = new HealingTarget();
    bool healedWithGauge = MagicManager.MagBigHealing(20, casterCanSeeHealGauge: true, [friendWhenVisible]);
    Check(healedWithGauge && friendWhenVisible.HealMessages == 1 && friendWhenVisible.GaugeMessages == 1,
        "caster gauge visibility sends the gauge message to a proper friend");

    var friendWhenHidden = new HealingTarget();
    bool healedWithoutGauge = MagicManager.MagBigHealing(20, casterCanSeeHealGauge: false, [friendWhenHidden]);
    Check(healedWithoutGauge && friendWhenHidden.HealMessages == 1 && friendWhenHidden.GaugeMessages == 0,
        "caster gauge visibility suppresses gauge messages for every friend");
}

sealed class ThrowingRandom : MagicMath.IRandomSource
{
    public int Calls { get; private set; }
    public int Next(int exclusiveUpperBound)
    {
        Calls++;
        throw new InvalidOperationException("Capped luck must not draw a random value.");
    }
}

sealed class HealingTarget : IMagicHealingTarget
{
    public bool IsProperFriend => true;
    public int Health => 50;
    public int MaximumHealth => 100;
    public int HealMessages { get; private set; }
    public int GaugeMessages { get; private set; }
    public void SendDelayedHealing(int power, int delayMilliseconds)
    {
        if (power != 20 || delayMilliseconds != 800)
            throw new InvalidOperationException("Unexpected delayed-healing parameters.");
        HealMessages++;
    }
    public void SendHealGauge() => GaugeMessages++;
}
