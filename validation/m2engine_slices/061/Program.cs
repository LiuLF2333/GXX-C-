using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message) where T : notnull
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

var trace = new List<string>();
uint dispatched = uint.MaxValue;
var host = new NgExperienceHost
{
    MaximumInternalLevel = ushort.MaxValue,
    DispatchGetExpNG = amount => { trace.Add($"get-exp-ng:{amount}"); dispatched = amount; }
};

// Source order: system and player integer products, suite superseding the NPC rate,
// map percentage, item multiplier, then the absolute internal percentage.
var player = new NgExperiencePlayerState(
    IsTrainingInternal: true,
    ExperienceComesFromHero: false,
    InternalLevel: 10,
    KillMonsterExperienceMultiple: 2,
    KillMonsterExperienceRate: 100,
    SuiteExperienceMultiple: 150,
    MapExperienceRateEnabled: true,
    MapExperienceRate: 50,
    HasExperienceItemBonus: true,
    ExperienceItemRate: 1.5);
var config = new NgExperienceConfig(
    SystemKillMonsterExperienceMultiple: 3,
    InternalKillMonsterExperienceRate: 200,
    HighLevelExperience: 7);

// 5 * 3 * 2 = 30; suite 150% -> 45; map 50% -> 22.5 => 22; item 1.5 -> 33;
// NG 200% -> 66.
var award = NgExperiencePolicy.Award(player, config, 5, host) ?? throw new InvalidOperationException("positive training award is processed");
Equal(33u, award.BeforeInternalRate, "all non-NG stages run before internal rate");
Equal(66u, award.AfterInternalRate, "NG rate runs after the item rate");
Equal(66u, award.AwardedAmount, "award is dispatched after ordered rates");
Equal(66u, dispatched, "GetExpNG host receives final award");
Assert(trace.SequenceEqual(["get-exp-ng:66"]), "one progression dispatch");

// Negative NG percentage is made positive by Abs after Delphi Round.
var negativeRate = NgExperiencePolicy.Award(
    player with { KillMonsterExperienceMultiple = 1, KillMonsterExperienceRate = 0,
        SuiteExperienceMultiple = 0, MapExperienceRateEnabled = false, HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 1, InternalKillMonsterExperienceRate = -50 },
    11,
    host);
Equal(6u, negativeRate!.Value.AfterInternalRate, "negative NG percentage uses Abs after nearest-even Round");

// Delphi LongWord multiplications wrap at each assignment.
var wrap = NgExperiencePolicy.Award(
    player with { KillMonsterExperienceMultiple = 2, KillMonsterExperienceRate = 0,
        SuiteExperienceMultiple = 0, MapExperienceRateEnabled = false, HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 2, InternalKillMonsterExperienceRate = 100 },
    0x80000001u,
    host);
Equal(4u, wrap!.Value.BeforeInternalRate, "successive LongWord products wrap modulo 2^32");
Equal(4u, wrap.Value.AwardedAmount, "wrapped result continues through rate path");

// High-level replacement uses NG level, and hero-origin awards bypass that replacement.
var capped = NgExperiencePolicy.Award(
    player with { InternalLevel = ushort.MaxValue, KillMonsterExperienceMultiple = 1,
        KillMonsterExperienceRate = 0, SuiteExperienceMultiple = 0, MapExperienceRateEnabled = false,
        HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 1, InternalKillMonsterExperienceRate = 100 },
    99,
    host);
Equal(7u, capped!.Value.AwardedAmount, "non-hero at host NG level threshold receives configured cap");
var heroCapped = NgExperiencePolicy.Award(
    player with { ExperienceComesFromHero = true, InternalLevel = ushort.MaxValue,
        KillMonsterExperienceMultiple = 1, KillMonsterExperienceRate = 0, SuiteExperienceMultiple = 0,
        MapExperienceRateEnabled = false, HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 1, InternalKillMonsterExperienceRate = 100 },
    99,
    host);
Equal(99u, heroCapped!.Value.AwardedAmount, "hero-origin award bypasses NG level cap");

// A nonzero source award still invokes GetExpNG when rounding reduces the award to zero.
trace.Clear();
var roundedZero = NgExperiencePolicy.Award(
    player with { KillMonsterExperienceMultiple = 1, KillMonsterExperienceRate = 0,
        SuiteExperienceMultiple = 0, MapExperienceRateEnabled = true, MapExperienceRate = 50,
        HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 1, InternalKillMonsterExperienceRate = 100 },
    1,
    host);
Equal(0u, roundedZero!.Value.AwardedAmount, "Delphi nearest-even 0.5 rounds to zero");
Assert(trace.SequenceEqual(["get-exp-ng:0"]), "zero rounded result is still passed to GetExpNG");

// Input zero and disabled internal training are strict no-ops.
int noOpDispatches = 0;
var noOpHost = new NgExperienceHost { MaximumInternalLevel = ushort.MaxValue, DispatchGetExpNG = _ => noOpDispatches++ };
Assert(NgExperiencePolicy.Award(player, config, 0, noOpHost) is null, "zero source award is skipped");
Assert(NgExperiencePolicy.Award(player with { IsTrainingInternal = false }, config, 1, noOpHost) is null,
    "internal training disabled is skipped");
Equal(0, noOpDispatches, "no-op cases do not dispatch");

// Required progression host errors propagate unchanged and prevent later results.
var sentinel = new NgDispatchException();
try
{
    NgExperiencePolicy.Award(player, config, 1,
        new NgExperienceHost { MaximumInternalLevel = ushort.MaxValue, DispatchGetExpNG = _ => throw sentinel });
    throw new InvalidOperationException("expected GetExpNG failure");
}
catch (NgDispatchException error)
{
    Assert(ReferenceEquals(sentinel, error), "host exception instance is preserved");
}

// Invalid item-rate arithmetic fails before GetExpNG is called.
bool dispatchedAfterInvalidRate = false;
try
{
    NgExperiencePolicy.Award(player with { HasExperienceItemBonus = true, ExperienceItemRate = double.NaN },
        config, 10,
        new NgExperienceHost { MaximumInternalLevel = ushort.MaxValue, DispatchGetExpNG = _ => dispatchedAfterInvalidRate = true });
    throw new InvalidOperationException("expected non-finite item-rate error");
}
catch (ArithmeticException) { }
Assert(!dispatchedAfterInvalidRate, "invalid rate fails before award dispatch");

Console.WriteLine("M2Engine slice 061 NG experience checks passed.");

sealed class NgDispatchException : Exception;
