using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost
{
    Disconnect = false,
    AddTemporary = true,
    MaxContext = 20,
    Time01 = 21,
    Count01 = 22,
    Time02 = 23,
    Count02 = 24,
    CheckClient = true,
    FailureMode = 258
};
Wave7_033_SafeFilterOkClick.Execute(host);
Check(host.Settings.F14 == 1, "temporary-list radio is chosen after disconnect is false");
Check(host.Events.IndexOf("radio-disconnect") < host.Events.IndexOf("radio-temporary"),
    "radio getters follow Delphi short-circuit order");
Check(host.Settings.F00 == 20 && host.Settings.F04 == 21 && host.Settings.F08 == 22 &&
      host.Settings.F0C == 23 && host.Settings.F10 == 24 && host.Settings.F15 == 1 && host.Settings.F16 == 2,
    "control values project to the exact Safe record fields");
Check(host.Events.IndexOf("read-time01") < host.Events.IndexOf("read-count01") &&
      host.Events.IndexOf("read-time02") < host.Events.IndexOf("read-count02"),
    "spin getters preserve source order, which differs from record field naming order");
Check(host.Events[^2] == "ini-free" && host.Events[^1] == "close",
    "normal path frees the INI then closes the form");

var createFailure = new RecordingHost { IniCreateFailure = true };
Expect("ini create", () => Wave7_033_SafeFilterOkClick.Execute(createFailure));
Check(createFailure.Settings.F14 == 2 && createFailure.Settings.F00 == 20 &&
      createFailure.Settings.F16 == 0, "global values mutate before INI construction");
Check(!createFailure.Events.Contains("ini-free") && !createFailure.Events.Contains("close"),
    "INI construction failure skips Free and Close");

var getterFailure = new RecordingHost { ThrowAtGetter = "time01" };
Expect("getter time01", () => Wave7_033_SafeFilterOkClick.Execute(getterFailure));
Check(getterFailure.Settings.F14 == 2 && getterFailure.Settings.F00 == 20 &&
      getterFailure.Settings.F04 == -2 && !getterFailure.Events.Contains("create-ini"),
    "getter failure leaves only earlier sequential assignments and never constructs INI");

var closeFailure = new RecordingHost { CloseFailure = true };
Expect("close", () => Wave7_033_SafeFilterOkClick.Execute(closeFailure));
Check(closeFailure.Events[^2] == "ini-free" && closeFailure.Events[^1] == "close",
    "Close occurs after disposal and its exception is propagated");

Console.WriteLine("SafeFilter btnOKClick differential checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Expect(string message, Action action)
{
    try { action(); }
    catch (InvalidOperationException ex) when (ex.Message == message) { return; }
    throw new InvalidOperationException($"Expected {message} exception.");
}

sealed class RecordingHost : ISafeFilterSettingsHost
{
    public SafeFilterSettings Settings { get; } = new() { F00 = -1, F04 = -2 };
    public string AppPath { get; set; } = "C:\\App";
    public bool Disconnect { get; set; }
    public bool AddTemporary { get; set; }
    public int MaxContext { get; set; } = 20;
    public int Time01 { get; set; } = 21;
    public int Count01 { get; set; } = 22;
    public int Time02 { get; set; } = 23;
    public int Count02 { get; set; } = 24;
    public bool CheckClient { get; set; }
    public int FailureMode { get; set; }
    public bool IniCreateFailure { get; set; }
    public bool CloseFailure { get; set; }
    public string? ThrowAtGetter { get; set; }
    public List<string> Events { get; } = [];
    public bool DisconnectChecked { get { Events.Add("radio-disconnect"); return Disconnect; } }
    public bool AddTempListChecked { get { Events.Add("radio-temporary"); return AddTemporary; } }
    public int IpMaxContext => Read("max", MaxContext);
    public int IpCountLimitTime01 => Read("time01", Time01);
    public int IpCountLimit01 => Read("count01", Count01);
    public int IpCountLimitTime02 => Read("time02", Time02);
    public int IpCountLimit02 => Read("count02", Count02);
    public bool CheckClientChecked => Read("check-client", CheckClient);
    public int CheckClientFailModeIndex => Read("failure-mode", FailureMode);

    private T Read<T>(string name, T value)
    {
        Events.Add("read-" + name);
        if (ThrowAtGetter == name) throw new InvalidOperationException("getter " + name);
        return value;
    }

    public ISafeFilterIni CreateIni(string fileName)
    {
        Events.Add("create-ini");
        if (fileName != "C:\\AppUpdateServer.ini")
            throw new InvalidOperationException("wrong ini path");
        if (IniCreateFailure) throw new InvalidOperationException("ini create");
        return new RecordingIni(Events);
    }
    public void Close()
    {
        Events.Add("close");
        if (CloseFailure) throw new InvalidOperationException("close");
    }

    private sealed class RecordingIni(List<string> events) : ISafeFilterIni
    {
        public void WriteInteger(string section, string key, int value) => events.Add("integer:" + key);
        public void WriteBool(string section, string key, bool value) => events.Add("bool:" + key);
        public void Dispose() => events.Add("ini-free");
    }
}
