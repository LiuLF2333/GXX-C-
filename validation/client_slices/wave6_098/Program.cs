using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

Check(NextHitTimePolicy.Compute(new(80, false, false, 0, 10)) == 100,
    "floor applies to a short base interval");
Check(NextHitTimePolicy.Compute(new(uint.MaxValue, false, false, 0, 10)) == 100,
    "negative configured interval clamps before the floor");
Check(NextHitTimePolicy.Compute(new(200, true, true, 0, 10)) == 1700,
    "self attack slow adds 1500");
Check(NextHitTimePolicy.Compute(new(200, true, false, 0, 10)) == 200,
    "attack slow only applies to the actor representing the player");
Check(NextHitTimePolicy.Compute(new(1000, false, false, 2, 100)) == 800,
    "positive attack speed subtracts the configured correction");
Check(NextHitTimePolicy.Compute(new(1000, false, false, -20, 100)) == 3000,
    "negative attack speed increases the interval");
Check(NextHitTimePolicy.Compute(new(100, false, false, 20, 100)) == 100,
    "correction clamps at zero before the 100 ms floor");
Check(NextHitTimePolicy.Compute(new(2_147_483_000u, false, false, 0, 0)) == 2_147_483_000,
    "large positive configured interval remains representable");
Check(NextHitTimePolicy.Compute(new(2_147_483_000u, true, true, 0, 0)) == 100,
    "integer addition overflow wraps before the final floor");
Console.WriteLine("NextHitTimePolicy checks passed.");
