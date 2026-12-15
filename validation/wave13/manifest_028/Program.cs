using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.GameCenter;
using static GameOfGeeM2.CSharp.GameCenter.ParadoxConv;

ApplicationConfiguration.Initialize();
CheckRouteSet();
CheckMainCloseBehavior();
CheckMainServiceSelectionBinding();
CheckSharedConfigAndProcessAdapters();
CheckGameCenterProtocolLayouts();
CheckParadoxConversions();
Console.WriteLine("Wave13 manifest 028: five candidates compiled; behavior checks passed.");

static void CheckRouteSet()
{
    var host = new RouteHost();
    using var form = new LoginServerRouteSetForm(host);
    Check(form.ClientSize == new System.Drawing.Size(482, 357) && form.Text == "路由设置", "route dialog DFM geometry and caption");
    Check(form.Controls.OfType<GroupBox>().Single().Controls.Count == 0, "route dialog source has an empty group box");
    form.Open(true);
    Check(form.NewRouteMode && host.Mode && ReferenceEquals(host.Form, form), "route mode is stored before modal display");
    form.Open(false);
    Check(!form.NewRouteMode && !host.Mode && host.Calls == 2, "each Open invokes one modal call with current mode");
}

static void CheckMainCloseBehavior()
{
    var host = new MainHost { Config = new GameCenterConfig { HeroDatabaseOk = false } };
    host.BackupTasks.Add(new GameCenterBackupTask { SourceDirectory = "source", DestDirectory = "backup" });
    using var form = new GameCenterMainForm(host);
    Check(!form.CanClose() && form.CloseTimerEnabled && !form.PagesEnabled,
        "existing backup tasks enter cleanup timer even before database validation succeeds");
    form.OnCloseTimer();
    Check(host.BackupTasks.Count == 0 && host.CloseCalls == 0, "first close timer tick clears backup tasks");
    form.OnCloseTimer();
    Check(host.CloseCalls == 1, "later close timer tick closes after tasks are empty");

    host = new MainHost { Config = new GameCenterConfig { HeroDatabaseOk = true }, ConfirmResult = false };
    host.BackupTasks.Add(new GameCenterBackupTask());
    using var confirmedForm = new GameCenterMainForm(host);
    Check(!confirmedForm.CanClose() && !confirmedForm.CloseTimerEnabled, "declining close confirmation does not start cleanup");
    host.ConfirmResult = true;
    Check(!confirmedForm.CanClose() && confirmedForm.CloseTimerEnabled, "confirmed close with tasks starts cleanup timer");
}

static void CheckMainServiceSelectionBinding()
{
    var config = new GameCenterConfig
    {
        M2ServerGetStart = true,
        DbServerGetStart = false,
        LoginServerGetStart = true,
        LogServerGetStart = false,
        LoginGateGetStart = true,
        SelGateGetStart = false,
        SelGateGetStart1 = true
    };
    using var form = new GameCenterMainForm(new MainHost { Config = config });
    Check(FindCheckBox(form, "CheckBoxM2Server").Checked && !FindCheckBox(form, "CheckBoxDBServer").Checked &&
          FindCheckBox(form, "CheckBoxLoginServer").Checked && !FindCheckBox(form, "CheckBoxLogServer").Checked &&
          FindCheckBox(form, "CheckBoxLoginGate").Checked && !FindCheckBox(form, "CheckBoxSelGate").Checked &&
          FindCheckBox(form, "CheckBoxSelGate1").Checked,
        "main-page service selections reflect the loaded GameCenter config");
    FindCheckBox(form, "CheckBoxDBServer").Checked = true;
    FindCheckBox(form, "CheckBoxSelGate1").Checked = false;
    Check(config.DbServerGetStart && !config.SelGateGetStart1,
        "main-page service selection changes update the startup plan config");

    static CheckBox FindCheckBox(Form root, string name) =>
        root.Controls.Find(name, searchAllChildren: true).OfType<CheckBox>().Single();
}

