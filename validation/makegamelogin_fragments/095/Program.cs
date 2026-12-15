using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var host = new FakeHost { TimerStartEnabled = true, ResourcesChanged = true };
host.Events.Clear();
TFrmMainTimerStartTimer.Execute(host);
Check(!host.TimerStartEnabled, "timer must be disabled before startup initialization");
Check(!host.ResourcesChanged, "dirty flag clears after initialization completes");
Check(host.Events.SequenceEqual(["timer:false", "initialize", "resources:false"]), "exact side-effect order");
Check(host.InitCount == 1, "one initialization call per timer event");

var failingHost = new FakeHost { TimerStartEnabled = true, ResourcesChanged = true, ThrowFromInit = true };
failingHost.Events.Clear();
try
{
    TFrmMainTimerStartTimer.Execute(failingHost);
    throw new InvalidOperationException("initialization exception should propagate");
}
catch (InvalidOperationException exception) when (exception.Message == "startup initialization failed")
{
    Check(!failingHost.TimerStartEnabled, "timer stays stopped after initialization failure");
    Check(failingHost.ResourcesChanged, "dirty flag is not cleared after initialization failure");
    Check(failingHost.Events.SequenceEqual(["timer:false", "initialize"]), "failure stops before dirty-flag reset");
}

var alreadyStopped = new FakeHost { TimerStartEnabled = false, ResourcesChanged = false };
alreadyStopped.Events.Clear();
TFrmMainTimerStartTimer.Execute(alreadyStopped);
Check(alreadyStopped.InitCount == 1, "the Delphi handler does not guard against a direct repeated invocation");

Console.WriteLine("MakeGameLogin TimerStartTimer checks passed.");

sealed class FakeHost : IMainStartupTimerHost
{
    private bool _timerStartEnabled;
    private bool _resourcesChanged;

    public bool TimerStartEnabled
    {
        get => _timerStartEnabled;
        set { _timerStartEnabled = value; Events.Add($"timer:{value.ToString().ToLowerInvariant()}"); }
    }

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set { _resourcesChanged = value; Events.Add($"resources:{value.ToString().ToLowerInvariant()}"); }
    }

    public List<string> Events { get; } = [];
    public int InitCount { get; private set; }
    public bool ThrowFromInit { get; init; }

    public void InitAfterStart()
    {
        Events.Add("initialize");
        InitCount++;
        if (ThrowFromInit)
            throw new InvalidOperationException("startup initialization failed");
    }
}
