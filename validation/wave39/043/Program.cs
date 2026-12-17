using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

sealed class StubObjectRuntime : TBaseObject.IObjectRuntime
{
    public uint TickCount { get; set; }
    public bool CanRun(TBaseObject actor, int sourceX, int sourceY, int destinationX, int destinationY) => false;
    public bool CanWalk(TBaseObject actor, int x, int y, bool allowOccupied) => false;
}

sealed class StubPlayRuntime : IPlayObjectRuntime
{
}

sealed class StubInventoryRuntime : IDummyInventoryRuntime
{
    public bool IsEnoughBag(TPlayObject player) => true;
}

sealed class StubMapRuntime : IDummyMapRuntime
{
    public bool GetNextPosition(int sourceX, int sourceY, int direction, int distance,
        out int x, out int y)
    {
        x = sourceX;
        y = sourceY;
        return false;
    }

    public TBaseObject? GetMovingObjectEx(TBaseObject seeker, int x, int y, bool excludeDead) => null;

    public TGameEvent? GetEvent(int x, int y) => null;

    public TBaseObject? SearchTarget(TDummyObject dummy) => null;

    public bool CanWalk(int x, int y, bool allowOccupied) => false;
}

sealed class StubNpcRuntime : IDummyNpcRuntime
{
    public bool GotoLabel(TDummyObject dummy, string label, bool externalJump) => false;
}

sealed class StubPluginRuntime : IDummyPluginRuntime
{
    public void HookRunBegin(TDummyObject dummy, ref bool handled)
    {
    }

    public void HookRunEnd(TDummyObject dummy)
    {
    }
}

sealed class ProbeException : Exception
{
    public ProbeException(string message) : base(message) { }
}

sealed record CombatCall(string Method, TPlayObject Actor, object? First = null, object? Second = null);

sealed class FakeCombatHost : IPlayCombatRuntime
{
    public List<CombatCall> Calls { get; } = new();
    public int SelectMagicResult { get; set; } = 7;
    public bool ActThinkResult { get; set; } = true;
    public bool StartAttackResult { get; set; } = true;
    public uint MagicCdResult { get; set; } = uint.MaxValue;
    public bool SkillResult { get; set; } = true;
    public string? ThrowOnMethod { get; set; }
    public Exception? Failure { get; set; }
    public Action<TPlayObject>? OnActThink { get; set; }
    public Action<TPlayObject>? OnStartAttack { get; set; }
    public Action<TPlayObject>? OnTryHeroJointAttack { get; set; }

    public int SelectMagic(TPlayObject actor)
    {
        Record(nameof(SelectMagic), actor);
        return SelectMagicResult;
    }

    public bool ActThink(TPlayObject actor, int magicId)
    {
        Record(nameof(ActThink), actor, magicId);
        OnActThink?.Invoke(actor);
        return ActThinkResult;
    }

    public bool StartAttack(TPlayObject actor, int magicId)
    {
        Record(nameof(StartAttack), actor, magicId);
        OnStartAttack?.Invoke(actor);
        return StartAttackResult;
    }

    public uint GetMagicCD(TPlayObject actor, ushort magicId)
    {
        Record(nameof(GetMagicCD), actor, magicId);
        return MagicCdResult;
    }

    public bool AllowUseMagic(TPlayObject actor, ushort magicId, bool showLowMpHit = false)
    {
        Record(nameof(AllowUseMagic), actor, magicId, showLowMpHit);
        return !showLowMpHit;
    }

    public void OpenSuperShiled(TPlayObject actor) => Record(nameof(OpenSuperShiled), actor);

    public void HalfMoonOnOff(TPlayObject actor, bool enabled) =>
        Record(nameof(HalfMoonOnOff), actor, enabled);

    public void SkillCrsOnOff(TPlayObject actor, bool enabled) =>
        Record(nameof(SkillCrsOnOff), actor, enabled);

    public bool AllowFireHitSkill(TPlayObject actor)
    {
        Record(nameof(AllowFireHitSkill), actor);
        return SkillResult;
    }

    public bool AllowSWordHitSkill(TPlayObject actor)
    {
        Record(nameof(AllowSWordHitSkill), actor);
        return SkillResult;
    }

    public bool Allow42HitSkill(TPlayObject actor)
    {
        Record(nameof(Allow42HitSkill), actor);
        return SkillResult;
    }

    public bool Allow66HitSkill(TPlayObject actor, TBaseObject? target)
    {
        Record(nameof(Allow66HitSkill), actor, target);
        return target is not null && SkillResult;
    }