static void CheckSharedConfigAndProcessAdapters()
{
    var config = new GameCenterConfig();
    config.LoadConfig(new Ini(new Dictionary<(string, string), string>
    {
        [("GameConf", "GameName")] = "TestRealm",
        [("DataSaveDB", "DataSaveDBPort")] = "65537",
        [("RunGate", "Count")] = "5",
        [("RunGate", "GatePort8")] = "9876",
        [("RunGate", "DBPort_MulThread")] = "27888",
        [("DBServer", "GatePort")] = "5510"
    }));
    Check(config.GameName == "TestRealm" && config.DataSaveDbPort == 1, "GameName and Delphi Word port conversion");
    Check(config.RunGates.Length == 8 && config.RunGates[0].GateAddress == "0.0.0.0" &&
          config.RunGates[4].GetStart && !config.RunGates[5].GetStart && config.RunGates[7].GatePort == 9876 &&
          config.RunGateDbPortMultiThread == 27888 && config.DbServerGateAddress == "0.0.0.0",
        "RunGate config defaults, Count activation, and port mapping");

    var process = new ProcessHost();
    var program = new GameProgram { ProgramFile = "server.exe", Directory = @"C:\Game\", MainFormX = 12, MainFormY = 34 };
    Check(GameCenterConfig.RunProgram(program, "123", 7, 1, process) == 0 &&
          process.Command == @"C:\Game\server.exe 123 12 34 1" && process.Directory == @"C:\Game\" &&
          process.Slept.SequenceEqual([7u]) && program.ProcessId == 4,
        "RunProgram command, process handles, return value, and delay");
    process.TerminateResult = true;
    process.LastError = 6;
    Check(GameCenterConfig.StopProgram(program, 9, process) == 6 && process.Slept[^1] == 9,
        "StopProgram returns last error only on successful termination");
    process.TerminateResult = false;
    Check(GameCenterConfig.StopProgram(program, 2, process) == 0 && process.Slept[^1] == 2,
        "failed termination returns zero and still waits");

    var window = new WindowHost();
    GameCenterConfig.SendProgramMsg(42, 0x1234, "Hi", System.Text.Encoding.ASCII, window);
    Check(window.Handle == 42 && window.Parameter == 0x12340000 && window.Payload.SequenceEqual(new byte[] { 72, 105, 0 }),
        "WM_COPYDATA payload is encoded as ANSI with trailing NUL and MakeLong parameter");
}

static void CheckGameCenterProtocolLayouts()
{
    Check(Grobal2.DEFBLOCKSIZE == 16 && Grobal2.BUFFERSIZE == 10000 && Grobal2.SM_CERTIFICATION_SUCCESS == 502 &&
          Grobal2.GS_CHANGEACCOUNTINFO == 2002 && Grobal2.CM_GETGAMELIST == 2000 && Grobal2.SM_SENDGAMELIST == 5000,
        "GameCenter protocol constants match the source unit");
    Check(Marshal.SizeOf<TDBHeader>() == 124 && Marshal.OffsetOf<TDBHeader>(nameof(TDBHeader.dLastDate)).ToInt32() == 96 &&
          Marshal.SizeOf<TIdxHeader>() == 120 && Marshal.SizeOf<TAccountDBRecord>() == 328,
        "packed account database records retain Delphi offsets and sizes");
    Check(Grobal2Features.APPRfeature(unchecked((int)0x12345678)) == 0x1234 &&
          Grobal2Features.RACEfeature(unchecked((int)0x12345678)) == 0x78 &&
          Grobal2Features.HAIRfeature(unchecked((int)0x12345678)) == 0x34 &&
          Grobal2Features.DRESSfeature(unchecked((int)0x12345678)) == 0x12 &&
          Grobal2Features.WEAPONfeature(unchecked((int)0x12345678)) == 0x56,
        "feature byte and word extraction matches Delphi HiByte/HiWord");
}

static void CheckParadoxConversions()
{
    CheckBytes([0x41, 0xC2, 0x80, 0xE0, 0xA0, 0x80, 0xF0, 0x90, 0x80, 0x80],
        "00000041 00000080 00000800 00010000", TEncoding.UTF8, TEncoding.UCS4);
    CheckBytes([0x80, 0xBF], "00000000 0000007E", TEncoding.UTF8, TEncoding.UCS4);
    CheckBytes([0xF0, 0xE0], "00000440 00000430", TEncoding.CP1251, TEncoding.UCS4);
    CheckBytes(Hex("00000430 00000431"), "A0A1", TEncoding.UCS4, TEncoding.CP866);
    CheckBytes([0x41], "", TEncoding.UTF8, TEncoding.UTF8);
    CheckBytes([0xFF], "", TEncoding.CP866, TEncoding.UCS4);
    CheckBytes([], "", TEncoding.UCS4, TEncoding.UTF8);

    try
    {
        ParadoxConv.Encoding(TEncoding.UTF8, TEncoding.UCS4, [0xC2, 0x41]);
        throw new InvalidOperationException("malformed UTF8 must raise the source conversion exception");
    }
    catch (EConvException ex)
    {
        Check(ex.SrcEncoding == "Utf8" && ex.DstEncoding == "UCS4" && ex.Symbol == string.Empty,
            "malformed UTF8 exception fields match source");
    }
}

static void CheckBytes(byte[] input, string expectedHex, TEncoding source, TEncoding destination) =>
    Check(ParadoxConv.Encoding(source, destination, input).SequenceEqual(Hex(expectedHex)),
        $"ParadoxConv {source} to {destination} byte mapping");

static byte[] Hex(string value) => Convert.FromHexString(string.Concat(value.Where(c => !char.IsWhiteSpace(c))));

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class RouteHost : ILoginServerRouteSetHost
{
    public Form? Form { get; private set; }
    public bool Mode { get; private set; }
    public int Calls { get; private set; }
    public DialogResult ShowModal(Form form, bool isNewRouteMode)
    { Form = form; Mode = isNewRouteMode; Calls++; return DialogResult.OK; }
}

sealed class MainHost : IGameCenterMainHost
{
    public GameCenterConfig Config { get; init; } = new();
    public IGShareIniReader MainConfigReader { get; } = new Ini([]);
    public IList<GameCenterBackupTask> BackupTasks { get; } = new List<GameCenterBackupTask>();
    public bool ConfirmResult { get; set; } = true;
    public int CloseCalls { get; private set; }
    public string ExecutableDirectory => @"C:\GameCenter";
    public string VersionText => "test";
    public string DatabaseBackupDirectory => @"C:\Backup";
    public string DatabaseSourceDirectory => @"C:\DB";
    public string LoginIdSourceDirectory => @"C:\IDs";
    public uint GetTickCount() => 7;
    public IGameCenterMainIni OpenIni(string path) => new Ini([]);
    public void DeleteFile(string path) { }
    public void AddLog(string message) { }
    public void RefreshConsole() { }
    public void LoadClearConfiguration() { }
    public void ToggleGameServer() { }
    public bool Confirm(string message, string caption) => ConfirmResult;
    public void ClearBackupTasks() => BackupTasks.Clear();
    public void CloseForm() => CloseCalls++;
    public void DisposeBackupManager() { }
    public DatabasePreparationResult PrepareDatabase() => DatabasePreparationResult.Ready;
    public void ShowError(string message, string caption) { }
    public void StartBackupTasks() { }
}

sealed class Ini(Dictionary<(string Section, string Key), string> values) : IGShareIniReader, IGameCenterMainIni
{
    public string ReadString(string section, string key, string defaultValue) => values.GetValueOrDefault((section, key), defaultValue);
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString()), out int result) ? result : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) =>
        bool.TryParse(ReadString(section, key, defaultValue.ToString()), out bool result) ? result : defaultValue;
    public IReadOnlyList<string> ReadSections() => [];
    public void WriteInteger(string section, string key, int value) { }
    public void WriteBool(string section, string key, bool value) { }
    public void WriteString(string section, string key, string value) { }
}

sealed class ProcessHost : IGameCenterProcessHost
{
    public string? Command { get; private set; }
    public string? Directory { get; private set; }
    public List<uint> Slept { get; } = [];
    public bool TerminateResult { get; set; }
    public int LastError { get; set; }
    public uint Start(string commandLine, string currentDirectory, out GameProcessInformation processInformation)
    {
        Command = commandLine; Directory = currentDirectory;
        processInformation = new GameProcessInformation((nint)1, (nint)2, 4, 5);
        return 0;
    }
    public bool Terminate(nint processHandle, out int lastError) { lastError = LastError; return TerminateResult; }
    public void Sleep(uint milliseconds) => Slept.Add(milliseconds);
}

sealed class WindowHost : IGameCenterWindowMessageHost
{
    public ulong Handle { get; private set; }
    public uint Parameter { get; private set; }
    public byte[] Payload { get; private set; } = [];
    public void SendCopyData(ulong windowHandle, uint windowParameter, ReadOnlyMemory<byte> ansiPayload)
    { Handle = windowHandle; Parameter = windowParameter; Payload = ansiPayload.ToArray(); }
}
