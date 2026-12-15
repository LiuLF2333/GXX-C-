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
var host = new WinExperienceHost
{
    ReadLevelExperienceRate = level => { trace.Add($"level-rate:{level}"); return 200; },
    DispatchGetExp = amount => { trace.Add($"get-exp:{amount}"); dispatched = amount; }
};

// Multipliers run in source order: system x character, NPC/suite, map, item, high-level,
// and finally the discrete per-level rate before the existing GetExp notification path.
var player = new WinExperiencePlayerState(
    Level: 10,
    ExperienceComesFromHero: false,
    KillMonsterExperienceMultiple: 2,
    KillMonsterExperienceRate: 150,
    SuiteExperienceMultiple: 200,
    MapExperienceRateEnabled: true,
    MapExperienceRate: 150,
    HasExperienceItemBonus: true,
    ExperienceItemRate: 1.5);
var config = new WinExperienceConfig(SystemKillMonsterExperienceMultiple: 3, HighLevel: 10, HighLevelExperience: 5);
var award = WinExperience.Award(player, config, 7, host);
var positiveAward = award ?? throw new InvalidOperationException("Positive amount returns an award.");
Equal(5u, positiveAward.ScaledAmount, "high-level threshold replaces the pre-level-rate amount");
Equal(10u, positiveAward.AwardedAmount, "per-level configured rate applies after high-level replacement");
Equal(10u, dispatched, "final amount reaches GetExp dispatch");
Assert(trace.SequenceEqual(["level-rate:10", "get-exp:10"]), "lookup precedes exactly one GetExp dispatch");

// NPC rate normally wins; an enabled, larger suite rate replaces it before map/item scaling.
var selectedRate = 0;
var suiteTrace = new List<string>();
var suiteAward = WinExperience.Award(
    player with { Level = 1, KillMonsterExperienceMultiple = 1, KillMonsterExperienceRate = 125,
        SuiteExperienceMultiple = 200, MapExperienceRateEnabled = false, HasExperienceItemBonus = false },
    config with { SystemKillMonsterExperienceMultiple = 1, HighLevel = 9999 },
    3,
    new WinExperienceHost
    {
        ReadLevelExperienceRate = _ => { selectedRate++; return 0; },
        DispatchGetExp = amount => suiteTrace.Add($"get-exp:{amount}")
    });
Equal(6u, suiteAward!.Value.AwardedAmount, "larger suite percentage supersedes NPC percentage");
Equal(1, selectedRate, "custom level rate is read for an eligible level even when it is zero");
Assert(suiteTrace.SequenceEqual(["get-exp:6"]), "selected suite rate result reaches dispatch once");

// At the threshold the high-level replacement applies, but hero-origin awards skip it.
trace.Clear();
var heroAward = WinExperience.Award(player with { ExperienceComesFromHero = true }, config, 7, host);
Equal(189u, heroAward!.Value.ScaledAmount, "hero-origin award bypasses the human high-level cap");
Equal(378u, heroAward.Value.AwardedAmount, "hero-origin award still receives the per-level rate");

// The per-level rate applies only for levels 1..999 (MAXCHANGELEVEL is exclusive).
trace.Clear();
var noLevelRateHost = new WinExperienceHost
{
    ReadLevelExperienceRate = _ => throw new InvalidOperationException("Rate lookup must be skipped."),
    DispatchGetExp = amount => dispatched = amount
};
var basic = player with
{
    Level = 1000,
    ExperienceComesFromHero = true,
    KillMonsterExperienceMultiple = 1,
    KillMonsterExperienceRate = 0,
    SuiteExperienceMultiple = 0,
    MapExperienceRateEnabled = false,
    HasExperienceItemBonus = false
};
var noRate = WinExperience.Award(basic, config with { SystemKillMonsterExperienceMultiple = 1 }, 4, noLevelRateHost);
Equal(4u, noRate!.Value.AwardedAmount, "level 1000 is outside the custom rate table");

