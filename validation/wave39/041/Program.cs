using GameOfGeeM2.CSharp.M2Engine;

namespace Wave39Validation041;

internal static class Program
{
    private static int Main()
    {
        CheckDelphiSourceAnchors();
        CheckTimingAndMath();
        CheckInheritedAbilityAndLevel();
        CheckRangeRules();
        CheckButchTransferAndConfig();
        CheckSpeedRules();
        CheckTargetAndSkillRules();
        CheckHumanMonsterThinkPolicy();
        CheckCopyMonsterLeashPolicy();
        CheckMoonSpiritRules();

        Console.WriteLine(
            "Wave 39/041 ObjSmartMon decision, timing, range, config, and host-policy checks passed.");
        return 0;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException(
                $"FAILED: {message}: expected {expected}, got {actual}");
    }

    private static void CheckDelphiSourceAnchors()
    {
        string objSmartMon = ReadAnchor("ObjSmartMon.pas");
        string objBase = ReadAnchor("ObjBase.pas");
        string m2Share = ReadAnchor("M2Share.pas");
        string envir = ReadAnchor("Envir.pas");
        string grobal2 = ReadAnchor("Grobal2.pas");
        string m2ServerCfg = ReadAnchor("M2Server.cfg");

        foreach (string anchor in new[]
                 {
                     "m_nDieDropUseItemRate := 30;",
                     "m_nBodyLeathery := 200;",
                     "m_nViewRange := 8;",
                     "m_nButchUseItemRate := 10;",
                     "m_nProtectRange := MonsterConfig.nProtectRange;",
                     "m_boButch := MonsterConfig.boButchUseItem or MonsterConfig.boButchListItem;",
                     "Result := m_boProtectMode and ((abs(m_nInitX - m_nCurrX) > m_nProtectRange) or (abs(m_nInitY - m_nCurrY) > m_nProtectRange) or",
                     "Result := m_boProtectMode and ((abs(m_nInitX - m_TargetCret.m_nCurrX) > m_nProtectRange) or",
                     "m_dwHitTick := m_dwHitTick + LongWord(150 - Min(130, m_Abil.Level * 4));",
                     "Result := IsProperTarget(hiter);",
                     "(abs(m_nCurrX - m_TargetCret.m_nCurrX) + abs(m_nCurrY - m_TargetCret.m_nCurrY)) >",
                     "(abs(m_Master.m_nCurrX - m_TargetCret.m_nCurrX) + abs(m_Master.m_nCurrY - m_TargetCret.m_nCurrY))",
                     "if (wMagIdx < Length(m_UserMagics)) and m_PEnvir.AllowMagics(wMagIdx) then",
                     "if UserMagic.btKey > 0 then",
                     "if inherited AllowUseMagic(wMagIdx, ShowLowMPHit) then",
                     "UserMagic.MagicInfo.btJob = 0 then",
                     "UserMagic.btKey := VK_F1;",
                     "if (nSelectMagic <= 0) and (m_btJob <> 0) and not g_Config.boWarrorAttack then",
                     "if (nSelectMagic <= 0) and (m_btJob = 2) and (m_TargetCret <> nil) then",
                     "NoMagicAttact := False;",
                     "(g_Config.boCopyMonWarrorAttack and NoMagicAttact) or (g_Config.boCopyMon700HPUseBaseAttack and",
                     "(m_TargetCret.m_WAbil.MaxHP < 700))) then",
                     "if AllowUseMagic(SKILL_SHIELD) and (m_wStatusTimeArr[STATE_BUBBLEDEFENCEUP] = 0) then",
                     "AttackTime: Integer;",
                     "nWalkTime := m_ChangeAbility.WalkSpeed;",
                     "AttackTime := g_Config.dwMonsterWarrorAttackTime;",
                     "AttackTime := Max(0, AttackTime - (g_Config.dwIncSpeedDecInterval * m_nHitSpeed));",
                     "nWalkTime := Max(nWalkTime - (g_Config.dwIncMoveSpeedDecInterval * m_nMoveSpeed), 0);",
                     "dwAttackTime := g_Config.dwMagicHitFrameTime + 600;",
                     "dwAttackTime := Max(dwAttackTime - (g_Config.dwIncSpeedDecInterval * m_nAttackSpeed), 0);",
                     "dwAttackTime := Max(dwAttackTime - m_nSpellSpeed * g_ClientConfig.dwIncSpellSpeedDecInterval, 0);",
                     "if (m_boNoAttackMode) then",
                     "if MyGetTickCount - m_dwThinkTick >= 2000 then",
                     "WalkTo(Random(8), False);",
                     "if (MyGetTickCount - m_dwMoveTimeTick > nWalkTime) then",
                     "if (m_btJob = 0) and m_boRunWithAttack and (MyGetTickCount - m_dwLastActThinkTick > nWalkTime) and",
                     "nDir := GetNextDirection(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, m_nCurrX, m_nCurrY);",
                     "nDir := (nDir - 1) mod 8;",
                     "m_PEnvir.GetNextPosition(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, nDir, 1, nX, nY);",
                     "if ((nX <> m_nCurrX) or (nY <> m_nCurrY)) and m_PEnvir.CanWalk(nX, nY, False) then",
                     "m_MovePath := MovePoint(3);",
                     "Result := inherited ActThink(wMagicID);",
                     "if not m_boAliveRebelled then",
                     "if (m_PEnvir <> m_Master.m_PEnvir) or (abs(m_nCurrX - m_Master.m_nCurrX) > 20) or",
                     "(abs(m_nCurrY - m_Master.m_nCurrY) > 20)",
                     "m_Master.GetBackPosition(nX, nY);",
                     "if not m_Master.m_PEnvir.CanWalk(nX, nY, True) then",
                     "for I := 0 to 7 do",
                     "if m_Master.m_PEnvir.GetNextPosition(m_Master.m_nCurrX, m_Master.m_nCurrY, I, 1, nX, nY) then",
                     "SpaceMove(m_Master.m_PEnvir.sMapName, m_nTargetX, m_nTargetY, 1);",
                     "m_nAttackRange := Max(g_Config.nMonthSpiritAttackRange, 4);",
                     "m_nWalkSpeed := _MAX(200, m_nWalkSpeedDB - m_btSlaveMakeLevel * 50);",
                     "m_nWalkDelay := 2000;",
                     "if m_nNextHitTime < 500 then",
                     "m_nNextHitTime := 500;",
                     "tick_diff(m_dwHitTick, MyGetTickCount) > m_nNextHitTime + m_nHitDelay then",
                     "m_dwTargetFocusTick := MyGetTickCount();",
                     "FlyAttack(m_TargetCret);",
                     "BreakHolySeizeMode();",
                     "m_UseItems[Idx].wIndex := 0;",
                     "m_ButchItemList.Delete(Idx);",
                     "OverLapItem := OverLapItems(Player, StdItem, UserItem32.Dura);"
                 })
        {
            RequireContains(objSmartMon, anchor, "ObjSmartMon.pas");
        }

        int useItemReset = objSmartMon.IndexOf(
            "m_UseItems[Idx].wIndex := 0;", StringComparison.Ordinal);
        int listDelete = objSmartMon.IndexOf(
            "m_ButchItemList.Delete(Idx);", StringComparison.Ordinal);
        int overlapLookup = objSmartMon.IndexOf(
            "OverLapItem := OverLapItems(Player, StdItem, UserItem32.Dura);", StringComparison.Ordinal);
        Check(useItemReset >= 0 && useItemReset < overlapLookup,
            "equipment source is cleared before overlap lookup");
        Check(listDelete >= 0 && listDelete < overlapLookup,
            "list source is removed before overlap lookup");

        foreach (string anchor in new[]
                 {
                     "m_nViewRange := 9;",
                     "m_nProtectRange := m_nViewRange;"
                 })
        {
            RequireContains(objBase, anchor, "ObjBase.pas");
        }

        foreach (string anchor in new[]
                 {
                     "Result := High(Cardinal) - tick_start + tick_end;",
                     "dwMonsterWarrorAttackTime: 1200; dwMonsterWizardAttackTime: 1200; dwMonsterTaoistAttackTime: 1200;",
                     "dwMonsterWarrorWalkTime: 500; dwMonsterWizardWalkTime: 500; dwMonsterTaoistWalkTime: 500;",
                     "dwHeroWarrorAttackTime: 700; dwHeroWizardAttackTime: 1200; dwHeroTaoistAttackTime: 1200;",
                     "dwHeroWarrorWalkTime: 500; dwHeroWizardWalkTime: 600; dwHeroTaoistWalkTime: 600;",
                     "dwMoveFrameTime: 600; dwHitFrameTime: 700;",
                     "dwMagicHitFrameTime: 500;",
                     "dwIncSpeedDecInterval: 30; dwIncMoveSpeedDecInterval: 30; dwIncSpellSpeedDecInterval: 30;",
                     "g_ClientConfig.dwIncSpellSpeedDecInterval := g_Config.dwIncSpellSpeedDecInterval;",
                     "FillChar(MonsterConfig^, SizeOf(TPlayMonsterConfig), 0);",
                     "MonsterConfig.nProtectRange := Ini.ReadInteger('Info', 'RestrictRange', 10);"
                 })
        {
            RequireContains(m2Share, anchor, "M2Share.pas");
        }

        foreach (string anchor in new[]
                 {
                     "snX := sX;",
                     "snY := sY;",
                     "if (snX = sX) and (snY = sY) then"
                 })
        {
            RequireContains(envir, anchor, "Envir.pas");
        }

        RequireContains(grobal2, "TAbility = packed record", "Grobal2.pas");
        RequireContains(grobal2, "Level: LongWord; // 0x198", "Grobal2.pas");
        RequireContains(grobal2, "RC_PLAYOBJECT = 0;", "Grobal2.pas");
        RequireContains(grobal2, "RC_HEROOBJECT = 1;", "Grobal2.pas");
        RequireContains(m2ServerCfg, "-$B-", "M2Server.cfg");
        RequireContains(m2ServerCfg, "-$Q-", "M2Server.cfg");
        RequireContains(m2ServerCfg, "-$R-", "M2Server.cfg");
    }

