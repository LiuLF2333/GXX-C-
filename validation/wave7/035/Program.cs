using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var timer = new TimerProbe();
StartServerMenuPolicy.OnClick(timer);
Check(timer.Events.SequenceEqual([true]), "menu click enables tmrBegin exactly once");

timer.Events.Clear();
timer.Current = true;
StartServerMenuPolicy.OnClick(timer);
Check(timer.Events.SequenceEqual([true]), "same-value enable is still forwarded to VCL setter");

var failure = new InvalidOperationException("timer setter failure");
var failingTimer = new TimerProbe { Failure = failure };
try
{
    StartServerMenuPolicy.OnClick(failingTimer);
    throw new InvalidOperationException("expected setter exception");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { }
Check(failingTimer.Events.SequenceEqual([true]), "setter exception propagates after the one enable call");

bool nullRejected = false;
try { StartServerMenuPolicy.OnClick(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "timer") { nullRejected = true; }
Check(nullRejected, "missing VCL timer binding is explicit");

Console.WriteLine("Wave7 miStartServerClick checks passed.");

static void Check(bool value, string detail)
{
    if (!value) throw new InvalidOperationException(detail);
}

sealed class TimerProbe : IStartServerMenuTimer
{
    public List<bool> Events { get; } = [];
    public bool Current { get; set; }
    public Exception? Failure { get; init; }
    public void SetEnabled(bool enabled)
    {
        Events.Add(enabled);
        if (Failure is not null) throw Failure;
        Current = enabled;
    }
}