// Delphian Round uses ties-to-even; dispatch still occurs when a positive award rounds to zero.
trace.Clear();
var roundingHost = new WinExperienceHost
{
    ReadLevelExperienceRate = _ => 50,
    DispatchGetExp = amount => { trace.Add($"get-exp:{amount}"); dispatched = amount; }
};
var one = basic with { Level = 1 };
var roundedZero = WinExperience.Award(one, config with { SystemKillMonsterExperienceMultiple = 1 }, 1, roundingHost);
Equal(0u, roundedZero!.Value.AwardedAmount, "0.5 rounds to even zero");
Equal(0u, dispatched, "zero result is still sent through the GetExp path");
Assert(trace.SequenceEqual(["get-exp:0"]), "round-to-zero does not skip dispatch");

// Positive wrap semantics: Delphi LongWord multiply overflows modulo 2^32.
var wrap = WinExperience.Award(
    basic with { KillMonsterExperienceMultiple = 2 },
    config with { SystemKillMonsterExperienceMultiple = 2 },
    0x80000001u,
    new WinExperienceHost { ReadLevelExperienceRate = _ => 0, DispatchGetExp = amount => dispatched = amount });
Equal(4u, wrap!.Value.ScaledAmount, "successive LongWord products wrap modulo 2^32");

// No callbacks or state-visible dispatch on zero input.
int zeroLookups = 0;
int zeroDispatches = 0;
var zero = WinExperience.Award(
    one,
    config,
    0,
    new WinExperienceHost
    {
        ReadLevelExperienceRate = _ => { zeroLookups++; return 100; },
        DispatchGetExp = _ => zeroDispatches++
    });
Assert(zero is null && zeroLookups == 0 && zeroDispatches == 0, "zero input is a strict no-op");

// Engine exceptions propagate as-is and stop later operations.
var sentinel = new RateReadException();
bool dispatchAfterRateFailure = false;
try
{
    WinExperience.Award(one, config with { SystemKillMonsterExperienceMultiple = 1 }, 2,
        new WinExperienceHost
        {
            ReadLevelExperienceRate = _ => throw sentinel,
            DispatchGetExp = _ => dispatchAfterRateFailure = true
        });
    throw new InvalidOperationException("Expected rate lookup exception.");
}
catch (RateReadException error)
{
    Assert(ReferenceEquals(sentinel, error), "lookup exception instance is preserved");
}
Assert(!dispatchAfterRateFailure, "GetExp is not dispatched after lookup throws");

var dispatchSentinel = new ExpDispatchException();
try
{
    WinExperience.Award(basic, config with { SystemKillMonsterExperienceMultiple = 1 }, 1,
        new WinExperienceHost
        {
            ReadLevelExperienceRate = _ => 0,
            DispatchGetExp = _ => throw dispatchSentinel
        });
    throw new InvalidOperationException("Expected GetExp dispatch exception.");
}
catch (ExpDispatchException error)
{
    Assert(ReferenceEquals(dispatchSentinel, error), "GetExp exception instance is preserved");
}

// Invalid floating point rate arithmetic raises before the host dispatch.
bool dispatchAfterBadRate = false;
try
{
    WinExperience.Award(basic with { HasExperienceItemBonus = true, ExperienceItemRate = double.NaN },
        config with { SystemKillMonsterExperienceMultiple = 1 }, 1,
        new WinExperienceHost { ReadLevelExperienceRate = _ => 0, DispatchGetExp = _ => dispatchAfterBadRate = true });
    throw new InvalidOperationException("Expected arithmetic exception for NaN item rate.");
}
catch (ArithmeticException) { }
Assert(!dispatchAfterBadRate, "invalid item-rate arithmetic prevents notification dispatch");

Console.WriteLine("M2Engine slice 004 WinExp checks passed.");

sealed class RateReadException : Exception;
sealed class ExpDispatchException : Exception;