    private static string ReadAnchor(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)).Replace("\r\n", "\n");

    private static void RequireContains(string source, string value, string fileName)
    {
        if (!source.Contains(value, StringComparison.Ordinal))
            throw new InvalidOperationException($"Missing {fileName} anchor: {value}");
    }

    private static void CheckTimingAndMath()
    {
        Equal(5u, TSmartMonsterTiming.Elapsed(10, 15), "direct tick subtraction");
        Equal(uint.MaxValue, TSmartMonsterTiming.Elapsed(10, 9),
            "direct LongWord subtraction wraps modulo 2^32");
        Equal(1u, TSmartMonsterTiming.Elapsed(uint.MaxValue, 0),
            "direct tick subtraction crosses the wrap boundary by one");

        Equal(10u, TSmartMonsterTiming.TickDiff(10, 20), "tick_diff forward interval");
        Equal(uint.MaxValue - 5u, TSmartMonsterTiming.TickDiff(10, 5),
            "tick_diff wrap branch omits the usual +1");
        Equal(0u, TSmartMonsterTiming.TickDiff(uint.MaxValue, 0),
            "tick_diff at uint.MaxValue to zero yields zero");
        Equal(500u, TSmartMonsterTiming.TickDiff(0xFFFFFF00u, 0xF5u),
            "tick_diff boundary is one less than direct unsigned subtraction");
        Equal(uint.MaxValue, TSmartMonsterTiming.TickDiff(0, uint.MaxValue),
            "tick_diff maximum forward interval");

        Equal(7, TSmartMonsterMath.AbsInt32(-7), "AbsInt32 negative value");
        Equal(int.MinValue, TSmartMonsterMath.AbsInt32(int.MinValue),
            "Abs(Int32.MinValue) remains Int32.MinValue under $Q-");
        Equal(int.MinValue, TSmartMonsterMath.DeltaAbs(0, int.MinValue),
            "32-bit subtraction before Abs preserves Int32.MinValue");
        Equal(1, TSmartMonsterMath.DeltaAbs(int.MaxValue, int.MinValue),
            "overflowing coordinate subtraction wraps before Abs");
        Equal(-2147483647, TSmartMonsterMath.ManhattanDistance(0, 0, 1, int.MinValue),
            "Manhattan sum wraps as signed 32-bit");

        Equal((byte)0, TSmartMonsterMath.GetNextDirection(0, 0, 0, -1), "direction up");
        Equal((byte)1, TSmartMonsterMath.GetNextDirection(0, 0, 1, -1), "direction up-right");
        Equal((byte)2, TSmartMonsterMath.GetNextDirection(0, 0, 1, 0), "direction right");
        Equal((byte)3, TSmartMonsterMath.GetNextDirection(0, 0, 1, 1), "direction down-right");
        Equal((byte)4, TSmartMonsterMath.GetNextDirection(0, 0, 0, 1), "direction down");
        Equal((byte)5, TSmartMonsterMath.GetNextDirection(0, 0, -1, 1), "direction down-left");
        Equal((byte)6, TSmartMonsterMath.GetNextDirection(0, 0, -1, 0), "direction left");
        Equal((byte)7, TSmartMonsterMath.GetNextDirection(0, 0, -1, -1), "direction up-left");
        Equal((byte)4, TSmartMonsterMath.GetNextDirection(0, 0, 0, 0), "equal coordinates default down");
        Equal((byte)4, TSmartMonsterMath.GetNextDirection(0, 0, 1, 5),
            "far Y delta clears X when source X is within target X +/- 1");
        Equal((byte)2, TSmartMonsterMath.GetNextDirection(0, 0, 5, -1),
            "far X delta clears Y only for source Y in (target Y - 1, target Y + 1]");
        Equal((byte)3, TSmartMonsterMath.GetNextDirection(0, 0, 5, 1),
            "far X delta keeps Y when source Y is outside the asymmetric correction window");
    }

    private static void CheckInheritedAbilityAndLevel()
    {
        var rules = new TCopyMonAbilityRules(0x12345678u);
        Equal(0x12345678u, rules.CreateTick, "TCopyMon CreateTick");
        Equal(100, rules.InheritedPercent, "TCopyMon inherited percent default");
        Equal(false, rules.AliveRebelled, "TCopyMon AliveRebelled default");
        Equal(8, rules.ViewRange, "TCopyMon view range default");
        Equal(100, rules.RunTimeMilliseconds, "TCopyMon run interval default");

        var baseAbility = TCopyMonAbilitySlice.FromMaster(
            10, 20, 30, 40, 50, 60, 70, 80, 90, 100,
            111, 222, 333, 444);
        Equal(baseAbility, rules.ApplyInheritedPercent(baseAbility, null),
            "100 percent bypasses inherited ability scaling");

        rules.InheritedPercent = 150;
        var master = TCopyMonAbilitySlice.FromMaster(
            7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
            999, 888, 7, 7);
        TCopyMonAbilitySlice scaled = rules.ApplyInheritedPercent(baseAbility, master);
        Equal(10, scaled.AC1, "150% of 7 ties to even");
        Equal(10, scaled.AC2, "AC2 inherited scaling");
        Equal(10, scaled.MAC1, "MAC1 inherited scaling");
        Equal(10, scaled.MAC2, "MAC2 inherited scaling");
        Equal(10, scaled.DC1, "DC1 inherited scaling");
        Equal(10, scaled.DC2, "DC2 inherited scaling");
        Equal(10, scaled.MC1, "MC1 inherited scaling");
        Equal(10, scaled.MC2, "MC2 inherited scaling");
        Equal(10, scaled.SC1, "SC1 inherited scaling");
        Equal(10, scaled.SC2, "SC2 inherited scaling");
        Equal(10u, scaled.MaxHP, "MaxHP inherited scaling");
        Equal(10u, scaled.MaxMP, "MaxMP inherited scaling");
        Equal(111u, scaled.HP, "HP stays unchanged because Delphi lines are commented out");
        Equal(222u, scaled.MP, "MP stays unchanged because Delphi lines are commented out");

        TCopyMonAbilitySlice fromBase = rules.ApplyInheritedPercent(baseAbility with
        {
            AC1 = 7, AC2 = 7, MAC1 = 7, MAC2 = 7,
            DC1 = 7, DC2 = 7, MC1 = 7, MC2 = 7, SC1 = 7, SC2 = 7,
            MaxHP = 7, MaxMP = 7
        }, null);
        Equal(10, fromBase.AC1, "without master the clone base ability is scaled");

        rules.InheritedPercent = 945;
        var extendedSource = TCopyMonAbilitySlice.FromMaster(
            810, 810, 810, 810, 810, 810, 810, 810, 810, 810,
            1, 1, 810, 810);
        TCopyMonAbilitySlice extended = rules.ApplyInheritedPercent(extendedSource, null);
        Equal(7655, extended.AC1, "Win32 Extended intermediate rounding moves above exact tie");
        Equal(7655u, extended.MaxHP, "Extended MaxHP rounding");

        rules.InheritedPercent = 200;
        var wrapped = TCopyMonAbilitySlice.FromMaster(
            int.MaxValue, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, uint.MaxValue, 0);
        TCopyMonAbilitySlice wrappedResult = rules.ApplyInheritedPercent(wrapped, null);
        Equal(-2, wrappedResult.AC1, "Int32 scaling retains unchecked narrowing");
        Equal(4294967294u, wrappedResult.MaxHP, "UInt32 scaling retains unchecked narrowing");

        var levelInfo = new TSmartMonsterLevelInfo(900, 300, 11, 12, 13, 14, 15, 16);
        Equal(baseAbility, TSmartMonsterRules.ApplyLevelInfo(baseAbility, null),
            "missing monster info leaves level stats untouched");
        TCopyMonAbilitySlice withLevel = TSmartMonsterRules.ApplyLevelInfo(baseAbility, levelInfo);
        Equal(900u, withLevel.MaxHP, "level override MaxHP");
        Equal(300u, withLevel.MaxMP, "level override MaxMP");
        Equal(11, withLevel.AC1, "level override AC1");
        Equal(11, withLevel.AC2, "level override AC2");
        Equal(12, withLevel.MAC1, "level override MAC1");
        Equal(12, withLevel.MAC2, "level override MAC2");
        Equal(13, withLevel.DC1, "level override DC1");
        Equal(14, withLevel.DC2, "level override DC2");
        Equal(15, withLevel.MC1, "level override MC1");
        Equal(15, withLevel.MC2, "level override MC2");
        Equal(16, withLevel.SC1, "level override SC1");
        Equal(16, withLevel.SC2, "level override SC2");
        Equal(111u, withLevel.HP, "level override preserves current HP");
        Equal(222u, withLevel.MP, "level override preserves current MP");
    }

    private static void CheckRangeRules()
    {
        var safe = new TSmartMonsterRangeState(
            HasMaster: false,
            ProtectMode: true,
            ProtectRange: 5,
            InitX: 100,
            InitY: 200,
            CurrentX: 105,
            CurrentY: 195,
            LockAttack: false,
            HasTarget: true,
            TargetX: 105,
            TargetY: 205);

        Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safe),
            "home range includes both inclusive boundaries");
        Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safe),
            "target range includes both inclusive boundaries");
        Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safe with { CurrentX = 106 }),
            "home range exceeded on X");
        Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safe with { CurrentY = 194 }),
            "home range exceeded on Y");
        Equal(true, TSmartMonsterRules.IsTargetOutsideHomeRange(safe with { TargetX = 94 }),
            "target range exceeded on X");
        Equal(true, TSmartMonsterRules.IsTargetOutsideHomeRange(safe with { TargetY = 206 }),
            "target range exceeded on Y");
        Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safe with { LockAttack = true }),
            "lock attack trips home range");
        Equal(true, TSmartMonsterRules.IsTargetOutsideHomeRange(safe with { LockAttack = true }),
            "lock attack trips target range");
        Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safe with
        {
            HasMaster = true, CurrentX = 999
        }), "mastered human monster ignores home range");
        Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safe with
        {
            HasMaster = true, TargetX = 999
        }), "mastered human monster ignores target range");
        Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safe with
        {
            HasTarget = false, TargetX = 999
        }), "missing target ignores target range");
        Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safe with
        {
            ProtectMode = false, LockAttack = true
        }), "protect mode gates lock attack");
        Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safe with
        {
            ProtectRange = -1
        }), "negative protect range follows the raw greater-than comparison");

        var wrappedHome = safe with
        {
            InitX = int.MinValue,
            InitY = 0,
            CurrentX = 0,
            CurrentY = 0,
            ProtectRange = 5,
            LockAttack = false
        };
        Equal(false, TSmartMonsterRules.IsOutsideHomeRange(wrappedHome),
            "Abs(Int32.MinValue) stays negative under $Q- and does not trip range");

        var wrappedTarget = safe with
        {
            InitX = int.MinValue,
            InitY = 0,
            TargetX = 0,
            TargetY = 0,
            ProtectRange = 5,
            LockAttack = false
        };
        Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(wrappedTarget),
            "target range uses unchecked 32-bit Abs(Int32.MinValue)");
    }

    private static void CheckButchTransferAndConfig()
    {
        var mergeEvents = new List<string>();
        bool mergeResult = TSmartMonsterRules.TryTransferButchItem(
            () => { mergeEvents.Add("merge"); return true; },
            () => { mergeEvents.Add("add"); return true; },
            () => mergeEvents.Add("consume"));
        Equal(true, mergeResult, "successful stack merge returns true");
        Equal("consume,merge", string.Join(",", mergeEvents),
            "source is consumed before overlap merge and add is skipped");

        var addEvents = new List<string>();
        bool addResult = TSmartMonsterRules.TryTransferButchItem(
            () => { addEvents.Add("merge"); return false; },
            () => { addEvents.Add("add"); return true; },
            () => addEvents.Add("consume"));
        Equal(true, addResult, "successful bag add returns true");
        Equal("consume,merge,add", string.Join(",", addEvents),
            "source is already consumed when bag insertion starts");

        var lostEvents = new List<string>();
        bool lostResult = TSmartMonsterRules.TryTransferButchItem(
            () => { lostEvents.Add("merge"); return false; },
            () => { lostEvents.Add("add"); return false; },
            () => lostEvents.Add("consume"));
        Equal(false, lostResult, "failed merge and full bag returns false");
        Equal("consume,merge,add", string.Join(",", lostEvents),
            "failed merge and bag insertion still leave the source consumed");

        Throws<ArgumentNullException>(() =>
        {
            _ = TSmartMonsterRules.TryTransferButchItem(null!, () => true, () => { });
        }, "null merge callback is rejected");

        var rules = new THumMonConfigRules(4321u);
        Equal(4321u, rules.ThinkTick, "creation tick");
        Equal((byte)0, rules.Job, "default job");
        Equal((byte)0, rules.Gender, "default gender");
        Equal((byte)0, rules.Hair, "default hair");
        Equal(false, rules.NonUseSpellPoint, "default NonUseSpellPoint");
        Equal(false, rules.ProtectMode, "default ProtectMode");
        Equal(9, rules.ProtectRange, "inherited protect range is 9 after view range becomes 8");
        Equal(30, rules.DieDropUseItemRate, "default DieDropUseItemRate");
        Equal(false, rules.ButchUseItem, "default ButchUseItem");
        Equal(10, rules.ButchUseItemRate, "default ButchUseItemRate");
        Equal(false, rules.ButchListItem, "default ButchListItem");
        Equal(false, rules.ButchItemTrigger, "default ButchItemTrigger");
        Equal(0, rules.ButchChargeMode, "default ButchChargeMode");
        Equal(0, rules.ButchChargeCount, "default ButchChargeCount");
        Equal(true, rules.OnlyButchItemDelGold, "default OnlyButchItemDelGold");
        Equal(false, rules.RunWithAttack, "default RunWithAttack");
        Equal(0, rules.RunWithAttackRate, "default RunWithAttackRate");
        Equal(false, rules.NoAttackMode, "default NoAttackMode");
        Equal(false, rules.Butch, "default Butch flag");
        Equal(8, rules.ViewRange, "default view range");
        Equal(200, rules.BodyLeathery, "default body leathery");

        rules.ApplyPlayMonsterConfig(null);
        Equal(9, rules.ProtectRange, "null config leaves constructor defaults");
        Equal(30, rules.DieDropUseItemRate, "null config keeps drop rate");

        var custom = new TSmartMonsterPlayConfig(
            Job: 2,
            Gender: 1,
            Hair: 3,
            NonUseSpellPoint: true,
            ProtectMode: true,
            ProtectRange: 12,
            DieDropUseItemRate: 45,
            ButchUseItem: true,
            ButchUseItemRate: 25,
            ButchListItem: false,
            ButchItemTrigger: true,
            ButchChargeMode: 2,
            ButchChargeCount: 500,
            OnlyButchItemDelGold: false,
            RunWithAttack: true,
            RunWithAttackRate: 7,
            NoAttackMode: true);
        rules.ApplyPlayMonsterConfig(custom);
        Equal((byte)2, rules.Job, "config job copy");
        Equal((byte)1, rules.Gender, "config gender copy");
        Equal((byte)3, rules.Hair, "config hair copy");
        Equal(true, rules.NonUseSpellPoint, "config spell-point flag copy");
        Equal(true, rules.ProtectMode, "config protect mode copy");
        Equal(12, rules.ProtectRange, "config protect range copy");
        Equal(45, rules.DieDropUseItemRate, "config drop rate copy");
        Equal(true, rules.ButchUseItem, "config body-loot flag copy");
        Equal(25, rules.ButchUseItemRate, "config body-loot rate copy");
        Equal(false, rules.ButchListItem, "config list-loot flag copy");
        Equal(true, rules.ButchItemTrigger, "config loot trigger copy");
        Equal(2, rules.ButchChargeMode, "config charge mode copy");
        Equal(500, rules.ButchChargeCount, "config charge count copy");
        Equal(false, rules.OnlyButchItemDelGold, "config charge timing copy");
        Equal(true, rules.RunWithAttack, "config circling flag copy");
        Equal(7, rules.RunWithAttackRate, "config circling rate copy");
        Equal(true, rules.NoAttackMode, "config no-attack copy");
        Equal(true, rules.Butch, "Butch is OR of body and list loot flags");

        rules.ApplyPlayMonsterConfig(custom with
        {
            ButchUseItem = false,
            ButchListItem = true
        });
        Equal(true, rules.Butch, "list loot alone enables Butch");

        var zeroRecord = new TSmartMonsterPlayConfig(
            0, 0, 0, false, false, 0, 0, false, 0, false, false, 0, 0, false, false, 0, false);
        rules.ApplyPlayMonsterConfig(zeroRecord);
        Equal(0, rules.ProtectRange, "present all-zero config overwrites protect range with zero");
        Equal(0, rules.DieDropUseItemRate, "present all-zero config overwrites drop rate");
        Equal(0, rules.ButchUseItemRate, "present all-zero config overwrites loot rate");
        Equal(false, rules.OnlyButchItemDelGold, "present all-zero config clears default charge timing");
        Equal(false, rules.Butch, "present all-zero config disables Butch");
        Equal(4321u, rules.ThinkTick, "config copy leaves creation tick intact");
        Equal(8, rules.ViewRange, "THumMon Create view range is not a config field");
        Equal(200, rules.BodyLeathery, "THumMon Create body leathery is not a config field");
    }

    private static void CheckSpeedRules()
    {
        var defaults = new TSmartMonsterSpeedConfig();
        Equal(1200u, defaults.MonsterWarriorAttackTime, "default monster warrior attack time");
        Equal(1200u, defaults.MonsterWizardAttackTime, "default monster wizard attack time");
        Equal(1200u, defaults.MonsterTaoistAttackTime, "default monster taoist attack time");
        Equal(500u, defaults.MonsterWarriorWalkTime, "default monster warrior walk time");
        Equal(500u, defaults.MonsterWizardWalkTime, "default monster wizard walk time");
        Equal(500u, defaults.MonsterTaoistWalkTime, "default monster taoist walk time");
        Equal(700u, defaults.HeroWarriorAttackTime, "default hero warrior attack time");
        Equal(1200u, defaults.HeroWizardAttackTime, "default hero wizard attack time");
        Equal(1200u, defaults.HeroTaoistAttackTime, "default hero taoist attack time");
        Equal(500u, defaults.HeroWarriorWalkTime, "default hero warrior walk time");
        Equal(600u, defaults.HeroWizardWalkTime, "default hero wizard walk time");
        Equal(600u, defaults.HeroTaoistWalkTime, "default hero taoist walk time");
        Equal(600u, defaults.MoveFrameTime, "default MoveFrameTime");
        Equal(700u, defaults.HitFrameTime, "default HitFrameTime");
        Equal(500u, defaults.MagicHitFrameTime, "default MagicHitFrameTime");
        Equal(30u, defaults.IncSpeedDecInterval, "default attack speed decrement interval");
        Equal(30u, defaults.IncMoveSpeedDecInterval, "default move speed decrement interval");
        Equal(30u, defaults.IncSpellSpeedDecInterval, "default spell speed decrement interval");

        var config = new TSmartMonsterSpeedConfig
        {
            MonsterWarriorAttackTime = 1200,
            MonsterWizardAttackTime = 900,
            MonsterTaoistAttackTime = 950,
            MonsterWarriorWalkTime = 410,
            MonsterWizardWalkTime = 420,
            MonsterTaoistWalkTime = 430,
            HeroWarriorAttackTime = 710,
            HeroWizardAttackTime = 720,
            HeroTaoistAttackTime = 730,
            HeroWarriorWalkTime = 510,
            HeroWizardWalkTime = 520,
            HeroTaoistWalkTime = 530,
            MoveFrameTime = 600,
            HitFrameTime = 700,
            MagicHitFrameTime = 500,
            IncSpeedDecInterval = 30,
            IncMoveSpeedDecInterval = 30,
            IncSpellSpeedDecInterval = 30
        };

        Equal(410u, TSmartMonsterSpeedRules.GetHumanMonsterWalkTime(0, config), "human job 0 walk");
        Equal(420u, TSmartMonsterSpeedRules.GetHumanMonsterWalkTime(1, config), "human job 1 walk");
        Equal(430u, TSmartMonsterSpeedRules.GetHumanMonsterWalkTime(2, config), "human job 2 walk");
        Equal(500u, TSmartMonsterSpeedRules.GetHumanMonsterWalkTime(99, config), "unknown job walk fallback");

        Equal(345u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(0, true, 345, config),
            "positive change-ability WalkSpeed overrides human walk timing");
        Equal((uint)int.MaxValue,
            TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(99, true, int.MaxValue, config),
            "positive WalkSpeed is copied unchanged for any job");
        Equal(410u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(0, true, 0, config),
            "zero change-ability WalkSpeed falls back to job walk timing");
        Equal(410u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(0, true, -5, config),
            "negative change-ability WalkSpeed falls back to job walk timing");
        Equal(410u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(0, false, 345, config),
            "disabled change ability ignores positive WalkSpeed");
        Equal(420u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(1, false, 0, config),
            "wizard walk fallback");
        Equal(430u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(2, false, 0, config),
            "taoist walk fallback");
        Equal(500u, TSmartMonsterSpeedRules.GetHumanMonsterRunWalkTime(99, false, 0, config),
            "unknown job walk fallback");

        Equal(321, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(0, true, 321, 100, config),
            "change-ability positive NextHitTime overrides attack timing");
        Equal(321, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(1, true, 321, 100, config),
            "wizard change-ability positive NextHitTime overrides attack timing");
        Equal(321, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(2, true, 321, 100, config),
            "taoist change-ability positive NextHitTime overrides attack timing");
        Equal(1200, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(0, true, 0, 0, config),
            "zero change NextHitTime keeps default attack timing");
        Equal(1200, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(0, false, 321, 0, config),
            "disabled change ability ignores override");
        Equal(1350, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(0, false, 0, -5, config),
            "negative hit speed increases attack interval");
        Equal(0, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(0, false, 0, 40, config),
            "warrior attack interval clamps to zero");
        Equal(900, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(1, false, 0, 100, config),
            "wizard job ignores warrior hit-speed adjustment");
        Equal(950, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(2, false, 0, 100, config),
            "taoist job uses taoist attack time");
        Equal(0, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(99, false, 0, 40, config),
            "unknown job retains computed warrior base");

        var boundaryConfig = new TSmartMonsterSpeedConfig();
        boundaryConfig.MonsterWarriorAttackTime = uint.MaxValue;
        Equal(0, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, 10, boundaryConfig),
            "LongWord max config narrows to -1 before clamping warrior attack time");
        boundaryConfig.MonsterWarriorAttackTime = 0x80000000u;
        Equal(0, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, 10, boundaryConfig),
            "LongWord high bit config narrows negative before clamping warrior attack time");
        boundaryConfig.MonsterWarriorAttackTime = 2147483000u;
        Equal(-2147454296, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, -1000, boundaryConfig),
            "negative hit speed widens to Int64 and unchecked narrowing retains overflow");
        boundaryConfig.MonsterWarriorAttackTime = 2147483600u;
        Equal(-2147483396, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, -10, boundaryConfig),
            "clamped positive Int64 result narrows to wrapped Int32");
        boundaryConfig.MonsterWarriorAttackTime = (uint)int.MaxValue;
        Equal(int.MaxValue, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, 0, boundaryConfig),
            "Int32 max attack time is preserved");
        boundaryConfig.MonsterWarriorAttackTime = (uint)int.MaxValue + 1u;
        Equal(0, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                0, false, 0, 0, boundaryConfig),
            "Int32 max plus one narrows to negative and clamps to zero");
        boundaryConfig.MonsterWizardAttackTime = 0x80000000u;
        boundaryConfig.MonsterTaoistAttackTime = uint.MaxValue;
        Equal(int.MinValue, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                1, false, 0, 0, boundaryConfig),
            "wizard config narrows directly to Int32");
        Equal(-1, TSmartMonsterSpeedRules.GetHumanMonsterAttackTime(
                2, false, 0, 0, boundaryConfig),
            "taoist config narrows directly to Int32");

        Equal(510u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, false, 100, config),
            "copy monster hero warrior walk time");
        Equal(520u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(1, false, 100, config),
            "copy monster hero wizard walk time");
        Equal(530u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(2, false, 100, config),
            "copy monster hero taoist walk time");
        Equal(500u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(99, false, 100, config),
            "copy monster unknown job walk fallback");
        Equal(600u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, 0, config),
            "inherited master speed keeps MoveFrameTime at zero adjustment");
        Equal(450u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, 5, config),
            "inherited master speed subtracts move-speed interval");
        Equal(0u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, 20, config),
            "inherited master walk time clamps to zero");
        Equal(660u, TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, -2, config),
            "negative move speed extends walk interval");

        Equal(710u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(0, false, 0, 0, config),
            "copy monster hero warrior attack time");
        Equal(720u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(1, false, 0, 0, config),
            "copy monster hero wizard attack time");
        Equal(730u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(2, false, 0, 0, config),
            "copy monster hero taoist attack time");
        Equal(730u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(99, false, 0, 0, config),
            "copy monster unknown job uses hero taoist fallback");
        Equal(700u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(0, true, 0, 0, config),
            "inherited warrior attack time at zero speed");
        Equal(400u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(0, true, 10, 0, config),
            "inherited warrior attack speed decrement");
        Equal(0u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(0, true, 30, 0, config),
            "inherited warrior attack clamps to zero");
        Equal(760u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(0, true, -2, 0, config),
            "negative attack speed extends inherited warrior interval");
        Equal(1100u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(1, true, 0, 0, config),
            "inherited wizard interval is MagicHitFrameTime + 600");
        Equal(800u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(1, true, 0, 10, config),
            "inherited spell interval subtracts IncSpellSpeedDecInterval * spell speed");
        Equal(0u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(2, true, 0, 100, config),
            "inherited spell interval clamps to zero");
        Equal(1160u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(2, true, 0, -2, config),
            "negative spell speed extends interval");

        config.MagicHitFrameTime = uint.MaxValue;
        Equal(299u, TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(1, true, 0, 10, config),
            "MagicHitFrameTime + 600 wraps at 32 bits before spell-speed subtraction");

        var overflowConfig = new TSmartMonsterSpeedConfig
        {
            MoveFrameTime = uint.MaxValue,
            HitFrameTime = uint.MaxValue,
            MagicHitFrameTime = uint.MaxValue
        };
        Equal(4294967265u,
            TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, 1, overflowConfig),
            "copy walk positive speed subtracts from LongWord max without saturation");
        Equal(29999u,
            TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, -1000, overflowConfig),
            "copy walk Int64 positive result truncates low 32 bits after negative speed");
        Equal(29u,
            TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, -1, overflowConfig),
            "copy walk LongWord max plus 30 wraps to 29");
        overflowConfig.MoveFrameTime = 0;
        Equal(30u,
            TSmartMonsterSpeedRules.GetCopyMonsterWalkTime(0, true, -1, overflowConfig),
            "copy walk zero base plus negative speed yields 30");
        overflowConfig.HitFrameTime = uint.MaxValue;
        Equal(29u,
            TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(
                0, true, -1, 0, overflowConfig),
            "copy warrior attack LongWord max plus 30 wraps to 29");
        overflowConfig.HitFrameTime = 0;
        Equal(30u,
            TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(
                0, true, -1, 0, overflowConfig),
            "copy warrior attack zero base plus negative speed yields 30");
        Equal(629u,
            TSmartMonsterSpeedRules.GetCopyMonsterAttackTime(
                1, true, 0, -1, overflowConfig),
            "copy magic attack wraps +600 first, then adds 30 for negative spell speed");
    }

    private static void CheckTargetAndSkillRules()
    {
        Equal(true, TSmartMonsterTargetRules.CanHumanMonsterSetTarget(false, true),
            "proper target allowed normally");
        Equal(false, TSmartMonsterTargetRules.CanHumanMonsterSetTarget(true, true),
            "NoAttackMode blocks target acquisition");
        Equal(false, TSmartMonsterTargetRules.CanHumanMonsterSetTarget(false, false),
            "improper target rejected");

        Equal(true, TSmartMonsterTargetRules.ShouldHumanMonsterSetStruckTarget(
            false, false, true, true), "master relax flag is irrelevant without a master");
        Equal(false, TSmartMonsterTargetRules.ShouldHumanMonsterSetStruckTarget(
            false, true, true, true), "relaxed master blocks struck retarget");
        Equal(true, TSmartMonsterTargetRules.ShouldHumanMonsterSetStruckTarget(
            false, true, false, true), "non-relaxed master allows struck retarget");

        Equal(false, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            false, false, false, 0, 0, false, 0, 0, 1, 0),
            "copy monster requires a proper hitter");
        Equal(false, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, true, true, 0, 0, false, 0, 0, 1, 0),
            "relaxed master blocks copy monster replacement");
        Equal(true, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, false, true, 0, 0, false, 0, 0, 1, 0),
            "no current target selects proper hitter");
        Equal(true, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, false, false, 0, 0, true, 5, 0, 3, 0),
            "copy monster replaces when hitter is closer to itself");
        Equal(false, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, false, false, 0, 0, true, 5, 0, 5, 0),
            "equal monster distance does not replace without a master");
        Equal(false, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, false, false, 0, 0, true, 5, 0, 6, 0),
            "farther hitter does not replace current target");
        Equal(true, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, true, false, 0, 0, true, 5, 0, 6, 0, 10, 0),
            "master distance can replace target when monster distance cannot");
        Equal(false, TSmartMonsterTargetRules.ShouldCopyMonsterReplaceTarget(
            true, true, false, 0, 0, true, 5, 0, 5, 0, 10, 0),
            "equal monster and master distances keep current target");

        Equal(1150u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 0u),
            "level 0 struck tick includes 150 ms delay");
        Equal(1110u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 10u),
            "level 10 struck tick includes 110 ms reduction");
        Equal(1022u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 32u),
            "level 32 struck tick includes 128 ms reduction");
        Equal(1020u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 33u),
            "struck delay reduction caps at 130 ms");
        Equal(1150u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 0x40000000u),
            "LongWord level * 4 wraps to zero before min comparison");
        Equal(1020u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, 0x20000000u),
            "wrapped high-bit level * 4 compares as unsigned and caps at 130 ms");
        Equal(1020u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(1000u, uint.MaxValue),
            "LongWord max level wraps product to 0xFFFFFFFC and caps reduction");
        Equal(9u, TSmartMonsterTargetRules.AddHumanMonsterStruckHitDelay(uint.MaxValue - 10, 33u),
            "struck tick addition wraps as LongWord");

        Equal(true, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            true, 0, true, 0, true), "player master and safe player target are blocked");
        Equal(true, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            true, 1, true, 1, true), "hero master and safe hero target are blocked");
        Equal(false, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            true, 2, true, 0, true), "non-player/hero master is not blocked");
        Equal(false, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            true, 0, true, 2, true), "non-player/hero target is not blocked");
        Equal(false, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            false, 0, true, 0, true), "no master is not blocked");
        Equal(false, TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            true, 0, true, 0, false), "unsafe target is not blocked");

        var magicHost = new FakeMagicHost
        {
            SlotCount = 10,
            MapResult = true,
            InheritedResult = true
        };
        Equal(false, TSmartMonsterSkillRules.AllowCopyMonsterMagic(10, magicHost),
            "magic index at slot count is rejected");
        Equal(0, magicHost.Calls.Count, "slot-count rejection happens before map query");

        magicHost.MapResult = false;
        Equal(false, TSmartMonsterSkillRules.AllowCopyMonsterMagic(1, magicHost),
            "map-disallowed magic rejected");
        Equal("map:1", string.Join(",", magicHost.Calls),
            "map query is the first gate");

        magicHost.Calls.Clear();
        magicHost.MapResult = true;
        magicHost.SetKey(1, 0x70);
        Equal(false, TSmartMonsterSkillRules.AllowCopyMonsterMagic(1, magicHost),
            "missing slot rejected");
        Equal("map:1,slot:1", string.Join(",", magicHost.Calls),
            "slot existence is checked before key");

        magicHost.Calls.Clear();
        magicHost.AddSlot(1, 0);
        Equal(false, TSmartMonsterSkillRules.AllowCopyMonsterMagic(1, magicHost),
            "zero key rejected");
        Equal("map:1,slot:1,key:1", string.Join(",", magicHost.Calls),
            "key check precedes inherited AllowUseMagic");

        magicHost.Calls.Clear();
        magicHost.SetKey(1, 0x70);
        magicHost.InheritedResult = false;
        Equal(false, TSmartMonsterSkillRules.AllowCopyMonsterMagic(1, magicHost),
            "inherited AllowUseMagic can reject magic");
        Equal("map:1,slot:1,key:1,inherited:1", string.Join(",", magicHost.Calls),
            "all four Delphi AllowUseMagic gates are visited in order");

        magicHost.Calls.Clear();
        magicHost.InheritedResult = true;
        Equal(true, TSmartMonsterSkillRules.AllowCopyMonsterMagic(1, magicHost),
            "all AllowUseMagic gates pass");
        Equal("map:1,slot:1,key:1,inherited:1", string.Join(",", magicHost.Calls),
            "successful gate sequence");

        Equal(true, TSmartMonsterSkillRules.IsCopyMonsterAttackMagic(
            new TSmartMonsterMagicSlot(1, true, 1)), "ordinary active magic is offensive");
        Equal(false, TSmartMonsterSkillRules.IsCopyMonsterAttackMagic(
            new TSmartMonsterMagicSlot(1, false, 1)), "missing magic slot is not offensive");
        Equal(false, TSmartMonsterSkillRules.IsCopyMonsterAttackMagic(
            new TSmartMonsterMagicSlot(1, true, 0)), "zero-key magic is not offensive");
        foreach (ushort excluded in new ushort[] { 2, 4, 34, 74 })
        {
            Equal(false, TSmartMonsterSkillRules.IsCopyMonsterAttackMagic(
                new TSmartMonsterMagicSlot(excluded, true, 1)),
                $"excluded skill {excluded} is not offensive magic");
        }
        Equal(true, TSmartMonsterSkillRules.IsCopyMonsterAttackMagic(
            new TSmartMonsterMagicSlot(31, true, 1)),
            "shield is not in the exclusion list for the no-magic check");
        Equal(false, TSmartMonsterSkillRules.ContainsCopyMonsterAttackMagic(
            Array.Empty<TSmartMonsterMagicSlot>()), "empty magic list has no offensive magic");
        Equal(false, TSmartMonsterSkillRules.ContainsCopyMonsterAttackMagic(
            new[]
            {
                new TSmartMonsterMagicSlot(2, true, 1),
                new TSmartMonsterMagicSlot(34, true, 1),
                new TSmartMonsterMagicSlot(74, true, 0)
            }), "only excluded or inactive magic has no offensive magic");
        Equal(true, TSmartMonsterSkillRules.ContainsCopyMonsterAttackMagic(
            new[]
            {
                new TSmartMonsterMagicSlot(2, true, 1),
                new TSmartMonsterMagicSlot(5, true, 1)
            }), "one eligible magic counts as offensive");

        Equal(true, TSmartMonsterSkillRules.ShouldClearHumanMonsterTargetWithoutMagic(
            1, 0, false), "non-warrior human monster clears target without selected magic");
        Equal(true, TSmartMonsterSkillRules.ShouldClearHumanMonsterTargetWithoutMagic(
            2, -1, false), "negative selected magic also clears");
        Equal(false, TSmartMonsterSkillRules.ShouldClearHumanMonsterTargetWithoutMagic(
            1, 1, false), "selected magic retains target");
        Equal(false, TSmartMonsterSkillRules.ShouldClearHumanMonsterTargetWithoutMagic(
            0, 0, false), "warrior human monster does not enter magic clear branch");
        Equal(false, TSmartMonsterSkillRules.ShouldClearHumanMonsterTargetWithoutMagic(
            2, 0, true), "boWarrorAttack retains non-warrior target without magic");

        Equal(false, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 0, true, true, true, false, 1000),
            "copy-warrior-attack fallback retains target with no offensive magic");
        Equal(false, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 0, true, false, false, true, 699),
            "700 HP fallback retains target below 700 MaxHP");
        Equal(true, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 0, true, false, false, true, 700),
            "700 HP fallback clears target at exactly 700 MaxHP");
        Equal(true, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 0, true, false, false, false, 699),
            "without either fallback config the target is cleared");
        Equal(false, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 1, true, false, false, false, 1000), "selected magic skips clear branch");
        Equal(false, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            1, 0, true, false, false, false, 1000), "non-taoist copy monster skips clear branch");
        Equal(false, TSmartMonsterSkillRules.ShouldClearCopyMonsterTargetWithoutMagic(
            2, 0, false, false, false, false, 1000), "missing target skips clear branch");

        Equal(true, TSmartMonsterSkillRules.ShouldCastCopyMonsterShield(1, true, 0),
            "wizard copy monster casts shield when allowed and unbubbled");
        Equal(false, TSmartMonsterSkillRules.ShouldCastCopyMonsterShield(1, true, 1),
            "existing shield status prevents recast");
        Equal(false, TSmartMonsterSkillRules.ShouldCastCopyMonsterShield(1, false, 0),
            "disallowed magic prevents shield");
        Equal(false, TSmartMonsterSkillRules.ShouldCastCopyMonsterShield(0, true, 0),
            "non-wizard does not enter shield branch");

        Equal(0x70, TSmartMonsterSkillRules.GetCopiedMagicKey(0, 42),
            "warrior copied magic gets VK_F1 even from another source key");
        Equal(0x70, TSmartMonsterSkillRules.GetCopiedMagicKey(0, 0),
            "warrior copied magic gets VK_F1 even from zero source key");
        Equal(42, TSmartMonsterSkillRules.GetCopiedMagicKey(1, 42),
            "non-warrior copied magic preserves source key");
        Equal(0, TSmartMonsterSkillRules.GetCopiedMagicKey(2, 0),
            "non-warrior copied magic preserves zero source key");
    }

    private static void CheckHumanMonsterThinkPolicy()
    {
        const ushort magicId = 42;
        var target = new FakeSmartActor { X = 10, Y = 10, RaceServer = 2 };

        var host = NewThinkHost(2000);
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "missing target exits immediately");
        Equal(0, host.FakeMap.ObjCountQueries, "missing target performs no overlap query");

        host = NewThinkHost(2000);
        host.Target = target;
        host.NoAttackMode = true;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "NoAttackMode exits immediately");
        Equal(0, host.FakeMap.ObjCountQueries, "NoAttackMode performs no overlap query");

        var safePlayerMaster = new FakeSmartActor
        {
            RaceServer = TSmartMonsterTargetRules.PlayerRace,
            InSafeZone = true
        };
        host = NewThinkHost(2100);
        host.ThinkTick = 100;
        host.MoveTimeTick = 2100;
        host.Target = target;
        host.InSafeZone = true;
        host.Master = safePlayerMaster;
        host.FakeMap.ObjCount = 3;
        host.FakeMap.NpcCount = 0;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "safe player master does not treat actors as duplicates");
        Equal(2100u, host.ThinkTick, "2000 ms threshold updates ThinkTick");
        Equal(0, host.FakeMap.ObjCountQueries, "actor overlap count is skipped for safe player master");
        Equal(1, host.FakeMap.NpcCountQueries, "NPC overlap count is queried instead");

        host = NewThinkHost(2100);
        host.ThinkTick = 100;
        host.MoveTimeTick = 2100;
        host.Target = target;
        host.InSafeZone = true;
        host.Master = safePlayerMaster;
        host.FakeMap.ObjCount = 3;
        host.FakeMap.NpcCount = 1;
        host.LastActThinkTick = 77;
        host.X = 5;
        host.WalkSucceeds = true;
        host.WalkDeltaX = 1;
        host.EnqueueRandom(3);
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "NPC overlap under safe player master triggers random escape");
        Equal(1, host.WalkCalls.Count, "escape calls WalkTo once");
        Equal((byte)3, host.WalkCalls[0].Direction, "escape uses Random(8) direction");
        Equal(false, host.WalkCalls[0].Run, "escape always walks");
        Equal(6, host.X, "successful escape shifts X");
        Equal(77u, host.LastActThinkTick, "escape returns before LastActThinkTick update");

        var safeHeroMaster = new FakeSmartActor
        {
            RaceServer = TSmartMonsterTargetRules.HeroRace,
            InSafeZone = true
        };
        host = NewThinkHost(2100);
        host.ThinkTick = 100;
        host.MoveTimeTick = 2100;
        host.Target = target;
        host.InSafeZone = true;
        host.Master = safeHeroMaster;
        host.FakeMap.ObjCount = 2;
        host.WalkDeltaX = 1;
        host.EnqueueRandom(4);
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "hero master uses actor overlap count even in safe zone");
        Equal(1, host.FakeMap.ObjCountQueries, "actor overlap queried for hero master");
        Equal(0, host.FakeMap.NpcCountQueries, "NPC overlap not queried for hero master");

        host = NewThinkHost(2100);
        host.ThinkTick = 100;
        host.MoveTimeTick = 2100;
        host.Target = target;
        host.LastActThinkTick = 55;
        host.Job = 1;
        host.ProtectMode = false;
        host.FakeMap.ObjCount = 2;
        host.WalkSucceeds = false;
        host.EnqueueRandom(7);
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "failed duplicate escape falls through to timing logic");
        Equal(1, host.WalkCalls.Count, "failed escape attempted one walk");
        Equal(2100u, host.ThinkTick, "failed escape still leaves updated ThinkTick");
        Equal(55u, host.LastActThinkTick, "no movement window yet leaves LastActThinkTick intact");

        host = NewThinkHost(2099);
        host.ThinkTick = 100;
        host.MoveTimeTick = 2099;
        host.Target = target;
        host.FakeMap.ObjCount = 3;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "1999 ms duplicate interval does not trigger");
        Equal(100u, host.ThinkTick, "below-threshold duplicate check leaves ThinkTick");
        Equal(0, host.FakeMap.ObjCountQueries, "below threshold skips overlap query");

        host = NewThinkHost(1500);
        host.MoveTimeTick = 1000;
        host.Target = target;
        host.SpeedConfig.MonsterWarriorWalkTime = 500;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "walk window uses strict greater-than comparison");
        Equal(0, host.InheritedMagicCalls.Count, "exact walk interval does not run inherited think");

        host.TickCount = 1501;
        host.LastActThinkTick = 123;
        host.InheritedWarriorResult = true;
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "elapsed beyond walk time runs inherited warrior think");
        Equal(1501u, host.LastActThinkTick, "warrior branch updates LastActThinkTick");
        Equal(1, host.InheritedMagicCalls.Count, "warrior branch calls inherited ActThink");
        Equal(magicId, host.InheritedMagicCalls[0], "magic id is forwarded unchanged");

        host = NewThinkHost(3000);
        host.MoveTimeTick = 1000;
        host.LastActThinkTick = 1000;
        host.Target = new FakeSmartActor { X = 10, Y = 10 };
        host.X = 11;
        host.Y = 10;
        host.Job = 0;
        host.RunWithAttack = true;
        host.RunWithAttackRate = 5;
        host.EnqueueRandom(0, 0);
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "adjacent target with circling random success sets an escape cell");
        Equal(2, host.RandomBounds.Count, "circling consumes rate then side selection");
        Equal(5, host.RandomBounds[0], "circling rate random bound");
        Equal(2, host.RandomBounds[1], "circling left/right random bound");
        Equal(1, host.FakeMap.NextPositionQueries.Count, "circling calculates one next cell");
        Equal(10, host.FakeMap.NextPositionQueries[0].OriginX, "next position centered on target X");
        Equal(10, host.FakeMap.NextPositionQueries[0].OriginY, "next position centered on target Y");
        Equal((byte)3, host.FakeMap.NextPositionQueries[0].Direction,
            "target-relative right direction plus one becomes down-right");
        Equal(11, host.LastTargetX, "circle cell X stored");
        Equal(11, host.LastTargetY, "circle cell Y stored");
        Equal(1, host.GotoTargetCalls, "circle success invokes GotoTargetXY");
        Equal(1000u, host.LastActThinkTick, "circle success returns before LastActThinkTick update");

        host = NewThinkHost(3000);
        host.MoveTimeTick = 1000;
        host.LastActThinkTick = 1000;
        host.Target = new FakeSmartActor { X = 10, Y = 10 };
        host.X = 11;
        host.Y = 10;
        host.RunWithAttack = true;
        host.RunWithAttackRate = 5;
        host.EnqueueRandom(0, 0);
        host.FakeMap.Blocked.Add((11, 11));
        host.InheritedWarriorResult = false;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "blocked circle cell falls through to inherited warrior think");
        Equal(0, host.GotoTargetCalls, "blocked circle cell is not stored");
        Equal(3000u, host.LastActThinkTick, "failed circle candidate updates LastActThinkTick");
        Equal(1, host.InheritedMagicCalls.Count, "failed circle candidate calls inherited think");

        host = NewThinkHost(3000);
        host.MoveTimeTick = 1000;
        host.LastActThinkTick = 1000;
        host.Target = new FakeSmartActor { X = 20, Y = 20 };
        host.X = 10;
        host.Y = 10;
        host.RunWithAttack = true;
        host.RunWithAttackRate = 5;
        host.EnqueueRandom(0);
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "non-adjacent circle check falls through");
        Equal(0, host.FakeMap.NextPositionQueries.Count,
            "non-adjacent target does not calculate a circle cell");
        Equal(1, host.RandomBounds.Count, "non-adjacent check still consumes rate random");
        Equal(3000u, host.LastActThinkTick, "non-adjacent fallthrough updates LastActThinkTick");
        Equal(1, host.InheritedMagicCalls.Count, "non-adjacent fallthrough calls inherited think");

        host = NewThinkHost(3000);
        host.MoveTimeTick = 1000;
        host.LastActThinkTick = 1000;
        host.Target = new FakeSmartActor { X = 10, Y = 10 };
        host.X = 10;
        host.Y = 9;
        host.RunWithAttack = true;
        host.RunWithAttackRate = 5;
        host.EnqueueRandom(0, 1);
        host.FakeMap.NextPositionOverride =
            (int sx, int sy, byte direction, int step, out int x, out int y) =>
            {
                x = sx;
                y = sy;
                return false;
            };
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "ActThink ignores GetNextPosition false and still evaluates output coordinates");
        Equal((byte)255, host.FakeMap.NextPositionQueries[0].Direction,
            "byte subtraction (0 - 1) mod 8 narrows to 255 under Delphi rules");
        Equal(1, host.FakeMap.CanWalkQueries.Count, "CanWalk is called despite false helper result");
        Equal(10, host.LastTargetX, "false helper output X is used");
        Equal(10, host.LastTargetY, "false helper output Y is used");
        Equal(1000u, host.LastActThinkTick, "successful false-helper circle returns early");

        host = NewThinkHost(2000);
        host.MoveTimeTick = 1000;
        host.LastActThinkTick = 100;
        host.Target = target;
        host.Job = 2;
        host.ProtectMode = true;
        host.GotoNextResult = true;
        Equal(true, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "protected taoist uses MovePoint(3) path step");
        Equal(2000u, host.LastActThinkTick, "protect branch updates LastActThinkTick");
        Equal(1, host.ProtectRanges.Count, "protect branch assigns one move path");
        Equal(3, host.ProtectRanges[0], "protect path range is 3");
        Equal(1, host.GotoNextCalls, "protect branch invokes GotoNext");
        Equal(0, host.InheritedMagicCalls.Count, "non-warrior protect branch skips inherited think");

        host = NewThinkHost(2000);
        host.MoveTimeTick = 1000;
        host.Target = target;
        host.Job = 2;
        host.ProtectMode = true;
        host.GotoNextResult = false;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "failed GotoNext leaves protect branch false");
        Equal(1, host.ProtectRanges.Count, "failed path still assigned move path");
        Equal(1, host.GotoNextCalls, "failed path still calls GotoNext");

        host = NewThinkHost(2000);
        host.MoveTimeTick = 1000;
        host.Target = target;
        host.Job = 2;
        host.ProtectMode = false;
        Equal(false, THumanMonsterThinkPolicy.ActThink(host, magicId),
            "non-warrior without protect mode returns false");
        Equal(0, host.ProtectRanges.Count, "no move path assigned outside protect mode");
        Equal(0, host.GotoNextCalls, "GotoNext not called outside protect mode");
    }

    private static FakeHumanThinkHost NewThinkHost(uint tick)
    {
        return new FakeHumanThinkHost
        {
            TickCount = tick,
            ThinkTick = tick,
            MoveTimeTick = tick,
            LastActThinkTick = tick
        };
    }

    private static void CheckCopyMonsterLeashPolicy()
    {
        var masterMap = new FakeSmartMap();
        var master = new FakeSmartActor { Map = masterMap, X = 100, Y = 100 };
        var host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 121,
            Y = 100,
            BackX = 101,
            BackY = 101
        };

        Equal(false, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, true),
            "alive-rebelled copy monster skips leash recall");
        Equal(0, host.Calls.Count, "rebelled copy monster makes no host calls");

        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = null,
            X = 121,
            Y = 100
        };
        Equal(false, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "masterless copy monster is not recalled by leash policy");

        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 120,
            Y = 80,
            BackX = 101,
            BackY = 101
        };
        Equal(false, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "exact 20-cell boundaries remain within leash");
        Equal(0, host.Calls.Count, "in-leash copy monster makes no host calls");

        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 121,
            Y = 100,
            BackX = 101,
            BackY = 101
        };
        masterMap.Blocked.Clear();
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "X distance 21 triggers leash recall");
        Equal("getback,delete,settarget,space", string.Join(",", host.Calls),
            "recall host call order");
        Equal(101, host.LastTargetX, "recall target X from master GetBackPosition");
        Equal(101, host.LastTargetY, "recall target Y from master GetBackPosition");
        Equal(1, host.SpaceMoves.Count, "recall issues one SpaceMove");
        Equal("master-map", host.SpaceMoves[0].MapName, "recall uses master map name");
        Equal(101, host.SpaceMoves[0].X, "SpaceMove X");
        Equal(101, host.SpaceMoves[0].Y, "SpaceMove Y");
        Equal((byte)1, host.SpaceMoves[0].Direction, "SpaceMove direction is 1");

        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 100,
            Y = 121,
            BackX = 100,
            BackY = 99
        };
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "Y distance 21 triggers leash recall");

        var otherMap = new FakeSmartMap();
        host = new FakeCopyLeashHost
        {
            Map = otherMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "other-master-map",
            X = 100,
            Y = 100,
            BackX = 101,
            BackY = 101
        };
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "different environment triggers leash recall even at equal coordinates");
        Equal("other-master-map", host.SpaceMoves[0].MapName,
            "wrong-map recall still uses master map name");

        masterMap.Blocked.Clear();
        masterMap.Blocked.Add((100, 99));
        masterMap.Blocked.Add((101, 99));
        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 121,
            Y = 100,
            BackX = 100,
            BackY = 99
        };
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "blocked back position falls back to first walkable neighbor");
        Equal(3, masterMap.NextPositionQueries.Count, "fallback checks directions 0 through 2");
        Equal(101, host.LastTargetX, "fallback neighbor X");
        Equal(100, host.LastTargetY, "fallback neighbor Y");
        Check(masterMap.CanWalkQueries.All(q => q.CheckSafe),
            "all recall CanWalk probes ignore actors (checkSafe=true)");

        var allBlocked = new HashSet<(int X, int Y)>
        {
            (100, 99), (101, 99), (101, 100), (101, 101),
            (100, 101), (99, 101), (99, 100), (99, 99)
        };
        masterMap = new FakeSmartMap();
        foreach ((int x, int y) in allBlocked)
            masterMap.Blocked.Add((x, y));
        master = new FakeSmartActor { Map = masterMap, X = 100, Y = 100 };
        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 121,
            Y = 100,
            BackX = 100,
            BackY = 99
        };
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "recall still happens when every neighbor is blocked");
        Equal(8, masterMap.NextPositionQueries.Count, "fallback scans all eight directions");
        Equal(99, host.LastTargetX, "last probed neighbor X is retained after no walkable result");
        Equal(99, host.LastTargetY, "last probed neighbor Y is retained after no walkable result");
        Equal(9, masterMap.CanWalkQueries.Count, "back position plus eight directions checked");

        masterMap = new FakeSmartMap();
        masterMap.Blocked.Add((100, 99));
        masterMap.NextPositionOverride =
            (int originX, int originY, byte direction, int step, out int x, out int y) =>
            {
                x = 200 + direction;
                y = 300 + direction;
                return false;
            };
        master = new FakeSmartActor { Map = masterMap, X = 100, Y = 100 };
        host = new FakeCopyLeashHost
        {
            Map = masterMap,
            MasterMap = masterMap,
            Master = master,
            MasterMapName = "master-map",
            X = 121,
            Y = 100,
            BackX = 100,
            BackY = 99
        };
        Equal(true, TCopyMonsterLeashPolicy.TryRecallLeashedCopyMonster(host, false),
            "recall still issues SpaceMove when every GetNextPosition returns false");
        Equal(8, masterMap.NextPositionQueries.Count,
            "false helper result still scans all eight directions");
        Equal(1, masterMap.CanWalkQueries.Count,
            "CanWalk is skipped when GetNextPosition returns false");
        Equal(207, host.LastTargetX,
            "last false-helper output X is retained even though coordinates are off-map");
        Equal(307, host.LastTargetY,
            "last false-helper output Y is retained even though coordinates are off-map");
        Equal(207, host.SpaceMoves[0].X, "retained false-helper output X reaches SpaceMove");
        Equal(307, host.SpaceMoves[0].Y, "retained false-helper output Y reaches SpaceMove");
    }

    private static void CheckMoonSpiritRules()
    {
        Equal(4, TMoonSpiritRules.GetConfiguredRange(-10), "negative configured range clamps to 4");
        Equal(4, TMoonSpiritRules.GetConfiguredRange(3), "range below 4 clamps to 4");
        Equal(4, TMoonSpiritRules.GetConfiguredRange(4), "range 4 is preserved");
        Equal(9, TMoonSpiritRules.GetConfiguredRange(9), "larger configured range preserved");

        TMoonSpiritRules.RecalculatedAbility noMaster =
            TMoonSpiritRules.RecalculateAbility(false, 321, 999, 9, 100);
        Equal(321, noMaster.WalkSpeed, "no-master recalculation keeps current walk speed");
        Equal(2000, noMaster.WalkDelay, "recalculation sets walk delay 2000");
        Equal(500, noMaster.NextHitTime, "NextHitTime below 500 clamps to 500");

        TMoonSpiritRules.RecalculatedAbility withMaster =
            TMoonSpiritRules.RecalculateAbility(true, 777, 600, 2, 700);
        Equal(500, withMaster.WalkSpeed, "mastered moon speed subtracts slave make level * 50");
        Equal(700, withMaster.NextHitTime, "NextHitTime at or above 500 preserved");

        TMoonSpiritRules.RecalculatedAbility floorMaster =
            TMoonSpiritRules.RecalculateAbility(true, 777, 350, 4, 499);
        Equal(200, floorMaster.WalkSpeed, "mastered moon speed floors at 200");
        Equal(500, floorMaster.NextHitTime, "NextHitTime 499 clamps to 500");

        var map = new FakeSmartMap();
        var target = new FakeSmartActor
        {
            Map = map,
            X = 0,
            Y = 0,
            RaceServer = TSmartMonsterTargetRules.PlayerRace,
            InSafeZone = true
        };
        var masterPlayer = new FakeSmartActor
        {
            Map = map,
            RaceServer = TSmartMonsterTargetRules.PlayerRace
        };
        var host = NewMoonHost(map, target, 0);
        host.Master = masterPlayer;
        Equal(false, TMoonSpiritRules.AttackTarget(host),
            "player master blocks attack on safe player target");
        Equal(0, host.Calls.Count, "safe-zone block exits before other actions");

        host = NewMoonHost(map, target, 0);
        host.Master = new FakeSmartActor
        {
            Map = map,
            RaceServer = TSmartMonsterTargetRules.HeroRace
        };
        Equal(false, TMoonSpiritRules.AttackTarget(host),
            "hero master blocks attack on safe player target");

        host = NewMoonHost(map, target, 0);
        host.Master = new FakeSmartActor { Map = map, RaceServer = 2 };
        host.TargetX = 55;
        host.TargetY = 55;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "non-player/hero master is not subject to safe-zone block");
        Equal(0, host.Flies.Count, "in-range attack still respects hit cooldown");

        var deadTarget = new FakeSmartActor
        {
            Map = map,
            X = 0,
            Y = 0,
            Dead = true,
            InSafeZone = false
        };
        host = NewMoonHost(map, deadTarget, 0);
        Equal(false, TMoonSpiritRules.AttackTarget(host), "dead target exits");
        Equal(0, host.Calls.Count, "dead target produces no calls");

        var ghostTarget = new FakeSmartActor
        {
            Map = map,
            X = 0,
            Y = 0,
            Ghost = true
        };
        host = NewMoonHost(map, ghostTarget, 0);
        Equal(false, TMoonSpiritRules.AttackTarget(host), "ghost target exits");

        var otherMap = new FakeSmartMap();
        var offMapTarget = new FakeSmartActor { Map = otherMap, X = 0, Y = 0 };
        host = NewMoonHost(map, offMapTarget, 0);
        Equal(false, TMoonSpiritRules.AttackTarget(host),
            "target on another map exits attack path");
        Equal("delete", string.Join(",", host.Calls),
            "different-map target is cleared with DeleteTargetCreat");

        var rangedTarget = new FakeSmartActor { Map = map, X = 5, Y = 0 };
        host = NewMoonHost(map, rangedTarget, 0);
        Equal(false, TMoonSpiritRules.AttackTarget(host), "out-of-range X target exits attack path");
        Equal(1, host.SetTargetXYCalls.Count, "out-of-range same-map target sets walk coordinates");
        Equal(5, host.SetTargetXYCalls[0].X, "walk target X");
        Equal(0, host.SetTargetXYCalls[0].Y, "walk target Y");

        rangedTarget = new FakeSmartActor { Map = map, X = 0, Y = 5 };
        host = NewMoonHost(map, rangedTarget, 0);
        Equal(false, TMoonSpiritRules.AttackTarget(host), "out-of-range Y target exits attack path");

        var boundaryTarget = new FakeSmartActor { Map = map, X = 4, Y = 4 };
        host = NewMoonHost(map, boundaryTarget, 500);
        host.TargetX = 4;
        host.TargetY = 4;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "Chebyshev boundary at attack range is in range even before cooldown");
        Equal(0, host.Flies.Count, "TickDiff exactly 500 does not beat cooldown 500");
        Equal(-1, host.TargetX, "in-range target clears stored TargetX when equal");
        Equal(-1, host.TargetY, "in-range target clears stored TargetY when equal");

        var closeTarget = new FakeSmartActor { Map = map, X = 1, Y = 0 };
        host = NewMoonHost(map, closeTarget, 508);
        host.HitDelay = 7;
        Equal(true, TMoonSpiritRules.AttackTarget(host), "cooldown elapsed attacks in range");
        Equal(508u, host.HitTick, "successful attack records current tick");
        Equal(0, host.HitDelay, "successful attack clears HitDelay");
        Equal("focus:508,fly,break", string.Join(",", host.Calls),
            "attack callbacks run in Delphi order");
        Equal(1, host.Flies.Count, "FlyAttack receives target");
        Check(ReferenceEquals(closeTarget, host.Flies[0]), "FlyAttack target identity");

        host = NewMoonHost(map, closeTarget, 500);
        host.HitDelay = 50;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "cooldown includes positive HitDelay");
        Equal(0, host.Flies.Count, "TickDiff equal to NextHitTime + HitDelay does not attack");

        host = NewMoonHost(map, closeTarget, 551);
        host.HitDelay = 50;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "tick one past NextHitTime + HitDelay attacks");
        Equal(1, host.Flies.Count, "positive HitDelay boundary attacks when exceeded");

        host = NewMoonHost(map, closeTarget, 100);
        host.NextHitTime = int.MaxValue;
        host.HitDelay = 1;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "NextHitTime + HitDelay wraps as Int32 before Int64 comparison");
        Equal(1, host.Flies.Count, "wrapped negative cooldown permits attack");
        Equal(100u, host.HitTick, "wrapped cooldown attack updates HitTick");

        host = NewMoonHost(map, closeTarget, 0xF5u);
        host.HitTick = 0xFFFFFF00u;
        host.NextHitTime = 500;
        host.HitDelay = 0;
        host.TargetX = 77;
        host.TargetY = 77;
        Equal(true, TMoonSpiritRules.AttackTarget(host),
            "in-range moon attack returns true while cooldown is pending");
        Equal(0, host.Flies.Count,
            "tick_diff wraps to 500, not 501, so strict > cooldown does not attack");
        Equal(77, host.TargetX, "nonmatching stored target X is retained");
        Equal(77, host.TargetY, "nonmatching stored target Y is retained");

        host = NewMoonHost(map, null, 100);
        Equal(false, TMoonSpiritRules.AttackTarget(host), "missing target exits");
        Equal(0, host.Calls.Count, "missing target produces no calls");
    }

    private static FakeMoonHost NewMoonHost(FakeSmartMap map, ISmartMonsterActor? target, uint tick)
    {
        return new FakeMoonHost
        {
            TickCount = tick,
            Map = map,
            Target = target,
            X = 0,
            Y = 0,
            AttackRange = 4,
            TargetX = -1,
            TargetY = -1,
            HitTick = 0,
            NextHitTime = 500,
            HitDelay = 0
        };
    }

    private static void Throws<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException("FAILED: " + message);
    }
}

