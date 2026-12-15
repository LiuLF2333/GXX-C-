using GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var events = new List<string>();
byte flag = 7;
uint interval = 0;
bool enabled = true;
AutoReadTimerPolicy.Apply(ref flag,
    () => { events.Add("checked"); return true; },
    () => { events.Add("seconds"); return 15; },
    value => { events.Add("interval:" + value); interval = value; },
    value => { events.Add("enabled:" + value); enabled = value; });
Check(flag == 1 && interval == 15_000 && enabled, "normal source projection");
Check(events.SequenceEqual(["checked", "seconds", "interval:15000", "enabled:True"]), "source callback order");

foreach (int seconds in new[] { 0, -1, int.MaxValue, int.MinValue })
{
    byte localFlag = 0;
    uint actual = 0;
    AutoReadTimerPolicy.Apply(ref localFlag, () => false, () => seconds, value => actual = value, _ => { });
    uint expected = unchecked((uint)unchecked(seconds * 1000));
    Check(actual == expected, $"raw 32-bit seconds multiplication and Cardinal projection for {seconds}");
    Check(localFlag == 0, "false checkbox stores byte zero");
}

// Delphi rereads F044C after the Interval setter. A callback mutating the field
// models another synchronous setter callback touching the form state.
byte changedDuringSet = 0;
bool finalEnabled = true;
AutoReadTimerPolicy.Apply(ref changedDuringSet, () => true, () => 15,
    _ => changedDuringSet = 0,
    value => finalEnabled = value);
Check(!finalEnabled, "enabled uses the stored flag after interval setter returns");

var trace = new List<string>();
byte exceptionFlag = 0;
var sentinel = new IOException("interval setter");
Exception? observed = null;
try
{
    AutoReadTimerPolicy.Apply(ref exceptionFlag,
        () => { trace.Add("checked"); return true; },
        () => { trace.Add("seconds"); return 12; },
        _ => { trace.Add("interval"); throw sentinel; },
        _ => trace.Add("enabled"));
}
catch (Exception ex) { observed = ex; }
Check(ReferenceEquals(observed, sentinel), "interval setter exception propagates unchanged");
Check(exceptionFlag == 1, "flag is written before interval setter failure");
Check(trace.SequenceEqual(["checked", "seconds", "interval"]), "later enabled setter skipped on failure");

Console.WriteLine("AutoReadTimerPolicy checks passed.");
