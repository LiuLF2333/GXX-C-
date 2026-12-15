using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;
using GameOfGeeM2.CSharp.DBServer;
using System.Reflection;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var success = new Host();
Wave9_056_ManualRankingRefreshPolicy.OnClick(success);
Check(success.Events.SequenceEqual(new[]
{
    "read-global", "button:False", "tick", "set-tick:1234", "engine", "display", "button:True"
}), "manual refresh follows Delphi statement order");
Check(success.RefreshButtonEnabled, "successful refresh reenables its button");

var globallyBusy = new Host { GlobalRefreshActive = true };
Wave9_056_ManualRankingRefreshPolicy.OnClick(globallyBusy);
Check(globallyBusy.Events.SequenceEqual(new[] { "read-global" }), "global refresh flag short-circuits before button changes");
Check(globallyBusy.RefreshButtonEnabled, "busy short-circuit preserves button state");

var engineFailure = new Host { EngineFailure = new InvalidOperationException("engine") };
ThrowsSame(engineFailure.EngineFailure!, () => Wave9_056_ManualRankingRefreshPolicy.OnClick(engineFailure));
Check(engineFailure.Events.SequenceEqual(new[]
{
    "read-global", "button:False", "tick", "set-tick:1234", "engine"
}), "engine failure short-circuits display and reenable statements");
Check(!engineFailure.RefreshButtonEnabled, "Delphi has no finally reenable on engine failure");

var displayFailure = new Host { DisplayFailure = new InvalidOperationException("display") };
ThrowsSame(displayFailure.DisplayFailure!, () => Wave9_056_ManualRankingRefreshPolicy.OnClick(displayFailure));
Check(displayFailure.Events.SequenceEqual(new[]
{
    "read-global", "button:False", "tick", "set-tick:1234", "engine", "display"
}), "display failure occurs before the final button reenable");
Check(!displayFailure.RefreshButtonEnabled, "Delphi leaves the button disabled if list projection throws");

var tickFailure = new Host { TickFailure = new InvalidOperationException("tick") };
ThrowsSame(tickFailure.TickFailure!, () => Wave9_056_ManualRankingRefreshPolicy.OnClick(tickFailure));
Check(tickFailure.Events.SequenceEqual(new[] { "read-global", "button:False", "tick" }),
    "tick failure prevents engine refresh and leaves the button disabled");
Check(!tickFailure.RefreshButtonEnabled, "tick failure preserves the disabled button state");

