using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

var inactive = new Host { Active = false, TimerInterval = 500, GlobalCheckTime = 700 };
Wave7_074_SaveConfigClick.Handle(inactive);
Sequence(["save", "active", "message:保存成功！"], inactive.Events,
    "inactive socket saves and shows success without timer reads");

var same = new Host { Active = true, TimerInterval = 700, GlobalCheckTime = 700 };
Wave7_074_SaveConfigClick.Handle(same);
Sequence(["save", "active", "check-time:700", "interval:get:700", "message:保存成功！"], same.Events,
    "matching active timer does not toggle or rewrite interval");

var changed = new Host { Active = true, TimerInterval = 250, GlobalCheckTime = 900 };
Wave7_074_SaveConfigClick.Handle(changed);
Sequence(["save", "active", "check-time:900", "interval:get:250", "enabled:set:False",
    "check-time:900", "interval:set:900", "enabled:set:True", "message:保存成功！"], changed.Events,
    "changed active timer follows save, compare, disable, reread, interval, enable, message order");
Check(changed.TimerEnabled, "timer is re-enabled after a successful interval update");
Check(changed.TimerInterval == 900, "new interval is the second CheckTime read");

// CheckTime is signed Integer while Interval is unsigned Cardinal: compare after
// widening, then narrow the separately reread value when writing the property.
var negative = new Host { Active = true, TimerInterval = uint.MaxValue, GlobalCheckTime = -1 };
Wave7_074_SaveConfigClick.Handle(negative);
Check(negative.Events.Count(e => e == "check-time:-1") == 2,
    "negative CheckTime is read for compare and again after timer disable");
Check(negative.TimerInterval == uint.MaxValue, "negative CheckTime narrows to the same Cardinal bit pattern");
Check(negative.Events[^2] == "enabled:set:True" && negative.Events[^1] == "message:保存成功！",
    "negative CheckTime still toggles the timer before the success dialog");

var changing = new Host { Active = true, TimerInterval = 1, GlobalCheckTime = 2, CheckTimeOnDisable = 3 };
Wave7_074_SaveConfigClick.Handle(changing);
Check(changing.TimerInterval == 3, "timer assignment rereads CheckTime after disabling instead of caching comparison value");

var writeFailure = new Host { SaveFailure = new IOException("ini write") };
try
{
    Wave7_074_SaveConfigClick.Handle(writeFailure);
    throw new InvalidOperationException("expected configuration write failure");
}
catch (IOException ex) when (ex.Message == "ini write") { }
Check(writeFailure.Events.SequenceEqual(["save"]), "write failure propagates before socket or message access");

var setterFailure = new Host { Active = true, TimerInterval = 1, GlobalCheckTime = 2, FailEnabledValue = true };
try
{
    Wave7_074_SaveConfigClick.Handle(setterFailure);
    throw new InvalidOperationException("expected timer setter failure");
}
catch (InvalidOperationException ex) when (ex.Message == "timer setter") { }
Sequence(["save", "active", "check-time:2", "interval:get:1", "enabled:set:False"], setterFailure.Events,
    "timer disable failure stops interval update and success dialog");

var intervalFailure = new Host { Active = true, TimerInterval = 1, GlobalCheckTime = 2, FailIntervalSet = true };
try
{
    Wave7_074_SaveConfigClick.Handle(intervalFailure);
    throw new InvalidOperationException("expected interval setter failure");
}
catch (InvalidOperationException ex) when (ex.Message == "interval setter") { }
Sequence(["save", "active", "check-time:2", "interval:get:1", "enabled:set:False",
    "check-time:2", "interval:set:2"], intervalFailure.Events,
    "interval setter failure prevents re-enable and success message");

Console.WriteLine("Wave7_074 save-config handler checks passed.");

sealed class Host : IWave7_074_SaveConfigClickHost
{
    public bool Active { get; set; }
    public int GlobalCheckTime { get; set; }
    public int? CheckTimeOnDisable { get; set; }
    public uint TimerInterval { get; set; }
    public bool TimerEnabled { get; set; } = true;
    public Exception? SaveFailure { get; init; }
    public bool FailEnabledValue { get; init; }
    public bool FailIntervalSet { get; init; }
    public List<string> Events { get; } = [];

    public void SaveConfigurationFile()
    {
        Events.Add("save");
        if (SaveFailure is not null) throw SaveFailure;
    }

    public bool ServerSocketActive
    {
        get { Events.Add("active"); return Active; }
    }

    public int CheckTime
    {
        get
        {
            if (CheckTimeOnDisable.HasValue && !TimerEnabled)
                GlobalCheckTime = CheckTimeOnDisable.Value;
            Events.Add($"check-time:{GlobalCheckTime}");
            return GlobalCheckTime;
        }
    }

    public uint CheckTimerInterval
    {
        get { Events.Add($"interval:get:{TimerInterval}"); return TimerInterval; }
        set
        {
            Events.Add($"interval:set:{value}");
            if (FailIntervalSet) throw new InvalidOperationException("interval setter");
            TimerInterval = value;
        }
    }

    public bool CheckTimerEnabled
    {
        get => TimerEnabled;
        set
        {
            Events.Add($"enabled:set:{value}");
            if (FailEnabledValue && value == false) throw new InvalidOperationException("timer setter");
            TimerEnabled = value;
        }
    }

    public void ShowMessage(string message) => Events.Add($"message:{message}");
}


