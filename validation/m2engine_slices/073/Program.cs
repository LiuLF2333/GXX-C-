using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var settings = new TestSettings();
var controls = new TestControls();
FunctionConfigAuxOpen.ProjectWinLottery(settings, controls);
Check(controls.Trace.SequenceEqual(new[]
{
    "rate.max:100000", "rate.pos:30000",
    "tier1.max:30000", "tier1.min:1002",
    "tier2.max:2001", "tier2.min:2002",
    "tier3.max:3002", "tier3.min:3003",
    "tier4.max:4003", "tier4.min:4004",
    "tier5.max:5004", "tier5.min:5005",
    "tier6.max:6005", "tier6.min:6006", "rate.min:2001",
    "tier1.pos:2001", "tier2.pos:3002", "tier3.pos:4003", "tier4.pos:5004", "tier5.pos:6005", "tier6.pos:7006",
    "tier1.gold:1100", "tier2.gold:1200", "tier3.gold:1300", "tier4.gold:1400", "tier5.gold:1500", "tier6.gold:1600"
}), "RefWinLottery control bounds, positions and gold projection order: " + string.Join(" | ", controls.Trace));

var cancelSettings = new TestSettings();
var cancelControls = new TestControls();
var cancelHost = new TestHost(cancelSettings, cancelControls) { Confirm = false };
Check(!FunctionConfigAuxOpen.RestoreWinLotteryDefaults(cancelHost), "cancel return value");
Check(cancelHost.Trace.SequenceEqual(new[] { "confirm:是否确认恢复默认设置？:确认信息" }), "cancel only prompts and leaves all fields and controls alone");
Check(cancelSettings.Mutations.Count == 0 && cancelControls.Trace.Count == 0, "cancel has no assignment or projection side effects");

var resetSettings = new TestSettings();
var resetControls = new TestControls();
var resetHost = new TestHost(resetSettings, resetControls) { Confirm = true };
Check(FunctionConfigAuxOpen.RestoreWinLotteryDefaults(resetHost), "confirmed reset return value");
Check(resetHost.Trace.SequenceEqual(new[] { "confirm:是否确认恢复默认设置？:确认信息" }), "confirmation prompt precedes all settings operations");
Check(resetSettings.Mutations.SequenceEqual(new[]
{
    "gold1=1000000", "gold2=200000", "gold3=100000", "gold4=10000", "gold5=1000", "gold6=500",
    "min6=1", "max6=4999", "min5=14000", "max5=15999", "min4=16000", "max4=16149",
    "min3=16150", "max3=16169", "min2=16170", "max2=16179", "min1=16180", "max1=16185", "rate=30000"
}), "source reset field order and descending tier default intervals");
Check(resetSettings.GetMinimum(6) == 1 && resetSettings.GetMaximum(6) == 4_999 &&
      resetSettings.GetMinimum(5) == 14_000 && resetSettings.GetMaximum(5) == 15_999 &&
      resetSettings.GetMinimum(1) == 16_180 && resetSettings.GetMaximum(1) == 16_185,
    "defaults preserve intentionally non-ascending prize-tier values");
Check(resetControls.Trace.Take(15).SequenceEqual(new[]
{
    "rate.max:100000", "rate.pos:30000", "tier1.max:30000", "tier1.min:16180",
    "tier2.max:16185", "tier2.min:16170", "tier3.max:16179", "tier3.min:16150",
    "tier4.max:16169", "tier4.min:16000", "tier5.max:16149", "tier5.min:14000",
    "tier6.max:15999", "tier6.min:1", "rate.min:16185"
}), "default reset invokes RefWinLottery only after assignments and retains adjacent tier bounds");
Check(resetControls.Trace.Last() == "tier6.gold:500", "final projected control is the sixth prize amount");

Console.WriteLine("FunctionConfig lottery defaults and DoOpen projection checks passed.");

sealed class TestSettings : IFunctionConfigWinLotterySettings
{
    private readonly int[] _mins = [1, 1002, 2002, 3003, 4004, 5005, 6006];
    private readonly int[] _maxes = [0, 2001, 3002, 4003, 5004, 6005, 7006];
    private readonly int[] _gold = [0, 1100, 1200, 1300, 1400, 1500, 1600];
    private int _rate = 30_000;
    public List<string> Mutations { get; } = [];
    public int Rate { get => _rate; set { Mutations.Add($"rate={value}"); _rate = value; } }
    public int GetMinimum(int tier) => _mins[tier];
    public int GetMaximum(int tier) => _maxes[tier];
    public int GetGold(int tier) => _gold[tier];
    public void SetMinimum(int tier, int value) { Mutations.Add($"min{tier}={value}"); _mins[tier] = value; }
    public void SetMaximum(int tier, int value) { Mutations.Add($"max{tier}={value}"); _maxes[tier] = value; }
    public void SetGold(int tier, int value) { Mutations.Add($"gold{tier}={value}"); _gold[tier] = value; }
}

sealed class TestControls : IFunctionConfigWinLotteryControls
{
    public List<string> Trace { get; } = [];
    public void SetRateMaximum(int value) => Trace.Add($"rate.max:{value}");
    public void SetRatePosition(int value) => Trace.Add($"rate.pos:{value}");
    public void SetTierMaximum(int tier, int value) => Trace.Add($"tier{tier}.max:{value}");
    public void SetTierMinimum(int tier, int value) => Trace.Add($"tier{tier}.min:{value}");
    public void SetRateMinimum(int value) => Trace.Add($"rate.min:{value}");
    public void SetTierPosition(int tier, int value) => Trace.Add($"tier{tier}.pos:{value}");
    public void SetTierGold(int tier, int value) => Trace.Add($"tier{tier}.gold:{value}");
}

sealed class TestHost(TestSettings settings, TestControls controls) : IFunctionConfigWinLotteryHost
{
    public IFunctionConfigWinLotterySettings Settings { get; } = settings;
    public IFunctionConfigWinLotteryControls Controls { get; } = controls;
    public List<string> Trace { get; } = [];
    public bool Confirm { get; init; }
    public bool ConfirmRestoreDefaults(string message, string caption)
    {
        Trace.Add($"confirm:{message}:{caption}");
        return Confirm;
    }
}
