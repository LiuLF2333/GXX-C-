using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifyPrefixAndSuffixParsing();
VerifyUserSelectGuardOrderAndData();
VerifyArcherSelectionAndFunds();
VerifyPermissionJumpAndEarlyReturnRules();
VerifyIndexAndFundsBranches();
VerifyExceptionReporting();
Console.WriteLine("Castle official selection policy checks passed.");

static void VerifyPrefixAndSuffixParsing()
{
    var parserHost = new FakeHost();
    Check(CastleOfficialSelectionPolicy.TryMatchPrefix("@@HireGuardNow12", CastleOfficialSelectionPolicy.HireGuardLabel,
        out string suffix) && suffix == "12", "hire prefix comparison ignores case and returns trailing index text");
    Check(!CastleOfficialSelectionPolicy.TryMatchPrefix("@@hireguardnow", CastleOfficialSelectionPolicy.HireArcherLabel,
        out suffix) && suffix == "", "other hire prefix does not match");
    Check(CastleOfficialSelectionPolicy.ParseUnitIndex("1", parserHost) == 0, "one-based index converts to zero-based");
    Check(CastleOfficialSelectionPolicy.ParseUnitIndex("not-a-number", parserHost) == -1, "invalid StrToIntDef input defaults to zero before decrement");
    Check(CastleOfficialSelectionPolicy.ParseUnitIndex("", parserHost) == -1, "empty input defaults to zero before decrement");
}

static void VerifyUserSelectGuardOrderAndData()
{
    var host = new FakeHost { TotalGoldValue = 1000, GuardFeeValue = 300 };
    string data = "@@HireGuardNow2\ramount=comment\rrest";
    CastleOfficialSelectionOutcome result = CastleOfficialSelectionPolicy.UserSelect(data, host, host, host);
    Check(result == CastleOfficialSelectionOutcome.HireCompleted, "hire command dispatched");
    Check(host.PlayerEvents.SequenceEqual([
        "inherited:" + data, "script-label:" + data, "input:amount=comment\rrest",
        "is-master-member", "is-guild-master", "can-jump:@@HireGuardNow2", "goto:@@HireGuardNow2:False",
        "sys:雇佣成功.", "menu:"]), "UserSelect order from inherited handling through menu response");
    Check(host.CastleEvents.SequenceEqual([
        "has-castle", "has-castle", "total-gold", "guard-fee", "parse:2:0", "slot:Guard:1", "under-war", "spawn:Guard:1",
        "guard-fee", "deduct:300", "attach:Guard:1", "is-guard:Guard:1", "direction:Guard:1:3"]),
        "castle funds/index/war/spawn/metadata ordering");
    Check(host.TotalGoldValue - host.Deducted == 700 && host.LastSlot == (CastleHireKind.Guard, 1),
        "guard charge and index value");
}

static void VerifyArcherSelectionAndFunds()
{
    var host = new FakeHost { TotalGoldValue = 1000, ArcherFeeValue = 725 };
    CastleOfficialSelectionOutcome result = CastleOfficialSelectionPolicy.UserSelect("@@hirearchernow3", host, host, host);
    Check(result == CastleOfficialSelectionOutcome.HireCompleted, "archer branch dispatched");
    Check(host.CastleEvents.Contains("archer-fee") && host.LastSlot == (CastleHireKind.Archer, 2),
        "archer gets archer-specific fee and zero-based slot");
    Check(host.CastleEvents.Contains("deduct:725") && host.TotalGoldValue - host.Deducted == 275,
        "archer fee deducted after successful spawn");
    Check(host.PlayerEvents[^1] == "menu:", "archer branch sends empty menu acknowledgement");

    var poor = new FakeHost { TotalGoldValue = 99, GuardFeeValue = 100 };
    Check(CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", poor, poor, poor) ==
          CastleOfficialSelectionOutcome.HireCompleted, "selection reports the branch handled on funds failure");
    Check(poor.CastleEvents.SequenceEqual(["has-castle", "has-castle", "total-gold", "guard-fee"]),
        "funds failure stops before index, slot, and spawn");
    Check(poor.PlayerEvents.TakeLast(2).SequenceEqual(["sys:城内资金不足！", "menu:"]),
        "hire helper warning is followed by the unconditional empty menu response");
}