internal delegate bool NextPositionHandler(
    int originX, int originY, byte direction, int step, out int x, out int y);

internal sealed class FakeSmartActor : ISmartMonsterActor
{
    public ISmartMonsterMap? Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public byte RaceServer { get; set; }
    public int Level { get; set; }
    public uint MaxHP { get; set; }
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public bool InSafeZone { get; set; }
    public ISmartMonsterActor? Master { get; set; }
}

internal sealed class FakeMagicHost : ICopyMonsterMagicHost
{
    private readonly HashSet<ushort> _existing = new();
    private readonly Dictionary<ushort, int> _keys = new();

    public int SlotCount { get; set; }
    public bool MapResult { get; set; }
    public bool InheritedResult { get; set; }
    public List<string> Calls { get; } = new();

    public void AddSlot(ushort index, int key)
    {
        _existing.Add(index);
        _keys[index] = key;
    }

    public void RemoveSlot(ushort index)
    {
        _existing.Remove(index);
        _keys.Remove(index);
    }

    public void SetKey(ushort index, int key) => _keys[index] = key;

    public bool MapAllowsMagic(ushort magicIndex)
    {
        Calls.Add($"map:{magicIndex}");
        return MapResult;
    }

    public bool SlotExists(ushort magicIndex)
    {
        Calls.Add($"slot:{magicIndex}");
        return _existing.Contains(magicIndex);
    }

