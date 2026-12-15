using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var timer = new RecordingTimer { Enabled = false };
timer.Events.Clear();
StopServerMenuPolicy.Click(timer);
Check(timer.Enabled, "menu click enables the stop timer");
Check(timer.Events.SequenceEqual(["set:True"]), "the handler performs exactly one timer property write");

var alreadyEnabled = new RecordingTimer { Enabled = true };
alreadyEnabled.Events.Clear();
StopServerMenuPolicy.Click(alreadyEnabled);
Check(alreadyEnabled.Events.SequenceEqual(["set:True"]), "already-enabled timer is still assigned True");

var failing = new RecordingTimer { ThrowOnSet = true };
bool propagated = false;
try { StopServerMenuPolicy.Click(failing); }
catch (InvalidOperationException ex) when (ex.Message == "timer setter") { propagated = true; }
Check(propagated, "timer setter exception propagates unchanged");
Check(failing.Events.SequenceEqual(["set:True"]), "exception occurs at the sole setter with no follow-up work");

Console.WriteLine("StopServerMenuPolicy checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class RecordingTimer : IStopServerMenuTimer
{
    private bool _enabled;
    public bool ThrowOnSet { get; init; }
    public List<string> Events { get; } = [];
    public bool Enabled
    {
        get => _enabled;
        set
        {
            Events.Add($"set:{value}");
            if (ThrowOnSet) throw new InvalidOperationException("timer setter");
            _enabled = value;
        }
    }
}