static void VerifyPermissionJumpAndEarlyReturnRules()
{
    var forbidden = new FakeHost { MasterGuildMember = false };
    Check(CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", forbidden, forbidden, forbidden) ==
          CastleOfficialSelectionOutcome.NoPermission, "nonmaster permission branch");
    Check(forbidden.PlayerEvents.SequenceEqual([
        "inherited:@@hireguardnow1", "script-label:@@hireguardnow1", "input:",
        "is-master-member", "menu:你没有权利使用"]), "permission denial precedes jump and hire work");
    Check(forbidden.CastleEvents.SequenceEqual(["has-castle"]), "denied player does not read hire state");

    var cannotJump = new FakeHost { CanJump = false };
    Check(CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", cannotJump, cannotJump, cannotJump) ==
          CastleOfficialSelectionOutcome.LabelCannotJump, "unlisted script label cannot dispatch");
    Check(cannotJump.PlayerEvents.TakeLast(2).SequenceEqual(["can-jump:@@hireguardnow1", "goto:@@hireguardnow1:True"]),
        "GotoLable(force=true) still runs before rejecting unavailable jump");
    Check(!cannotJump.PlayerEvents.Any(x => x.StartsWith("menu:", StringComparison.Ordinal)) &&
          !cannotJump.CastleEvents.Contains("total-gold"), "rejected jump performs no hire/menu response");

    var emptyMessage = new FakeHost();
    Check(CastleOfficialSelectionPolicy.UserSelect("@@sendmsg", emptyMessage, emptyMessage, emptyMessage) ==
          CastleOfficialSelectionOutcome.EmptySendMessage, "empty sendmsg early exit");
    Check(emptyMessage.PlayerEvents.TakeLast(3).SequenceEqual([
        "is-master-member", "is-guild-master", "can-jump:@@sendmsg"]),
        "empty sendmsg exits after jump permission query but before GotoLable");

    var noCastle = new FakeHost { HasCastleValue = false };
    Check(CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", noCastle, noCastle, noCastle) ==
          CastleOfficialSelectionOutcome.NoCastle, "missing castle branch");
    Check(noCastle.PlayerEvents.SequenceEqual(["inherited:@@hireguardnow1", "sys:NPC不属于城堡！"]),
        "inherited runs before no-castle error and parser state is untouched");
}

static void VerifyIndexAndFundsBranches()
{
    VerifyInvalidHireIndex("@@hireguardnow0", "guard zero suffix maps to -1");
    VerifyInvalidHireIndex("@@hireguardnow5", "guard suffix at array length maps one past end");
    VerifyInvalidHireIndex("@@hireguardnow6", "guard suffix above array length is rejected");
    VerifyInvalidHireIndex("@@hireguardnowbad", "malformed guard suffix defaults to -1 and is rejected");
    VerifyInvalidHireIndex("@@hirearchernow0", "archer zero suffix maps to -1");
    VerifyInvalidHireIndex("@@hirearchernow13", "archer suffix at array length maps one past end");
    VerifyInvalidHireIndex("@@hirearchernowbad", "malformed archer suffix defaults to -1 and is rejected");

    VerifyValidHireIndex("@@hireguardnow1", CastleHireKind.Guard, 0, "first guard slot");
    VerifyValidHireIndex("@@hireguardnow4", CastleHireKind.Guard, 3, "last guard slot");
    VerifyValidHireIndex("@@hirearchernow1", CastleHireKind.Archer, 0, "first archer slot");
    VerifyValidHireIndex("@@hirearchernow12", CastleHireKind.Archer, 11, "last archer slot");

    var order = new FakeHost { TotalGoldValue = 5, GuardFeeValue = 10 };
    _ = CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", order, order, order);
    Check(order.CastleEvents.Take(4).SequenceEqual(["has-castle", "has-castle", "total-gold", "guard-fee"]),
        "castle presence, total funds, then configured fee are read in source order");
}

static void VerifyInvalidHireIndex(string selection, string message)
{
    var host = new FakeHost { TotalGoldValue = 1000, GuardFeeValue = 1, ArcherFeeValue = 1 };
    Check(CastleOfficialSelectionPolicy.UserSelect(selection, host, host, host) ==
          CastleOfficialSelectionOutcome.HireCompleted, message + " is handled as a hire selection");
    Check(host.CastleEvents.Last().StartsWith("parse:", StringComparison.Ordinal),
        message + " is rejected before any slot access or spawn");
    Check(!host.CastleEvents.Any(x => x.StartsWith("slot:", StringComparison.Ordinal) ||
                                       x.StartsWith("spawn:", StringComparison.Ordinal)),
        message + " performs no indexed castle operation");
    Check(host.PlayerEvents.TakeLast(2).SequenceEqual(["sys:指令错误！", "menu:"]),
        message + " sends an invalid-index message then the menu acknowledgement");
}

static void VerifyValidHireIndex(string selection, CastleHireKind kind, int zeroBasedIndex, string message)
{
    var host = new FakeHost { TotalGoldValue = 1000, GuardFeeValue = 1, ArcherFeeValue = 1 };
    Check(CastleOfficialSelectionPolicy.UserSelect(selection, host, host, host) ==
          CastleOfficialSelectionOutcome.HireCompleted, message + " selection is handled");
    Check(host.LastSlot == (kind, zeroBasedIndex), message + " maps to the expected zero-based array index");
    Check(host.CastleEvents.Contains($"spawn:{kind}:{zeroBasedIndex}"), message + " is spawned");
}