    public int GetSlotKey(ushort magicIndex)
    {
        Calls.Add($"key:{magicIndex}");
        return _keys.GetValueOrDefault(magicIndex);
    }

    public bool InheritedAllowUseMagic(ushort magicIndex)
    {
        Calls.Add($"inherited:{magicIndex}");
        return InheritedResult;
    }
}

internal sealed class FakeHumanThinkHost : IHumanMonsterThinkHost
{
    private readonly Queue<int> _randomValues = new();

    public uint TickCount { get; set; }
    public ISmartMonsterMap Map { get; set; } = new FakeSmartMap();
    public FakeSmartMap FakeMap => (FakeSmartMap)Map;
    public ISmartMonsterActor? Target { get; set; }
    public ISmartMonsterActor? Master { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public bool InSafeZone { get; set; }
    public bool NoAttackMode { get; set; }
    public uint ThinkTick { get; set; }
    public uint MoveTimeTick { get; set; }
    public uint LastActThinkTick { get; set; }
    public int Job { get; set; }
    public bool RunWithAttack { get; set; }
    public int RunWithAttackRate { get; set; }
    public bool ProtectMode { get; set; }
    public TSmartMonsterSpeedConfig SpeedConfig { get; set; } = new();

    public bool WalkSucceeds { get; set; } = true;
    public int WalkDeltaX { get; set; }
    public int WalkDeltaY { get; set; }
    public bool InheritedWarriorResult { get; set; }
    public bool GotoNextResult { get; set; }
    public bool UpdateMoveTickOnGotoNext { get; set; } = true;
    public int LastTargetX { get; private set; } = -1;
    public int LastTargetY { get; private set; } = -1;
    public int GotoTargetCalls { get; private set; }
    public int GotoNextCalls { get; private set; }
    public List<int> RandomBounds { get; } = new();
    public List<(byte Direction, bool Run)> WalkCalls { get; } = new();
    public List<ushort> InheritedMagicCalls { get; } = new();
    public List<int> ProtectRanges { get; } = new();

    public void EnqueueRandom(params int[] values)
    {
        foreach (int value in values)
            _randomValues.Enqueue(value);
    }

    public int NextRandom(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        return _randomValues.Count > 0 ? _randomValues.Dequeue() : 0;
    }

    public bool WalkTo(byte direction, bool run)
    {
        WalkCalls.Add((direction, run));
        if (!WalkSucceeds)
            return false;
        X += WalkDeltaX;
        Y += WalkDeltaY;
        return true;
    }

    public void SetTargetXY(int x, int y)
    {
        LastTargetX = x;
        LastTargetY = y;
    }

    public void GotoTargetXY()
    {
        GotoTargetCalls++;
    }

    public bool ExecuteInheritedWarriorActThink(ushort magicId)
    {
        InheritedMagicCalls.Add(magicId);
        return InheritedWarriorResult;
    }

    public void AssignProtectMovePath(int range)
    {
        ProtectRanges.Add(range);
    }

    public bool GotoNext()
    {
        GotoNextCalls++;
        if (UpdateMoveTickOnGotoNext)
            MoveTimeTick = TickCount;
        return GotoNextResult;
    }
}

internal sealed class FakeCopyLeashHost : ICopyMonsterLeashHost
{
    public ISmartMonsterMap? Map { get; set; }
    public ISmartMonsterMap? MasterMap { get; set; }
    public string MasterMapName { get; set; } = string.Empty;
    public ISmartMonsterActor? Master { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int BackX { get; set; }
    public int BackY { get; set; }
    public int LastTargetX { get; private set; }
    public int LastTargetY { get; private set; }
    public List<string> Calls { get; } = new();
    public List<(string MapName, int X, int Y, byte Direction)> SpaceMoves { get; } = new();

    public void GetMasterBackPosition(out int x, out int y)
    {
        Calls.Add("getback");
        x = BackX;
        y = BackY;
    }

    public void DeleteTargetCreat() => Calls.Add("delete");

    public void SetTargetXY(int x, int y)
    {
        Calls.Add("settarget");
        LastTargetX = x;
        LastTargetY = y;
    }

    public void SpaceMove(string mapName, int x, int y, byte direction)
    {
        Calls.Add("space");
        SpaceMoves.Add((mapName, x, y, direction));
    }
}

internal sealed class FakeMoonHost : IMoonSpiritAttackHost
{
    public uint TickCount { get; set; }
    public ISmartMonsterMap? Map { get; set; }
    public ISmartMonsterActor? Target { get; set; }
    public ISmartMonsterActor? Master { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int AttackRange { get; set; }
    public int TargetX { get; set; }
    public int TargetY { get; set; }
    public uint HitTick { get; set; }
    public int NextHitTime { get; set; }
    public int HitDelay { get; set; }
    public List<string> Calls { get; } = new();
    public List<ISmartMonsterActor> Flies { get; } = new();
    public List<(int X, int Y)> SetTargetXYCalls { get; } = new();

    public void SetTargetFocusTick(uint tick) => Calls.Add($"focus:{tick}");

    public void FlyAttack(ISmartMonsterActor target)
    {
        Calls.Add("fly");
        Flies.Add(target);
    }

    public void BreakHolySeizeMode() => Calls.Add("break");

    public void DeleteTargetCreat() => Calls.Add("delete");

    public void SetTargetXY(int x, int y)
    {
        Calls.Add("settarget");
        SetTargetXYCalls.Add((x, y));
    }
}

internal sealed class FakeSmartMap : ISmartMonsterMap
{
    private readonly HashSet<(int X, int Y)> _blocked = new();