// Exercise the production RankingForm button and its handler wiring, rather than
// only invoking the recovered policy directly.
var formHost = new FormHost();
using (var form = new RankingForm(formHost))
{
    form.Show();
    Application.DoEvents();
    var refreshButton = (Button)typeof(RankingForm)
        .GetField("_refresh", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    refreshButton.PerformClick();
    Check(refreshButton.Enabled, "production refresh button reenables after a successful refresh");
    Check(formHost.Events.Take(5).SequenceEqual(new[] { "busy", "tick", "tick-set:1234", "engine", "busy" }),
        "production refresh button runs the engine before displayed-list refresh");
}

var formBusyHost = new FormHost { Busy = true };
using (var form = new RankingForm(formBusyHost))
{
    form.Show();
    Application.DoEvents();
    var refreshButton = (Button)typeof(RankingForm)
        .GetField("_refresh", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    refreshButton.PerformClick();
    Check(refreshButton.Enabled, "production form preserves enabled state when global refresh is already active");
    Check(formBusyHost.Events.SequenceEqual(new[] { "busy" }), "production form exits before ticking or refreshing when busy");
}

var formTickFailure = new FormHost { TickFailure = new InvalidOperationException("tick") };
using (var form = new RankingForm(formTickFailure))
{
    form.Show();
    Application.DoEvents();
    var refreshButton = (Button)typeof(RankingForm)
        .GetField("_refresh", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    try { refreshButton.PerformClick(); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, formTickFailure.TickFailure)) { }
    Check(!refreshButton.Enabled, "production form preserves disabled-button state after tick exception");
    Check(!formTickFailure.Events.Contains("engine"), "production form skips engine refresh after tick exception");
}

var formEngineFailure = new FormHost { EngineFailure = new InvalidOperationException("engine") };
using (var form = new RankingForm(formEngineFailure))
{
    form.Show();
    Application.DoEvents();
    var refreshButton = (Button)typeof(RankingForm)
        .GetField("_refresh", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    try { refreshButton.PerformClick(); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, formEngineFailure.EngineFailure)) { }
    Check(!refreshButton.Enabled, "production form preserves Delphi disabled-button state after engine exception");
    Check(!formEngineFailure.Events.Contains("rank:Humans"), "production form skips rank display after engine exception");
}

var formDisplayFailure = new FormHost { DisplayFailure = new InvalidOperationException("display") };
using (var form = new RankingForm(formDisplayFailure))
{
    form.Show();
    Application.DoEvents();
    var refreshButton = (Button)typeof(RankingForm)
        .GetField("_refresh", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    try { refreshButton.PerformClick(); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, formDisplayFailure.DisplayFailure)) { }
    Check(!refreshButton.Enabled, "production form preserves disabled-button state after list projection exception");
    Check(formDisplayFailure.Events.Contains("rank:Humans"), "production form reaches rank display before projection exception");
}

Console.WriteLine("Wave9/056 manual ranking refresh checks passed.");

static void ThrowsSame(Exception expected, Action action)
{
    try { action(); }
    catch (Exception actual) when (ReferenceEquals(expected, actual)) { return; }
    throw new InvalidOperationException("Expected exact exception propagation.");
}

sealed class Host : IWave9_056_ManualRankingRefreshHost
{
    public List<string> Events { get; } = [];
    public bool GlobalRefreshActive { get; set; }
    public bool RefreshButtonEnabled { get; set; } = true;
    public Exception? TickFailure { get; init; }
    public Exception? EngineFailure { get; init; }
    public Exception? DisplayFailure { get; init; }

    bool IWave9_056_ManualRankingRefreshHost.GlobalRefreshActive
    {
        get { Events.Add("read-global"); return GlobalRefreshActive; }
    }
    bool IWave9_056_ManualRankingRefreshHost.RefreshButtonEnabled
    {
        get => RefreshButtonEnabled;
        set { Events.Add($"button:{value}"); RefreshButtonEnabled = value; }
    }
    public uint GetTickCount()
    {
        Events.Add("tick");
        if (TickFailure is not null) throw TickFailure;
        return 1234;
    }
    public void SetAutoRefreshTick(uint tick) => Events.Add($"set-tick:{tick}");
    public void RefreshRankingEngine()
    {
        Events.Add("engine");
        if (EngineFailure is not null) throw EngineFailure;
    }
    public void RefreshDisplayedRanks()
    {
        Events.Add("display");
        if (DisplayFailure is not null) throw DisplayFailure;
    }
}

sealed class FormHost : IRankingHost
{
    public List<string> Events { get; } = [];
    public bool Busy { get; init; }
    public Exception? TickFailure { get; init; }
    public Exception? EngineFailure { get; init; }
    public Exception? DisplayFailure { get; init; }
    public RankingSettings LoadRankingSettings() => new();
    public void ApplyRankingSettings(RankingSettings settings) { }
    public void SaveRankingSettings(RankingSettings settings) { }
    public bool IsRankingRefreshActive { get { Events.Add("busy"); return Busy; } }
    public uint GetTickCount()
    {
        Events.Add("tick");
        if (TickFailure is not null) throw TickFailure;
        return 1234;
    }
    public void SetAutoRefreshTick(uint tick) => Events.Add($"tick-set:{tick}");
    public void RefreshRankingEngine()
    {
        Events.Add("engine");
        if (EngineFailure is not null) throw EngineFailure;
    }
    public IReadOnlyList<RoleRankData> GetRankList(RankingCategory category)
    {
        Events.Add($"rank:{category}");
        if (DisplayFailure is not null) throw DisplayFailure;
        return Array.Empty<RoleRankData>();
    }
}