    public bool Allow113HitSkill(TPlayObject actor)
    {
        Record(nameof(Allow113HitSkill), actor);
        return SkillResult;
    }

    public bool Allow115HitSkill(TPlayObject actor)
    {
        Record(nameof(Allow115HitSkill), actor);
        return SkillResult;
    }

    public bool TryHeroJointAttack(TPlayObject actor)
    {
        Record(nameof(TryHeroJointAttack), actor);
        OnTryHeroJointAttack?.Invoke(actor);
        return SkillResult;
    }

    private void Record(string method, TPlayObject actor, object? first = null, object? second = null)
    {
        Calls.Add(new CombatCall(method, actor, first, second));
        if (string.Equals(ThrowOnMethod, method, StringComparison.Ordinal) && Failure is not null)
            throw Failure;
    }
}

static class Program
{
    private const int TestMagic = 7;
    private const uint SkillTickSentinel = 77;

    private static readonly DummyObjectConfiguration ValidationConfiguration = new(
        warriorAttackTime: 1000,
        wizardAttackTime: 1000,
        taoistAttackTime: 1000,
        warriorWalkTime: 500,
        wizardWalkTime: 500,
        taoistWalkTime: 500,
        magicAttackRange: 7,
        attackSpeedDecreaseInterval: 0);

