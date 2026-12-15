using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
var events = new List<string>();
var host = new FakeHost(events)
{
    WindowBiMaximize = true,
    ShowHealthNotice = false,
    Show1024 = true,
    ShowOpenDoor = false,
    ShowVersion = true,
    ShowLoadResProgress = true,
    ShowProgressOnRun = false,
    ChangeSrceenBitCount = true,
    MaxClientCount = 9,
    WaitStart = false,
    EnableCtrlZ = true,
    PlayOldVerSound = true,
    UpdateThreadCount = 6,
    UpdateQueueCount = 2,
    ProtectItemLines = ["hp potion", "  spaced  ", ""],
    BossLines = ["Red Dragon"],
    ProtectItemsText = "hp potion\r\n  spaced  \r\n\r\n",
    BossListText = "Red Dragon\r\n"
};
TFrmClientSettingBtnOkClick.Execute(host);

Require(host.GlobalValues.SequenceEqual(new[]
{
    "WindowBiMaximize=True", "ShowHealthNotice=False", "Show1024=True", "ShowOpenDoor=False",
    "ShowVersion=True", "ShowLoadResProgress=True", "ShowProgressOnRun=False",
    "ChangeSrceenBitCount=True", "MaxClientCount=9", "WaitStart=False", "EnableCtrlZ=True",
    "PlayOldVerSound=True", "UpdateThreadCount=6", "UpdateQueueCount=2"
}), "form controls copy to shared globals in source order before INI creation");

Require(host.Events[14] == "ini-create:C:\\tools\\Config.ini", "INI path uses executable directory plus Config.ini");
var setup = host.IniWrites.Where(w => w.Section == "Setup").ToArray();
Require(setup.Select(w => w.Key).SequenceEqual(new[]
{
    "WindowBiMaximize", "ShowHealthNotice", "Show1024", "ShowOpenDoor", "ShowVersion",
    "ShowLoadResProgress", "ShowProgressOnRun", "ChangeSrceenBitCount", "多开数量", "WaitStart",
    "EnableCtrlZ", "PlayOldVerSound", "UpdateThreadCount", "UpdateQueueCount"
}), "Setup INI key sequence and names");
Require(setup.Select(w => w.Kind).SequenceEqual(new[]
{
    "Bool", "Bool", "Bool", "Bool", "Bool", "Bool", "Bool", "Bool", "Integer", "Bool",
    "Bool", "Bool", "Integer", "Integer"
}), "boolean/integer write method sequence");

Require(host.IniWrites.Where(w => w.Section == "GJUseItems").Select(w => $"{w.Key}={w.Value}")
    .SequenceEqual(new[] { "Count=3", "Item0=hp potion", "Item1=  spaced  ", "Item2=" }),
    "protected-item list preserves count, indexing and blank line");
Require(host.IniWrites.Where(w => w.Section == "BossList").Select(w => $"{w.Key}={w.Value}")
    .SequenceEqual(new[] { "Count=1", "Item0=Red Dragon" }), "boss list persists after protect items");

int disposal = host.Events.IndexOf("ini-dispose");
Require(disposal > host.Events.IndexOf("shared-protect-text") && disposal > host.Events.IndexOf("shared-boss-text"),
    "both shared TStringList Text assignments happen before Ini.Free");
Require(host.Events[^1] == "modal-result:1", "mrOk is assigned only after INI disposal");
Require(host.ModalResult == 1, "modal result is Delphi mrOk");

Require(TFrmClientSettingBtnOkClick.GetExecutableDirectory("C:\\x\\MGL.exe") == "C:\\x\\", "Windows executable directory");
Require(TFrmClientSettingBtnOkClick.GetExecutableDirectory("relative/MGL.exe") == "relative/", "slash executable directory");
Require(TFrmClientSettingBtnOkClick.GetExecutableDirectory("MGL.exe") == string.Empty, "executable without path has empty directory");
Require(TFrmClientSettingBtnOkClick.GetExecutableDirectory("D:MGL.exe") == "D:", "drive-only ExtractFilePath behavior");

// A failure while writing the first list still disposes the ini, leaves shared list objects
// untouched, and never reaches mrOk. The scalar globals and prior INI writes remain applied.
events = [];
var writeFailure = new FakeHost(events) { FailOnWrite = "GJUseItems:Item1", ProtectItemLines = ["one", "two"] };
bool threw = false;
try { TFrmClientSettingBtnOkClick.Execute(writeFailure); }
catch (IOException) { threw = true; }
Require(threw, "INI write exception propagates");
Require(events.Contains("ini-dispose"), "INI is disposed in finally after write failure");
Require(!events.Contains("shared-protect-text") && !events.Contains("shared-boss-text"),
    "shared lists are not changed when their persistence loop fails");
Require(!events.Contains("modal-result:1"), "mrOk is not assigned after failure");
Require(writeFailure.GlobalValues.Count == 14, "global values remain copied before INI failure");

