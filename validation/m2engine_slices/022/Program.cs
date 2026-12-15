using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static class Program
{
    private static readonly HeroSkill115NgConfig NgConfig =
        new(UseNgForSkill115: true, AllowHpFallback: false, HpFallbackType: 1, HpFallbackValue: 0);

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static HeroMagicEligibilityResult Evaluate(
        FakeHost host,
        ushort id = HeroMagicEligibility.Skill116,
        int count = 200,
        HeroMagicResources? resources = null,
        HeroSkill115NgConfig? config = null) =>
        HeroMagicEligibility.Evaluate(id, count, showLowMpHint: true,
            resources ?? new HeroMagicResources(100, 100, 0, IsTrainingNg: false),
            config ?? NgConfig, host);

    public static void Main()
    {
        var magic = new HeroUserMagic(116, Key: 1, Level: 2,
            new HeroMagicInfo(SpellPower: 5, TrainLevel: 1, DefenseSpellPower: 3));

        var inherited = new FakeHost { InheritedResult = true };
        HeroMagicEligibilityResult otherId = Evaluate(inherited, id: 42);
        Check(otherId.Allowed && otherId.Gate == HeroMagicEligibilityGate.InheritedAllowed,
            "non-special skill delegates to inherited rule");
        Check(inherited.Events.SequenceEqual(["inherited:42:True"]),
            "non-special skill does not access hero-specific adapters");

        var outsideArray = new FakeHost { InheritedResult = true };
        var outOfRange = Evaluate(outsideArray, id: HeroMagicEligibility.Skill116, count: 116);
        Check(outOfRange.Allowed && outsideArray.Events.SequenceEqual(["inherited:116:True"]),
            "the source checks the user-magic array bound before querying the map");

        var environmentDenied = new FakeHost { EnvironmentAllowed = false, InheritedResult = true };
        var delegated = Evaluate(environmentDenied);
        Check(delegated.Allowed && delegated.Gate == HeroMagicEligibilityGate.InheritedAllowed,
            "environment denial leaves the source's else branch to inherited logic");
        Check(environmentDenied.Events.SequenceEqual(["environment:116", "inherited:116:True"]),
            "environment gate precedes inherited fallback");

        var missingMagic = new FakeHost { Magic = null };
        var missing = Evaluate(missingMagic);
        Check(!missing.Allowed && missing.Gate == HeroMagicEligibilityGate.MissingMagic &&
              missingMagic.Events.SequenceEqual(["environment:116", "lookup:116"]),
            "missing magic stops before warrior classification");

        var warrior = new FakeHost { Magic = magic, WarriorSkill = true };
        var warriorResult = Evaluate(warrior);
        Check(!warriorResult.Allowed && warriorResult.Gate == HeroMagicEligibilityGate.WarriorSkill &&
              warrior.Events.SequenceEqual(["environment:116", "lookup:116", "warrior:116"]),
            "hero special path rejects warrior-class skills before the learned-key check");

        var unlearned = new FakeHost { Magic = magic with { Key = 0 } };
        var unlearnedResult = Evaluate(unlearned);
        Check(!unlearnedResult.Allowed && unlearnedResult.Gate == HeroMagicEligibilityGate.MagicNotLearned,
            "special magic requires a nonzero key");

        Check(HeroMagicEligibility.GetSpellPoint(magic) == 11,
            "spell cost uses Delphi Round(5/2*3)+3");
        var noMp = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 0, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(false, false, 1, 0));
        Check(!noMp.Allowed && noMp.Gate == HeroMagicEligibilityGate.NoMp,
            "ordinary MP path rejects zero MP even for a zero spell cost");
        var insufficientMp = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 10, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(false, false, 1, 0));
        Check(!insufficientMp.Allowed && insufficientMp.Gate == HeroMagicEligibilityGate.InsufficientMp &&
              insufficientMp.SpellCost == 11,
            "ordinary MP path rejects one point below cost");
        var exactMp = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 11, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(false, false, 1, 0));
        Check(exactMp.Allowed && exactMp.Gate == HeroMagicEligibilityGate.MpAvailable &&
              exactMp.SpellCost == 11,
            "ordinary MP path accepts exact cost");

        var ngRequired = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 0, 10, IsTrainingNg: false));
        Check(!ngRequired.Allowed && ngRequired.Gate == HeroMagicEligibilityGate.NgTrainingRequired,
            "NG mode without training requires configured HP fallback");
        var ngEnough = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 0, 11, IsTrainingNg: true));
        Check(ngEnough.Allowed && ngEnough.Gate == HeroMagicEligibilityGate.NgAvailable,
            "trained NG accepts exact spell-point cost");
        var ngShort = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(100, 0, 10, IsTrainingNg: true));
        Check(!ngShort.Allowed && ngShort.Gate == HeroMagicEligibilityGate.InsufficientNg,
            "trained NG rejects one point below cost");

        var hpFallbackConfig = new HeroSkill115NgConfig(true, true, HpFallbackType: 1, HpFallbackValue: 20);
        var hpBoundary = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(21, 0, 9, IsTrainingNg: true), config: hpFallbackConfig);
        Check(!hpBoundary.Allowed && hpBoundary.Gate == HeroMagicEligibilityGate.InsufficientNgAndHp,
            "HP fallback retains source guard HP <= HP cost + 1");
        var hpAboveBoundary = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(22, 0, 9, IsTrainingNg: true), config: hpFallbackConfig);
        Check(hpAboveBoundary.Allowed && hpAboveBoundary.Gate == HeroMagicEligibilityGate.HpFallbackAvailable,
            "HP fallback allows only above the guard boundary");
        var hpPercent = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(101, 0, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(true, true, HpFallbackType: 0, HpFallbackValue: 99));
        Check(!hpPercent.Allowed && hpPercent.Gate == HeroMagicEligibilityGate.InsufficientHpForFallback,
            "percent fallback uses rounded current HP cost plus the one-point reserve");
        var hpPercentAllowed = Evaluate(new FakeHost { Magic = magic },
            resources: new HeroMagicResources(151, 0, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(true, true, HpFallbackType: 0, HpFallbackValue: 99));
        Check(hpPercentAllowed.Allowed && hpPercentAllowed.Gate == HeroMagicEligibilityGate.HpFallbackAvailable,
            "percent fallback succeeds above the rounded boundary");

        var nilInfo = Evaluate(new FakeHost { Magic = new HeroUserMagic(116, 1, 0, null) },
            resources: new HeroMagicResources(1, 1, 0, IsTrainingNg: false),
            config: new HeroSkill115NgConfig(false, false, 1, 0));
        Check(nilInfo.Allowed && nilInfo.SpellCost == 0,
            "GetSpellPoint returns zero when MagicInfo is nil, while hero MP must still be positive");

        var cooldownTrace = new List<string>();
        var cooldownHost = new FakeCooldownHost(cooldownTrace, now: 200, last: 100, interval: 100);
        var cooldownAtBoundary = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill116, 200, false,
            new HeroMagicResources(100, 100, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic, TraceTo = cooldownTrace },
            cooldownHost, new FakeRateHost(cooldownTrace, true, true));
        Check(cooldownAtBoundary.Eligibility.Allowed &&
              cooldownAtBoundary.Gate == HeroMagicCastGate.CooldownNotReady,
            "both recovered caller sites use strict elapsed > cooldown");
        Check(cooldownTrace.SequenceEqual([
            "environment:116", "lookup:116", "warrior:116", "rate:Wizard:116",
            "tick", "last:116", "cooldown:116"]),
            "callback order is eligibility, first rate check, then now/last/cooldown");

        cooldownTrace.Clear();
        var strictReady = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill116, 200, false,
            new HeroMagicResources(100, 100, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic, TraceTo = cooldownTrace },
            new FakeCooldownHost(cooldownTrace, 201, 100, 100),
            new FakeRateHost(cooldownTrace, true, true));
        Check(strictReady.Ready && cooldownTrace.TakeLast(2).SequenceEqual([
            "cooldown:116", "rate:Wizard:116"]) &&
              cooldownTrace.Count(x => x == "rate:Wizard:116") == 2,
            "strictly elapsed cooldown triggers the source's second rate roll");

        cooldownTrace.Clear();
        var cooldownWrapped = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill116, 200, false,
            new HeroMagicResources(100, 100, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic, TraceTo = cooldownTrace },
            new FakeCooldownHost(cooldownTrace, 5, 0xFFFFFFFEu, 6),
            new FakeRateHost(cooldownTrace, true, true));
        Check(cooldownWrapped.Ready && cooldownWrapped.Now == 5 &&
              cooldownWrapped.LastUseTick == 0xFFFFFFFEu,
            "cooldown elapsed uses Pascal uint subtraction across wrap (7ms)");

        cooldownTrace.Clear();
        var rateRejectedBeforeCooldown = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill116, 200, false,
            new HeroMagicResources(100, 100, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic, TraceTo = cooldownTrace },
            new FakeCooldownHost(cooldownTrace, 200, 0, 1),
            new FakeRateHost(cooldownTrace, false, true));
        Check(rateRejectedBeforeCooldown.Gate == HeroMagicCastGate.AttackRateRejectedBeforeCooldown &&
              !cooldownTrace.Contains("tick"),
            "first rate rejection short-circuits cooldown reads");

        cooldownTrace.Clear();
        var rateRejectedAfterCooldown = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill117, 200, false,
            new HeroMagicResources(100, 100, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic with { MagicIndex = 117 }, TraceTo = cooldownTrace },
            new FakeCooldownHost(cooldownTrace, 201, 100, 100),
            new FakeRateHost(cooldownTrace, true, false));
        Check(rateRejectedAfterCooldown.Gate == HeroMagicCastGate.AttackRateRejectedAfterCooldown &&
              cooldownTrace.Where(x => x.StartsWith("rate:", StringComparison.Ordinal))
                  .SequenceEqual(["rate:Taoist:117", "rate:Taoist:117"]),
            "skill 117 uses Taoist rate checks both before and after strict cooldown");

        cooldownTrace.Clear();
        var deniedCooldown = HeroMagicEligibility.EvaluateWithCooldown(
            HeroMagicEligibility.Skill116, 200, false,
            new HeroMagicResources(100, 0, 0, false),
            new HeroSkill115NgConfig(false, false, 0, 0),
            new FakeHost { Magic = magic, TraceTo = cooldownTrace },
            new FakeCooldownHost(cooldownTrace, 200, 0, 50),
            new FakeRateHost(cooldownTrace, true, true));
        Check(!deniedCooldown.Eligibility.Allowed && deniedCooldown.Gate == HeroMagicCastGate.EligibilityRejected &&
              cooldownTrace.SequenceEqual([
            "environment:116", "lookup:116", "warrior:116"]),
            "failed eligibility short-circuits cooldown host reads");

        Console.WriteLine("HeroMagicEligibility checks passed.");
    }

    private sealed class FakeHost : IHeroMagicEligibilityHost
    {
        public bool EnvironmentAllowed { get; init; } = true;
        public HeroUserMagic? Magic { get; init; }
        public bool WarriorSkill { get; init; }
        public bool InheritedResult { get; init; }
        public List<string> Events { get; } = new();
        public List<string>? TraceTo { get; init; }
        private List<string> Trace => TraceTo ?? Events;

        public bool IsMagicAllowedInEnvironment(ushort magicIndex)
        {
            Trace.Add($"environment:{magicIndex}");
            return EnvironmentAllowed;
        }

        public HeroUserMagic? FindUserMagic(ushort magicIndex)
        {
            Trace.Add($"lookup:{magicIndex}");
            return Magic;
        }

        public bool IsWarriorSkill(ushort magicIndex)
        {
            Trace.Add($"warrior:{magicIndex}");
            return WarriorSkill;
        }

        public bool AllowInheritedMagic(ushort magicIndex, bool showLowMpHint)
        {
            Trace.Add($"inherited:{magicIndex}:{showLowMpHint}");
            return InheritedResult;
        }
    }

    private sealed class FakeCooldownHost(
        List<string> trace,
        uint now,
        uint last,
        uint interval) : IHeroMagicCooldownHost
    {
        public uint GetTickCount()
        {
            trace.Add("tick");
            return now;
        }

        public uint GetLastUseTick(ushort magicIndex)
        {
            trace.Add($"last:{magicIndex}");
            return last;
        }

        public uint GetMagicCooldown(ushort magicIndex)
        {
            trace.Add($"cooldown:{magicIndex}");
            return interval;
        }
    }

    private sealed class FakeRateHost(
        List<string> trace,
        bool firstResult,
        bool secondResult) : IHeroMagicAttackRateHost
    {
        private int _calls;

        public bool AllowHeroMagicRate(HeroMagicAttackType attackType, ushort magicIndex)
        {
            trace.Add($"rate:{attackType}:{magicIndex}");
            return _calls++ == 0 ? firstResult : secondResult;
        }
    }
}
