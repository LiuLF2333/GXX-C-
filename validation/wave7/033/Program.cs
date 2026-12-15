using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

var host = new RecordingHost
{
    AppPath = @"C:\\App",
    Disconnect = true,
    AddTemp = true,
    MaxContext = -11,
    LimitTime01 = 12,
    Limit01 = 13,
    LimitTime02 = 14,
    Limit02 = 15,
    CheckClient = true,
    FailModeIndex = 258
};
Wave7_033_SafeFilterOkClick.Execute(host);
Check(host.Settings.F14 == 0, "Disconnect radio wins over AddTemp and Block fallback");
Check(host.Settings.F00 == -11 && host.Settings.F04 == 12 && host.Settings.F08 == 13 &&
      host.Settings.F0C == 14 && host.Settings.F10 == 15, "five integer fields follow control mapping");
Check(host.Settings.F15 == 1 && host.Settings.F16 == 2, "boolean byte and low-byte index projection");
Check(host.IniName == @"C:\\AppUpdateServer.ini", "path is literal g_AppPath concatenation, not Path.Combine");
Sequence(new[]
{
    "read-disconnect", "read-max-context", "read-time01", "read-limit01",
    "read-time02", "read-limit02", "read-check-client", "read-fail-mode", "create-ini",
    "write-int:IPMaxContext:-11", "write-int:IPCountLimitTime01:12", "write-int:IPCountLimit01:13",
    "write-int:IPCountLimitTime02:14", "write-int:IPCountLimit02:15", "write-int:BlockMethod:0",
    "write-bool:IsCheckClient:True", "write-int:CheckClientFailMode:2", "ini-free", "close"
}, host.Events, "source getter, persistence, dispose, and close order");

var tempHost = new RecordingHost { AddTemp = true };
Wave7_033_SafeFilterOkClick.Execute(tempHost);
Check(tempHost.Settings.F14 == 1, "AddTemp radio maps to byte one when Disconnect is false");
var blockHost = new RecordingHost();
Wave7_033_SafeFilterOkClick.Execute(blockHost);
Check(blockHost.Settings.F14 == 2, "remaining radio selection maps to Block byte two");

var writeFailure = new RecordingHost { FailAtWrite = 3, AddTemp = true };
bool writeThrown = false;
try { Wave7_033_SafeFilterOkClick.Execute(writeFailure); }
catch (IOException ex) when (ex.Message == "write failed") { writeThrown = true; }
Check(writeThrown, "write exception propagates unchanged");
Check(writeFailure.Settings.F14 == 1 && writeFailure.Settings.F00 == 101 &&
      writeFailure.Settings.F10 == 105, "all global settings were assigned before INI persistence starts");
Check(writeFailure.Events.Contains("write-int:IPCountLimit01:103") &&
      !writeFailure.Events.Contains("ini-free") && !writeFailure.Events.Contains("close"),
    "write failure skips remaining writes, Free, and Close");

var disposeFailure = new RecordingHost { DisposeFailure = true };
bool disposeThrown = false;
try { Wave7_033_SafeFilterOkClick.Execute(disposeFailure); }
catch (IOException ex) when (ex.Message == "free failed") { disposeThrown = true; }
Check(disposeThrown && disposeFailure.Events.Contains("ini-free") && !disposeFailure.Events.Contains("close"),
    "Free failure propagates and prevents Close");

Console.WriteLine("Wave7_033 SafeFilter btnOKClick checks passed.");

sealed class RecordingHost : ISafeFilterSettingsHost
{
    private readonly SafeFilterSettings _settings = new();
    public SafeFilterSettings Settings => _settings;
    public string AppPath { get; set; } = "C:\\App\\";
    public bool Disconnect { get; set; }
    public bool AddTemp { get; set; }
    public int MaxContext { get; set; } = 101;
    public int LimitTime01 { get; set; } = 102;
    public int Limit01 { get; set; } = 103;
    public int LimitTime02 { get; set; } = 104;
    public int Limit02 { get; set; } = 105;
    public bool CheckClient { get; set; }
    public int FailModeIndex { get; set; }
    public int? FailAtWrite { get; set; }
    public bool DisposeFailure { get; set; }
    public string? IniName { get; private set; }
    public List<string> Events { get; } = [];
    public bool DisconnectChecked { get { Events.Add("read-disconnect"); return Disconnect; } }
    public bool AddTempListChecked { get { Events.Add("read-add-temp"); return AddTemp; } }
    public int IpMaxContext { get { Events.Add("read-max-context"); return MaxContext; } }
    public int IpCountLimitTime01 { get { Events.Add("read-time01"); return LimitTime01; } }
    public int IpCountLimit01 { get { Events.Add("read-limit01"); return Limit01; } }
    public int IpCountLimitTime02 { get { Events.Add("read-time02"); return LimitTime02; } }
    public int IpCountLimit02 { get { Events.Add("read-limit02"); return Limit02; } }
    public bool CheckClientChecked { get { Events.Add("read-check-client"); return CheckClient; } }
    public int CheckClientFailModeIndex { get { Events.Add("read-fail-mode"); return FailModeIndex; } }

    public ISafeFilterIni CreateIni(string fileName)
    {
        Events.Add("create-ini");
        IniName = fileName;
        return new RecordingIni(this);
    }

    public void Close() => Events.Add("close");

    private sealed class RecordingIni(RecordingHost owner) : ISafeFilterIni
    {
        private int _writes;
        public void WriteInteger(string section, string key, int value)
        {
            _writes++;
            owner.Events.Add($"write-int:{key}:{value}");
            if (owner.FailAtWrite == _writes) throw new IOException("write failed");
        }
        public void WriteBool(string section, string key, bool value)
        {
            _writes++;
            owner.Events.Add($"write-bool:{key}:{value}");
            if (owner.FailAtWrite == _writes) throw new IOException("write failed");
        }
        public void Dispose()
        {
            owner.Events.Add("ini-free");
            if (owner.DisposeFailure) throw new IOException("free failed");
        }
    }
}