    private static readonly MethodInfo TryAttackTargetMethod =
        typeof(TDummyObject).GetMethod("TryAttackTarget", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("TDummyObject.TryAttackTarget was not found.");

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    private static Exception? Capture(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name))
            .Replace("\r\n", "\n", StringComparison.Ordinal);

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }

    private static string InvokeTryAttackTarget(TDummyObject dummy, int selectMagic, int walkTime)
    {
        object? result = TryAttackTargetMethod.Invoke(dummy, new object[] { selectMagic, walkTime });
        return result?.ToString()
            ?? throw new InvalidOperationException("TDummyObject.TryAttackTarget returned null.");
    }

    private static (TDummyObject Dummy, FakeCombatHost Host, StubObjectRuntime ObjectRuntime) CreateDummy(
        byte job, uint now, uint hitTick, uint skillTick)
    {
        StubObjectRuntime objectRuntime = new() { TickCount = now };
        FakeCombatHost host = new()
        {
            ActThinkResult = false,
            SkillResult = false,
            StartAttackResult = true
        };
        TDummyObject dummy = new(
            "dummy",
            objectRuntime,
            new StubPlayRuntime(),
            ValidationConfiguration,
            new StubInventoryRuntime(),
            new StubMapRuntime(),
            new StubNpcRuntime(),
            new StubPluginRuntime(),
            host)
        {
            m_btJob = job,
            m_dwHitTick = hitTick,
            m_dwMoveTimeTick = now
        };
        dummy.m_SkillUseTick[TestMagic] = skillTick;
        dummy.m_TargetCret = new TBaseObject(objectRuntime);
        return (dummy, host, objectRuntime);
    }

    private static void CheckDummyAttackParity()
    {
        byte[] jobs = [0, 1, 2];

        foreach (byte job in jobs)
        {
            const uint now = 5000;
            (TDummyObject dummy, FakeCombatHost host, _) =
                CreateDummy(job, now, hitTick: 1000, SkillTickSentinel);
            uint? hitTickDuringActThink = null;
            int startAttackCallsDuringActThink = -1;

            host.OnActThink = actor =>
            {
                TDummyObject actorDummy = (TDummyObject)actor;
                hitTickDuringActThink = actorDummy.m_dwHitTick;
                startAttackCallsDuringActThink =
                    host.Calls.Count(call => call.Method == nameof(FakeCombatHost.StartAttack));
                actorDummy.m_TargetCret = null;
            };

            string flow = InvokeTryAttackTarget(dummy, TestMagic, 500);
            Check(flow == "Continue", $"job {job}: nil target after ActThink returns Continue");
            Check(dummy.m_TargetCret is null, $"job {job}: ActThink genuinely cleared the target");
            Check(hitTickDuringActThink == now,
                $"job {job}: m_dwHitTick updated before ActThink runs");
            Check(startAttackCallsDuringActThink == 0,
                $"job {job}: StartAttack has not run during ActThink");
            Check(dummy.m_dwHitTick == now,
                $"job {job}: attack tick remains committed when the target is cleared");
            Check(dummy.m_SkillUseTick[TestMagic] == SkillTickSentinel,
                $"job {job}: skill tick is untouched when the target is cleared");
            Check(!host.Calls.Any(call => call.Method == nameof(FakeCombatHost.StartAttack)),
                $"job {job}: second m_TargetCret check skips StartAttack");

            string[] expectedCalls = job == 0
                ? [nameof(FakeCombatHost.TryHeroJointAttack), nameof(FakeCombatHost.ActThink)]
                : [nameof(FakeCombatHost.ActThink), nameof(FakeCombatHost.TryHeroJointAttack)];
            Check(host.Calls.Select(call => call.Method).SequenceEqual(expectedCalls),
                $"job {job}: callback order ends at the shared nil-target guard without StartAttack");
        }

        foreach (byte job in jobs)
        {
            const uint now = 5000;
            (TDummyObject dummy, FakeCombatHost host, _) =
                CreateDummy(job, now, hitTick: 1000, SkillTickSentinel);
            TBaseObject originalTarget = dummy.m_TargetCret
                ?? throw new InvalidOperationException("Test dummy requires a target.");
            uint? hitTickDuringStart = null;
            uint? skillTickDuringStart = null;
            TBaseObject? targetDuringStart = null;

            host.OnStartAttack = actor =>
            {
                TDummyObject actorDummy = (TDummyObject)actor;
                hitTickDuringStart = actorDummy.m_dwHitTick;
                skillTickDuringStart = actorDummy.m_SkillUseTick[TestMagic];
                targetDuringStart = actorDummy.m_TargetCret;
            };

            string flow = InvokeTryAttackTarget(dummy, TestMagic, 500);
            Check(flow == "Continue", $"job {job}: successful StartAttack returns Continue");
            Check(hitTickDuringStart == now,
                $"job {job}: StartAttack observes the committed m_dwHitTick");
            Check(skillTickDuringStart == SkillTickSentinel,
                $"job {job}: m_SkillUseTick updates only after StartAttack returns true");
            Check(ReferenceEquals(targetDuringStart, originalTarget),
                $"job {job}: retained target reaches StartAttack unchanged");
            Check(ReferenceEquals(dummy.m_TargetCret, originalTarget),
                $"job {job}: StartAttack does not clear the target");
            Check(dummy.m_dwHitTick == now,
                $"job {job}: attack tick stays at the dispatch tick");
            Check(dummy.m_SkillUseTick[TestMagic] == now,
                $"job {job}: successful StartAttack records the current skill tick");

            string[] expectedCalls = job == 0
                ? [nameof(FakeCombatHost.TryHeroJointAttack), nameof(FakeCombatHost.ActThink),
                    nameof(FakeCombatHost.StartAttack)]
                : [nameof(FakeCombatHost.ActThink), nameof(FakeCombatHost.TryHeroJointAttack),
                    nameof(FakeCombatHost.StartAttack)];
            Check(host.Calls.Select(call => call.Method).SequenceEqual(expectedCalls),
                $"job {job}: retained target preserves Delphi callback order");
            CheckCall(host.Calls[^1], nameof(FakeCombatHost.StartAttack), dummy, TestMagic);
        }

        foreach (byte job in jobs)
        {
            const uint now = 5000;
            (TDummyObject dummy, FakeCombatHost host, _) =
                CreateDummy(job, now, hitTick: 1000, SkillTickSentinel);
            host.StartAttackResult = false;

            string flow = InvokeTryAttackTarget(dummy, TestMagic, 500);
            Check(flow == "Continue", $"job {job}: failed StartAttack returns Continue");
            Check(host.Calls.Count(call => call.Method == nameof(FakeCombatHost.StartAttack)) == 1,
                $"job {job}: StartAttack invoked once when it returns false");
            Check(dummy.m_dwHitTick == now,
                $"job {job}: failed StartAttack still retains the committed attack tick");
            Check(dummy.m_SkillUseTick[TestMagic] == SkillTickSentinel,
                $"job {job}: failed StartAttack does not advance m_SkillUseTick");
        }

        foreach (byte job in jobs)
        {
            (TDummyObject dummy, FakeCombatHost host, _) =
                CreateDummy(job, now: 5000, hitTick: 4500, SkillTickSentinel);

            string flow = InvokeTryAttackTarget(dummy, TestMagic, 500);
            Check(flow == "Continue", $"job {job}: cooldown returns Continue");
            Check(host.Calls.Count == 0,
                $"job {job}: attack cooldown blocks all callbacks");
            Check(dummy.m_dwHitTick == 4500,
                $"job {job}: cooldown does not advance m_dwHitTick");
            Check(dummy.m_SkillUseTick[TestMagic] == SkillTickSentinel,
                $"job {job}: cooldown does not advance m_SkillUseTick");
        }

        (TDummyObject equalDummy, FakeCombatHost equalHost, _) =
            CreateDummy(0, now: 5500, hitTick: 4500, SkillTickSentinel);
        _ = InvokeTryAttackTarget(equalDummy, TestMagic, 500);
        Check(equalHost.Calls.Count == 0,
            "attack time equal to elapsed time remains gated by Delphi's strict > comparison");

        (TDummyObject readyDummy, FakeCombatHost readyHost, _) =
            CreateDummy(0, now: 5501, hitTick: 4500, SkillTickSentinel);
        _ = InvokeTryAttackTarget(readyDummy, TestMagic, 500);
        Check(readyDummy.m_SkillUseTick[TestMagic] == 5501 &&
              readyHost.Calls.Count(call => call.Method == nameof(FakeCombatHost.StartAttack)) == 1,
            "one tick past the attack interval dispatches StartAttack and records the skill tick");

        (TDummyObject negativeMagicDummy, FakeCombatHost negativeMagicHost, _) =
            CreateDummy(0, now: 5000, hitTick: 1000, SkillTickSentinel);
        string negativeMagicFlow = InvokeTryAttackTarget(negativeMagicDummy, -1, 500);
        Check(negativeMagicFlow == "Continue",
            "warrior selectMagic -1 skips ActThink and still reaches StartAttack");
        Check(negativeMagicHost.Calls.Select(call => call.Method).SequenceEqual(
                [nameof(FakeCombatHost.TryHeroJointAttack), nameof(FakeCombatHost.StartAttack)]),
            "selectMagic -1 preserves the warrior callback sequence");
        CheckCall(negativeMagicHost.Calls[^1], nameof(FakeCombatHost.StartAttack),
            negativeMagicDummy, 65535);
        Check(negativeMagicDummy.m_SkillUseTick[TestMagic] == SkillTickSentinel,
            "selectMagic -1 never indexes m_SkillUseTick");

        (TDummyObject lastValidMagicDummy, _, _) =
            CreateDummy(0, now: 5000, hitTick: 1000, SkillTickSentinel);
        _ = InvokeTryAttackTarget(lastValidMagicDummy, 300, 500);
        Check(lastValidMagicDummy.m_SkillUseTick[300] == 5000,
            "m_SkillUseTick's final valid index 300 updates like Delphi High(m_SkillUseTick)");

        (TDummyObject outOfRangeMagicDummy, FakeCombatHost outOfRangeMagicHost, _) =
            CreateDummy(0, now: 5000, hitTick: 1000, SkillTickSentinel);
        string outOfRangeFlow = InvokeTryAttackTarget(outOfRangeMagicDummy, 301, 500);
        Check(outOfRangeFlow == "Continue",
            "out-of-range selectMagic 301 still allows StartAttack without indexing skill ticks");
        Check(outOfRangeMagicHost.Calls.Count(call => call.Method == nameof(FakeCombatHost.StartAttack)) == 1,
            "selectMagic 301 dispatches StartAttack once");
        Check(outOfRangeMagicDummy.m_SkillUseTick[TestMagic] == SkillTickSentinel &&
              outOfRangeMagicDummy.m_SkillUseTick[300] == 0,
            "selectMagic 301 leaves every m_SkillUseTick element unchanged");

        (TDummyObject replaceDummy, FakeCombatHost replaceHost, StubObjectRuntime replaceRuntime) =
            CreateDummy(0, now: 5000, hitTick: 1000, SkillTickSentinel);
        TBaseObject replacementTarget = new(replaceRuntime);
        replaceHost.OnActThink = actor =>
            ((TDummyObject)actor).m_TargetCret = replacementTarget;
        _ = InvokeTryAttackTarget(replaceDummy, TestMagic, 500);
        Check(ReferenceEquals(replaceDummy.m_TargetCret, replacementTarget) &&
              replaceHost.Calls.Count(call => call.Method == nameof(FakeCombatHost.StartAttack)) == 1,
            "non-nil replacement target installed by ActThink still reaches StartAttack");

        (TDummyObject exceptionDummy, FakeCombatHost exceptionHost, _) =
            CreateDummy(1, now: 5000, hitTick: 1000, SkillTickSentinel);
        ProbeException actThinkFailure = new("dummy ActThink failure");
        exceptionHost.ThrowOnMethod = nameof(FakeCombatHost.ActThink);
        exceptionHost.Failure = actThinkFailure;
        Exception? caught = Capture(() =>
        {
            _ = InvokeTryAttackTarget(exceptionDummy, TestMagic, 500);
        });
        Check(caught is TargetInvocationException { InnerException: var inner } &&
              ReferenceEquals(inner, actThinkFailure),
            "ActThink exception escapes TryAttackTarget unchanged through reflection");
        Check(exceptionDummy.m_dwHitTick == 5000,
            "ActThink exception leaves the pre-callback attack tick committed");
        Check(!exceptionHost.Calls.Any(call => call.Method == nameof(FakeCombatHost.StartAttack)) &&
              exceptionDummy.m_SkillUseTick[TestMagic] == SkillTickSentinel,
            "ActThink exception skips StartAttack and preserves the skill tick");
    }

    private static void CheckCall(CombatCall call, string method, TPlayObject actor,
        object? first = null, object? second = null)
    {
        Check(call.Method == method && ReferenceEquals(call.Actor, actor) &&
              Equals(call.First, first) && Equals(call.Second, second),
            $"callback payload for {method}: got ({call.Method}, actorMatch={ReferenceEquals(call.Actor, actor)}, " +
            $"first={call.First ?? "<null>"}, second={call.Second ?? "<null>"})");
    }

    public static int Main()
    {
        string objBase = Read("ObjBase.pas");
        string objDummy = Read("ObjDummy.pas");
        string objPlayer = Read("ObjPlayer.pas");
        string objDummyCs = Read("ObjDummy.cs");

        // Pin each delegate to the inherited Delphi entry point and to the
        // caller shapes that force Word conversion at the call boundary.
        foreach (string declaration in new[]
        {
            "function ActThink(wMagicID: Word): Boolean;",
            "function StartAttack(wMagIdx: Word): Boolean;",
            "function SelectMagic(): Integer;",
            "procedure OpenSuperShiled;",
            "procedure HalfMoonOnOff(boSwitch: Boolean);",
            "procedure SkillCrsOnOff(boSwitch: Boolean);",
            "function AllowFireHitSkill(): Boolean;",
            "function AllowSWordHitSkill(): Boolean;",
            "function Allow42HitSkill(): Boolean;",
            "function Allow66HitSkill(Target: TBaseObject): Boolean;",
            "function Allow113HitSkill(): Boolean;",
            "function Allow115HitSkill(): Boolean;",
            "function GetMagicCD(wMagIdx: Word): LongWord;",
            "function AllowUseMagic(wMagIdx: Word; ShowLowMPHit: Boolean = False): Boolean;"
        })
        {
            Check(objBase.Contains(declaration, StringComparison.Ordinal),
                $"ObjBase.pas declaration: {declaration}");
        }

        Check(objPlayer.Contains("TPlayObject = class(TSmartObject)", StringComparison.Ordinal),
            "TPlayObject inherits the combat entry points from TSmartObject");
        foreach (string anchor in new[]
        {
            "nSelectMagic, nWalkTime: Integer;",
            "if (nSelectMagic <> -1) and ActThink(nSelectMagic) then",
            "if ActThink(nSelectMagic) then",
            "if (m_TargetCret <> nil) and StartAttack(nSelectMagic) then",
            "Allow66HitSkill(nil)"
        })
        {
            Check(objDummy.Contains(anchor, StringComparison.Ordinal),
                $"ObjDummy.pas integer-to-Word or nil-target call shape: {anchor}");
        }

        foreach (string anchor in new[]
        {
            "m_MovePath := MovePoint(wMagicID);",
            "m_nMoveIndex := 0;",
            "if (Length(m_MovePath) > 0) and GotoNext() then",
            "m_dwLastActThinkTick := MyGetTickCount;",
            "m_boLastAvoidTarget := True;",
            "m_boLastAvoidTarget := False;",
            "m_dwLastAttackTick := MyGetTickCount;",
            "m_dwTargetFocusTick := MyGetTickCount();",
            "Inc(m_RunPos.nAttackCount);",
            "MainOutMessage('[Exception] TSmartObject:ActThink ' + IntToStr(nError));",
            "MainOutMessage(Format(sExceptionMsg, [Self.m_btRaceServer, wMagIdx]));"
        })
        {
            Check(objBase.Contains(anchor, StringComparison.Ordinal),
                $"ObjBase.pas ordering or exception ownership anchor: {anchor}");
        }

        const string delphiTargetGuard =
            "if (m_TargetCret <> nil) and StartAttack(nSelectMagic) then";
        const string csharpTargetGuard =
            "if (m_TargetCret != null && StartAttack(selectMagic))";
        Check(CountOccurrences(objDummy, delphiTargetGuard) == 3,
            "ObjDummy.pas re-checks m_TargetCret before StartAttack in warrior, wizard, and taoist branches");
        Check(CountOccurrences(objDummyCs, csharpTargetGuard) == 1,
            "staged ObjDummy.cs enforces the Delphi target guard once at the shared StartAttack exit");

        const string delphiHitTickAnchor = "m_dwHitTick := MyGetTickCount();";
        const string csharpHitTickAnchor = "m_dwHitTick = Runtime.TickCount;";
        const string delphiSkillTickAnchor = "m_SkillUseTick[nSelectMagic] := MyGetTickCount;";
        const string csharpSkillTickAnchor = "m_SkillUseTick[selectMagic] = Runtime.TickCount;";
        Check(CountOccurrences(objDummy, delphiHitTickAnchor) == 3,
            "ObjDummy.pas commits m_dwHitTick in all three job branches");
        Check(CountOccurrences(objDummyCs, csharpHitTickAnchor) == 1,
            "staged ObjDummy.cs commits m_dwHitTick once before the shared callbacks");
        Check(CountOccurrences(objDummy, delphiSkillTickAnchor) == 3,
            "ObjDummy.pas updates m_SkillUseTick only under successful StartAttack in every job branch");
        Check(CountOccurrences(objDummyCs, csharpSkillTickAnchor) == 1,
            "staged ObjDummy.cs updates m_SkillUseTick only after successful StartAttack");

        int hitTickIndex = objDummyCs.IndexOf(csharpHitTickAnchor, StringComparison.Ordinal);
        int actThinkIndex = objDummyCs.IndexOf("ActThink(selectMagic)", StringComparison.Ordinal);
        int targetGuardIndex = objDummyCs.IndexOf(csharpTargetGuard, StringComparison.Ordinal);
        int skillTickIndex = objDummyCs.IndexOf(csharpSkillTickAnchor, StringComparison.Ordinal);
        Check(hitTickIndex >= 0 && hitTickIndex < actThinkIndex &&
              actThinkIndex < targetGuardIndex && targetGuardIndex < skillTickIndex,
            "staged ObjDummy.cs preserves attack tick, ActThink, nil guard, and post-attack skill tick order");

        StubObjectRuntime objectRuntime = new();
        StubPlayRuntime playRuntime = new();
        FakeCombatHost host = new()
        {
            SelectMagicResult = 7,
            MagicCdResult = uint.MaxValue
        };
        TPlayObject actor = new("actor", objectRuntime, playRuntime, host);
        TBaseObject target = new(objectRuntime);

        // Exercise every delegation method and pin the exact synchronous call
        // order, actor identity, argument widths, nil target, and result type.
        Check(actor.SelectMagic() == 7, "SelectMagic return value");
        Check(actor.ActThink(7), "ActThink return value");
        Check(actor.StartAttack(7), "StartAttack return value");
        Check(actor.GetMagicCD(ushort.MaxValue) == uint.MaxValue, "GetMagicCD return value");
        Check(actor.AllowUseMagic(22), "AllowUseMagic default ShowLowMPHit=false");
        Check(!actor.AllowUseMagic(22, true), "AllowUseMagic explicit ShowLowMPHit=true");
        Check(actor.AllowUseMagic(22, false), "AllowUseMagic explicit ShowLowMPHit=false");
        actor.OpenSuperShiled();
        actor.HalfMoonOnOff(true);
        actor.HalfMoonOnOff(false);
        actor.SkillCrsOnOff(true);
        actor.SkillCrsOnOff(false);
        Check(actor.AllowFireHitSkill(), "AllowFireHitSkill return value");
        Check(actor.AllowSWordHitSkill(), "AllowSWordHitSkill return value");
        Check(actor.Allow42HitSkill(), "Allow42HitSkill return value");
        Check(!actor.Allow66HitSkill(null), "Allow66HitSkill forwards nil target");
        Check(actor.Allow66HitSkill(target), "Allow66HitSkill forwards non-null target");
        Check(actor.Allow113HitSkill(), "Allow113HitSkill return value");
        Check(actor.Allow115HitSkill(), "Allow115HitSkill return value");
        Check(actor.TryHeroJointAttack(), "TryHeroJointAttack return value");

        string[] expectedOrder =
        [
            "SelectMagic", "ActThink", "StartAttack", "GetMagicCD",
            "AllowUseMagic", "AllowUseMagic", "AllowUseMagic",
            "OpenSuperShiled", "HalfMoonOnOff", "HalfMoonOnOff",
            "SkillCrsOnOff", "SkillCrsOnOff",
            "AllowFireHitSkill", "AllowSWordHitSkill", "Allow42HitSkill",
            "Allow66HitSkill", "Allow66HitSkill", "Allow113HitSkill",
            "Allow115HitSkill", "TryHeroJointAttack"
        ];
        Check(host.Calls.Select(call => call.Method).SequenceEqual(expectedOrder),
            "delegation invokes exactly one host callback per method in caller order");

        CheckCall(host.Calls[0], "SelectMagic", actor);
        CheckCall(host.Calls[1], "ActThink", actor, 7);
        CheckCall(host.Calls[2], "StartAttack", actor, 7);
        CheckCall(host.Calls[3], "GetMagicCD", actor, ushort.MaxValue);
        CheckCall(host.Calls[4], "AllowUseMagic", actor, (ushort)22, false);
        CheckCall(host.Calls[5], "AllowUseMagic", actor, (ushort)22, true);
        CheckCall(host.Calls[6], "AllowUseMagic", actor, (ushort)22, false);
        CheckCall(host.Calls[7], "OpenSuperShiled", actor);
        CheckCall(host.Calls[8], "HalfMoonOnOff", actor, true);
        CheckCall(host.Calls[9], "HalfMoonOnOff", actor, false);
        CheckCall(host.Calls[10], "SkillCrsOnOff", actor, true);
        CheckCall(host.Calls[11], "SkillCrsOnOff", actor, false);
        CheckCall(host.Calls[12], "AllowFireHitSkill", actor);
        CheckCall(host.Calls[13], "AllowSWordHitSkill", actor);
        CheckCall(host.Calls[14], "Allow42HitSkill", actor);
        CheckCall(host.Calls[15], "Allow66HitSkill", actor, null);
        CheckCall(host.Calls[16], "Allow66HitSkill", actor, target);
        CheckCall(host.Calls[17], "Allow113HitSkill", actor);
        CheckCall(host.Calls[18], "Allow115HitSkill", actor);
        CheckCall(host.Calls[19], "TryHeroJointAttack", actor);

        Check(actor.SelectMagic() == 7, "repeated delegation remains on the bound host");
        host.SkillResult = false;
        Check(!actor.Allow66HitSkill(target) && !actor.TryHeroJointAttack(),
            "boolean false results propagate unchanged");
        host.ActThinkResult = false;
        host.StartAttackResult = false;
        Check(!actor.ActThink(7) && !actor.StartAttack(7), "false attack results propagate unchanged");

        // Delphi passes Integer nSelectMagic to Word formal parameters. With
        // range checks disabled this keeps the low 16 bits, including -1->65535.
        host.Calls.Clear();
        (int Input, int Expected)[] wordVectors =
        [
            (-1, 65535),
            (0, 0),
            (65535, 65535),
            (65536, 0),
            (0x12345678, 0x5678),
            (int.MinValue, 0)
        ];
        foreach ((int input, int expected) in wordVectors)
        {
            _ = actor.ActThink(input);
            _ = actor.StartAttack(input);
            CheckCall(host.Calls[^2], "ActThink", actor, expected);
            CheckCall(host.Calls[^1], "StartAttack", actor, expected);
        }
        Check(host.Calls.Count == wordVectors.Length * 2,
            "Word narrowing does not trigger extra host callbacks");

        // SelectMagic's Integer result is not narrowed; narrowing comes only
        // when an ObjDummy caller passes it to the two Word entry points.
        host.SelectMagicResult = int.MinValue;
        Check(actor.SelectMagic() == int.MinValue, "SelectMagic preserves full Int32 range");
        host.SelectMagicResult = int.MaxValue;
        Check(actor.SelectMagic() == int.MaxValue, "SelectMagic preserves Int32.MaxValue");

        // The delegation layer does not synthesize catches around integration
        // faults. Source try/except ownership stays with the bound engine.
        ProbeException thoughtFailure = new("ActThink integration failure");
        FakeCombatHost failingHost = new()
        {
            ThrowOnMethod = nameof(FakeCombatHost.ActThink),
            Failure = thoughtFailure
        };
        TPlayObject failingActor = new("failing", objectRuntime, playRuntime, failingHost);
        Exception? caughtThought = Capture(() => { _ = failingActor.ActThink(7); });
        Check(ReferenceEquals(caughtThought, thoughtFailure) && failingHost.Calls.Count == 1,
            "ActThink host exception propagates once without retry");

        ProbeException attackFailure = new("StartAttack integration failure");
        failingHost.Failure = attackFailure;
        failingHost.ThrowOnMethod = nameof(FakeCombatHost.StartAttack);
        failingHost.Calls.Clear();
        Exception? caughtAttack = Capture(() => { _ = failingActor.StartAttack(7); });
        Check(ReferenceEquals(caughtAttack, attackFailure) && failingHost.Calls.Count == 1,
            "StartAttack host exception propagates once without retry");

        ProbeException toggleFailure = new("OpenSuperShiled integration failure");
        failingHost.Failure = toggleFailure;
        failingHost.ThrowOnMethod = nameof(FakeCombatHost.OpenSuperShiled);
        failingHost.Calls.Clear();
        Exception? caughtToggle = Capture(failingActor.OpenSuperShiled);
        Check(ReferenceEquals(caughtToggle, toggleFailure) && failingHost.Calls.Count == 1,
            "void host exception propagates once without retry");

        // Null runtime arguments and missing bindings are integration errors.
        Exception? nullConstructor = Capture(() =>
            new TPlayObject("null-host", objectRuntime, playRuntime, null!));
        Check(nullConstructor is ArgumentNullException { ParamName: "combatRuntime" },
            "constructor rejects a null combat runtime with ArgumentNullException");

        TPlayObject unbound = new("unbound", objectRuntime, playRuntime);
        var unboundCalls = new (string Name, Action Invoke)[]
        {
            ("SelectMagic", () => { _ = unbound.SelectMagic(); }),
            ("ActThink", () => { _ = unbound.ActThink(7); }),
            ("StartAttack", () => { _ = unbound.StartAttack(7); }),
            ("GetMagicCD", () => { _ = unbound.GetMagicCD(7); }),
            ("AllowUseMagic", () => { _ = unbound.AllowUseMagic(7); }),
            ("OpenSuperShiled", unbound.OpenSuperShiled),
            ("HalfMoonOnOff", () => unbound.HalfMoonOnOff(true)),
            ("SkillCrsOnOff", () => unbound.SkillCrsOnOff(true)),
            ("AllowFireHitSkill", () => { _ = unbound.AllowFireHitSkill(); }),
            ("AllowSWordHitSkill", () => { _ = unbound.AllowSWordHitSkill(); }),
            ("Allow42HitSkill", () => { _ = unbound.Allow42HitSkill(); }),
            ("Allow66HitSkill", () => { _ = unbound.Allow66HitSkill(null); }),
            ("Allow113HitSkill", () => { _ = unbound.Allow113HitSkill(); }),
            ("Allow115HitSkill", () => { _ = unbound.Allow115HitSkill(); }),
            ("TryHeroJointAttack", () => { _ = unbound.TryHeroJointAttack(); })
        };
        foreach ((string name, Action invoke) in unboundCalls)
        {
            Exception? missing = Capture(invoke);
            Check(missing is InvalidOperationException &&
                  missing.Message.Contains(nameof(IPlayCombatRuntime), StringComparison.Ordinal),
                $"unbound {name} fails fast with InvalidOperationException");
        }

        Exception? nullBind = Capture(() => unbound.BindPlayCombatRuntime(null!));
        Check(nullBind is ArgumentNullException { ParamName: "combatRuntime" },
            "BindPlayCombatRuntime rejects null with ArgumentNullException");
        Exception? stillUnbound = Capture(() => { _ = unbound.SelectMagic(); });
        Check(stillUnbound is InvalidOperationException,
            "failed null bind does not replace the missing binding");

        FakeCombatHost boundLater = new() { SelectMagicResult = 41 };
        unbound.BindPlayCombatRuntime(boundLater);
        Check(unbound.SelectMagic() == 41 && boundLater.Calls.Count == 1,
            "legacy construction supports explicit late binding");

        CheckDummyAttackParity();

        Console.WriteLine("Wave39/043 PlayObject combat delegation checks passed.");
        return 0;
    }
}