static void VerifyExceptionReporting()
{
    var host = new FakeHost { ThrowOnGoto = true };
    Check(CastleOfficialSelectionPolicy.UserSelect("@@hireguardnow1", host, host, host) ==
          CastleOfficialSelectionOutcome.ExceptionReported, "UserSelect exception handler catches callback failures");
    Check(host.DiagnosticsEvents.Single() == "report:[Exception] TCastleManager.UserSelect... InvalidOperationException",
        "exception diagnostic prefix and type");
    Check(!host.CastleEvents.Contains("total-gold"), "callback exception halts later branch calls");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class FakeHost : ICastleOfficialSelectionPlayer, ICastleOfficialSelectionCastle, ICastleOfficialSelectionDiagnostics
{
    public bool HasCastleValue { get; init; } = true;
    public int TotalGoldValue { get; init; }
    public int GuardFeeValue { get; init; }
    public int ArcherFeeValue { get; init; }
    public bool MasterGuildMember { get; init; } = true;
    public bool IsGuildMasterValue { get; init; } = true;
    public bool CanJump { get; init; } = true;
    public bool UnderWarValue { get; init; }
    public bool SlotOccupied { get; init; }
    public bool SpawnSucceeds { get; init; } = true;
    public bool SpawnedIsGuard { get; init; } = true;
    public bool ThrowOnGoto { get; init; }
    public List<string> PlayerEvents { get; } = [];
    public List<string> CastleEvents { get; } = [];
    public List<string> DiagnosticsEvents { get; } = [];
    public int Deducted { get; private set; }
    public (CastleHireKind Kind, int Index)? LastSlot { get; private set; }

    bool ICastleOfficialSelectionCastle.HasCastle { get { CastleEvents.Add("has-castle"); return HasCastleValue; } }
    int ICastleOfficialSelectionCastle.TotalGold { get { CastleEvents.Add("total-gold"); return TotalGoldValue; } }
    int ICastleOfficialSelectionCastle.GuardFee { get { CastleEvents.Add("guard-fee"); return GuardFeeValue; } }
    int ICastleOfficialSelectionCastle.ArcherFee { get { CastleEvents.Add("archer-fee"); return ArcherFeeValue; } }
    bool ICastleOfficialSelectionCastle.UnderWar { get { CastleEvents.Add("under-war"); return UnderWarValue; } }
    bool ICastleOfficialSelectionPlayer.IsMasterGuildMember { get { PlayerEvents.Add("is-master-member"); return MasterGuildMember; } }
    bool ICastleOfficialSelectionPlayer.IsGuildMaster { get { PlayerEvents.Add("is-guild-master"); return IsGuildMasterValue; } }

    public int ParseIntegerOrDefault(string value, int defaultValue)
    {
        CastleEvents.Add($"parse:{value}:{defaultValue}");
        return int.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int parsed) ? parsed : defaultValue;
    }

    public void InheritedUserSelect(string selectionData) => PlayerEvents.Add("inherited:" + selectionData);
    public void SetScriptLabel(string originalSelectionData) => PlayerEvents.Add("script-label:" + originalSelectionData);
    public void SetInputData(string inputData) => PlayerEvents.Add("input:" + inputData);
    public bool LabelIsCanJump(string label) { PlayerEvents.Add("can-jump:" + label); return CanJump; }
    public void GotoLabel(string label, bool force)
    {
        PlayerEvents.Add($"goto:{label}:{force}");
        if (ThrowOnGoto) throw new InvalidOperationException("goto failed");
    }
    public void SendMenuOk(string message) => PlayerEvents.Add("menu:" + message);
    public void SendSystemMessage(string text, bool error) => PlayerEvents.Add("sys:" + text);
    public bool IsSlotOccupied(CastleHireKind kind, int zeroBasedIndex)
    {
        CastleEvents.Add($"slot:{kind}:{zeroBasedIndex}");
        LastSlot = (kind, zeroBasedIndex);
        return SlotOccupied;
    }
    public bool Spawn(CastleHireKind kind, int zeroBasedIndex)
    {
        CastleEvents.Add($"spawn:{kind}:{zeroBasedIndex}");
        return SpawnSucceeds;
    }
    public void DeductGold(int amount) { CastleEvents.Add("deduct:" + amount); Deducted += amount; }
    public void AttachCastle(CastleHireKind kind, int zeroBasedIndex) => CastleEvents.Add($"attach:{kind}:{zeroBasedIndex}");
    public bool SpawnedUnitIsGuard(CastleHireKind kind, int zeroBasedIndex)
    {
        CastleEvents.Add($"is-guard:{kind}:{zeroBasedIndex}");
        return SpawnedIsGuard;
    }
    public void SetDirection(CastleHireKind kind, int zeroBasedIndex, int direction) => CastleEvents.Add($"direction:{kind}:{zeroBasedIndex}:{direction}");
    public void Report(string prefix, Exception exception) => DiagnosticsEvents.Add($"report:{prefix}{exception.GetType().Name}");
}