    public int ObjCount { get; set; }
    public int NpcCount { get; set; }
    public int ObjCountQueries { get; private set; }
    public int NpcCountQueries { get; private set; }
    public bool DefaultCanWalk { get; set; } = true;
    public NextPositionHandler? NextPositionOverride { get; set; }
    public List<(int X, int Y, bool CheckSafe)> CanWalkQueries { get; } = new();
    public List<(int OriginX, int OriginY, byte Direction, int Step)> NextPositionQueries { get; } = new();
    public HashSet<(int X, int Y)> Blocked => _blocked;

    public bool CanWalk(int x, int y, bool checkSafe)
    {
        CanWalkQueries.Add((x, y, checkSafe));
        return DefaultCanWalk && !_blocked.Contains((x, y));
    }

    public bool TryGetNextPosition(
        int originX, int originY, byte direction, int step, out int x, out int y)
    {
        NextPositionQueries.Add((originX, originY, direction, step));
        if (NextPositionOverride is not null)
            return NextPositionOverride(originX, originY, direction, step, out x, out y);

        x = originX;
        y = originY;
        (int dx, int dy) = direction switch
        {
            0 => (0, -1),
            1 => (1, -1),
            2 => (1, 0),
            3 => (1, 1),
            4 => (0, 1),
            5 => (-1, 1),
            6 => (-1, 0),
            7 => (-1, -1),
            _ => (0, 0)
        };
        x += dx * step;
        y += dy * step;
        return x != originX || y != originY;
    }

    public int GetXYObjCount(int x, int y)
    {
        ObjCountQueries++;
        return ObjCount;
    }

    public int GetXYNpcObjCount(int x, int y)
    {
        NpcCountQueries++;
        return NpcCount;
    }
}