// If updating the second shared list throws, the first update has already happened; finally
// still disposes INI and ModalResult remains unset.
events = [];
var listFailure = new FakeHost(events) { ThrowOnBossListSet = true };
threw = false;
try { TFrmClientSettingBtnOkClick.Execute(listFailure); }
catch (InvalidOperationException) { threw = true; }
Require(threw && events.Contains("shared-protect-text") && !events.Contains("shared-boss-text"),
    "shared-list copy order and partial update are preserved");
Require(events.Contains("ini-dispose") && listFailure.ModalResult == 0,
    "INI disposes and modal result remains unchanged after shared-list exception");

Console.WriteLine("MGL fragment 099 validation/order/exception checks passed.");

sealed class FakeHost(List<string> events) : IClientSettingBtnOkHost
{
    public string ExecutableName { get; set; } = "C:\\tools\\MakeGameLogin.exe";
    public bool WindowBiMaximize { get; set; }
    public bool ShowHealthNotice { get; set; }
    public bool Show1024 { get; set; }
    public bool ShowOpenDoor { get; set; }
    public bool ShowVersion { get; set; }
    public bool ShowLoadResProgress { get; set; }
    public bool ShowProgressOnRun { get; set; }
    public bool ChangeSrceenBitCount { get; set; }
    public int MaxClientCount { get; set; } = 9;
    public bool WaitStart { get; set; }
    public bool EnableCtrlZ { get; set; }
    public bool PlayOldVerSound { get; set; }
    public int UpdateThreadCount { get; set; } = 6;
    public int UpdateQueueCount { get; set; } = 1;
    public IReadOnlyList<string> ProtectItemLines { get; set; } = [];
    public IReadOnlyList<string> BossLines { get; set; } = [];
    public string ProtectItemsText { get; set; } = string.Empty;
    public string BossListText { get; set; } = string.Empty;
    public string? FailOnWrite { get; set; }
    public bool ThrowOnBossListSet { get; set; }
    public int ModalResult { get; private set; }
    public List<string> Events => events;
    public List<string> GlobalValues { get; } = [];
    public List<(string Section, string Key, string Value, string Kind)> IniWrites { get; } = [];

    public IClientSettingBtnOkIniFile CreateIniFile(string fileName)
    {
        Events.Add("ini-create:" + fileName);
        return new FakeIni(this);
    }

    public void SetWindowBiMaximize(bool value) => Set(nameof(WindowBiMaximize), value);
    public void SetShowHealthNotice(bool value) => Set(nameof(ShowHealthNotice), value);
    public void SetShow1024(bool value) => Set(nameof(Show1024), value);
    public void SetShowOpenDoor(bool value) => Set(nameof(ShowOpenDoor), value);
    public void SetShowVersion(bool value) => Set(nameof(ShowVersion), value);
    public void SetShowLoadResProgress(bool value) => Set(nameof(ShowLoadResProgress), value);
    public void SetShowProgressOnRun(bool value) => Set(nameof(ShowProgressOnRun), value);
    public void SetChangeSrceenBitCount(bool value) => Set(nameof(ChangeSrceenBitCount), value);
    public void SetMaxClientCount(int value) => Set(nameof(MaxClientCount), value);
    public void SetWaitStart(bool value) => Set(nameof(WaitStart), value);
    public void SetEnableCtrlZ(bool value) => Set(nameof(EnableCtrlZ), value);
    public void SetPlayOldVerSound(bool value) => Set(nameof(PlayOldVerSound), value);
    public void SetUpdateThreadCount(int value) => Set(nameof(UpdateThreadCount), value);
    public void SetUpdateQueueCount(int value) => Set(nameof(UpdateQueueCount), value);
    public void SetGJUseItemsListText(string text) { Events.Add("shared-protect-text"); }
    public void SetBossListText(string text)
    {
        if (ThrowOnBossListSet) throw new InvalidOperationException("boss-list update failed");
        Events.Add("shared-boss-text");
    }
    public void SetModalResult(int value) { ModalResult = value; Events.Add("modal-result:" + value); }

    private void Set(string name, object value)
    {
        string pair = name + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        GlobalValues.Add(pair);
        Events.Add("global:" + pair);
    }

    private sealed class FakeIni(FakeHost host) : IClientSettingBtnOkIniFile
    {
        public void WriteBool(string section, string key, bool value) => Write(section, key, value ? "True" : "False", "Bool");
        public void WriteInteger(string section, string key, int value) => Write(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture), "Integer");
        public void WriteString(string section, string key, string value) => Write(section, key, value, "String");
        public void Dispose() => host.Events.Add("ini-dispose");

        private void Write(string section, string key, string value, string kind)
        {
            host.Events.Add($"ini-write:{section}:{key}");
            if (host.FailOnWrite == section + ":" + key)
                throw new IOException("ini write failed");
            host.IniWrites.Add((section, key, value, kind));
        }
    }
}
