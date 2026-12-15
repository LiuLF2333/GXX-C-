using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ApplicationConfiguration.Initialize();
string gameRoot = FindGameRoot();
CheckManifest(gameRoot);
CheckRunGateRegistration(gameRoot);
CheckAddProcessBlacklist(gameRoot);
CheckAntiPlugUpdateSettings(gameRoot);
CheckGameSpeed(gameRoot);
CheckHitIntervals(gameRoot);
Console.WriteLine("Wave13 manifest task 080 checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "RunGate-NewIOCP2", "RunGateUtils.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void CheckManifest(string root)
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "080");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2\\RunGateUtils.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\RunGateUtils.cs"],
        ["RunGate-NewIOCP2\\uFrmAddProcessBlack.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmAddProcessBlack.cs"],
        ["RunGate-NewIOCP2\\uFrmAntiPlugUpdateSetting.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmAntiPlugUpdateSetting.cs"],
        ["RunGate-NewIOCP2\\uFrmGameSpeed.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmGameSpeed.cs"],
        ["RunGate-NewIOCP2\\uFrmHitInterval.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmHitInterval.cs"]
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 080 assigns exactly five Delphi units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? exact) && candidates.SequenceEqual(exact),
            $"task 080 source-to-candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar))),
            $"assigned Delphi source exists: {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"assigned candidate exists: {candidate}");
    }
}

static string ReadSource(string fileName) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));
static string ReadCandidate(string root, string fileName) => File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "RunGate-NewIOCP2", fileName));
static void CheckRunGateRegistration(string root)
{
    string source = ReadSource("RunGateUtils.pas");
    string candidate = ReadCandidate(root, "RunGateUtils.cs");
    Check(source.Contains("a := $68F4CE4E", StringComparison.Ordinal) &&
          source.Contains("b := $31A0C38B", StringComparison.Ordinal) &&
          source.Contains("c := $071C5DEF", StringComparison.Ordinal) &&
          source.Contains("SendServerMsg(GM_DATA_CACHE, SM_CHECK_RUNGATE2, c, -1, nil, 0)", StringComparison.Ordinal),
        "Delphi registration response uses the assigned seeds and sends the final c word");
    Check(candidate.Contains("WriteUInt32LittleEndian(input, data1 ^ data2)", StringComparison.Ordinal) &&
          candidate.Contains("WriteUInt32LittleEndian(input[4..], data1)", StringComparison.Ordinal) &&
          candidate.Contains("WriteUInt32LittleEndian(input[8..], data1 | data2)", StringComparison.Ordinal) &&
          candidate.Contains("WriteUInt32LittleEndian(input[12..], data2)", StringComparison.Ordinal),
        "candidate assembles Delphi challenge words in little-endian order");
    Check(RunGateRegistrationCheck.ComputeResponse(0, 0) == 0x724DCB78 &&
          RunGateRegistrationCheck.ComputeResponse(1, 2) == 0x72BCB9B7 &&
          RunGateRegistrationCheck.ComputeResponse(0x12345678, 0x9ABCDEF0) == 0x74B38D26,
        "registration response matches the Delphi arithmetic reference vectors");
}

static void CheckAddProcessBlacklist(string root)
{
    string source = ReadSource("uFrmAddProcessBlack.pas");
    string candidate = ReadCandidate(root, "uFrmAddProcessBlack.cs");
    Check(source.Contains("g_ProcessBlackList.Count >= 80", StringComparison.Ordinal) &&
          source.Contains("MD5 := Trim(edtProcessMD5.Text)", StringComparison.Ordinal) &&
          source.Contains("IsHexString(MD5)", StringComparison.Ordinal) &&
          source.Contains("g_ProcessBlackList.Lock", StringComparison.Ordinal),
        "Delphi dialog enforces capacity, trimmed hexadecimal MD5, and a locked insert");
    Check(candidate.Contains("public const int MaximumCount = 80", StringComparison.Ordinal) &&
          candidate.Contains("while (start < end && value[start] <= '\\u0020')", StringComparison.Ordinal) &&
          candidate.Contains("host.LockBlacklist()", StringComparison.Ordinal),
        "candidate mirrors the source capacity, Trim, and lock boundaries");

    var host = new ProcessBlacklistHost();
    Check(AddProcessBlacklistRules.Validate("", "", 0) == "进程名不能为空", "empty process name gets the Delphi message");
    Check(AddProcessBlacklistRules.Validate("x", "", 0) == "进程MD5不能为空", "empty MD5 gets the Delphi message");
    Check(AddProcessBlacklistRules.Validate("x", new string('a', 31), 0) == "进程MD5长度不对", "MD5 must contain 32 characters");
    Check(AddProcessBlacklistRules.Validate("x", new string('g', 32), 0) == "进程MD5包含非法的字符串", "MD5 accepts only ASCII hexadecimal digits");
    Check(AddProcessBlacklistRules.Validate("x", new string('a', 32), 80) == "已经达到最多数量，无法添加", "blacklist maximum is 80");
    Check(AddProcessBlacklistRules.Validate("x", "\u00A0" + new string('a', 31), 0) == "进程MD5包含非法的字符串",
        "Delphi Trim leaves non-ASCII whitespace for hexadecimal validation");
    string md5 = "abcdef0123456789abcdef0123456789";
    Check(AddProcessBlacklistRules.TryAdd(host, "client.exe", " \r\n" + md5 + "\t ", out var added) is null &&
          added is { ProcessName: "client.exe", ProcessMD5: "ABCDEF0123456789ABCDEF0123456789" } &&
          host.LockCount == 1 && host.UnlockCount == 1,
        "valid insert trims and uppercases MD5 while bracketing Add with lock calls");
    Check(AddProcessBlacklistRules.TryAdd(host, "other.exe", md5, out _) == "进程MD5已经存在于黑名单中" &&
          host.LockCount == 2 && host.UnlockCount == 2,
        "duplicate insertion returns the Delphi message and always releases the lock");
}

static void CheckAntiPlugUpdateSettings(string root)
{
    string source = ReadSource("uFrmAntiPlugUpdateSetting.pas");
    string candidate = ReadCandidate(root, "uFrmAntiPlugUpdateSetting.cs");
    Check(source.Contains("g_wAntiPlugUpdateCheckInterval := seAntiPlugUpdateCheckInterval.Value", StringComparison.Ordinal) &&
          source.Contains("'AntiPlugUpdateCheckInterval'", StringComparison.Ordinal) &&
          source.Contains("'AntiPlugUpdateConfigUrl5'", StringComparison.Ordinal),
        "Delphi settings apply the interval and persist its legacy INI keys");
    Check(candidate.Contains("ApplyRuntimeSettings(settings)", StringComparison.Ordinal) &&
          candidate.Contains("WriteIniBoolean(IniSection, \"AntiPlugAutoUpdateCheck\"", StringComparison.Ordinal) &&
          candidate.Contains("WriteIniInteger(IniSection, \"AntiPlugUpdateCheckInterval\"", StringComparison.Ordinal) &&
          candidate.Contains("WriteIniString(IniSection, \"AntiPlugUpdateConfigUrl5\"", StringComparison.Ordinal),
        "candidate applies runtime values before writing the three source INI entries");

    var host = new AntiPlugHost(new AntiPlugUpdateSettings(true, 500, "old"));
    using var form = new AntiPlugUpdateSettingForm(host);
    Check(form.AutoUpdateCheckBox.Checked && form.CheckIntervalControl.Value == 120 && form.ConfigUrlTextBox.Text == "old",
        "settings form restores runtime state while honoring Delphi spin limits");
    form.AutoUpdateCheckBox.Checked = false;
    form.CheckIntervalControl.Value = 17;
    form.ConfigUrlTextBox.Text = "https://gate/config";
    form.SaveSettings();
    Check(host.Events.SequenceEqual(["apply", "bool:GameGate:AntiPlugAutoUpdateCheck:False",
              "int:GameGate:AntiPlugUpdateCheckInterval:17", "string:GameGate:AntiPlugUpdateConfigUrl5:https://gate/config"]) &&
          host.Applied == new AntiPlugUpdateSettings(false, 17, "https://gate/config"),
        "save applies runtime settings first and writes values in Delphi order");
}

static void CheckGameSpeed(string root)
{
    string source = ReadSource("uFrmGameSpeed.pas");
    string candidate = ReadCandidate(root, "uFrmGameSpeed.cs");
    Check(source.Contains("amCutMeatToMove do", StringComparison.Ordinal) &&
          source.Contains("dwSpeedValue >= dwCollectCount", StringComparison.Ordinal) &&
          source.Contains("'ZeroCompensationValueClearPool'", StringComparison.Ordinal) &&
          source.Contains("'ClientUploadPickItemsTime'", StringComparison.Ordinal),
        "Delphi speed editor exposes 24 non-concurrent rows, validates speed counts, and saves tail settings");
    Check(candidate.Contains("VisibleActionCount = (int)GameSpeedActionMode.HitConcurrent", StringComparison.Ordinal) &&
          candidate.Contains("if (speedValue >= collectCount)", StringComparison.Ordinal) &&
          candidate.Contains("WriteIni(\"Setup\", \"ZeroCompensationValueClearPool\"", StringComparison.Ordinal) &&
          candidate.Contains("WriteIni(\"Setup\", \"ClientUploadPickItemsTime\"", StringComparison.Ordinal),
        "candidate keeps the source row count, save guard, and final setup keys");

    var config = new GameSpeedConfig();
    Check(config.ActionList.Length == Enum.GetValues<GameSpeedActionMode>().Length &&
          config.ActionList.Length == 27 && config.ActionList[1].Interval == 1200 &&
          config.ActionList[24].Interval == 1 && config.MessageForeColor == 255 &&
          config.MessageBackColor == 56 && config.CollectCount == 15 && config.SpeedValue == 9,
        "speed config defaults match Delphi's 27 action records and core setup values");
    using var form = new GameSpeedForm(config, Path.Combine(Path.GetTempPath(), "manifest080.ini"));
    var rows = (DataGridView)typeof(GameSpeedForm).GetField("_actions", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
    Check(rows.Rows.Count == 24, "speed form displays the 24 Delphi rows before concurrent action modes");
    var intervalRule = typeof(GameSpeedForm).GetMethod("UsesIntervalDialog", BindingFlags.Static | BindingFlags.NonPublic)!;
    bool[] expectedIntervalDialogRows = [true, true, true, true, false, false, true, true, true, true, true, true,
        true, true, true, false, true, false, true, true, false, true, false, true];
    for (int i = 0; i < expectedIntervalDialogRows.Length; i++)
        Check((bool)intervalRule.Invoke(null, [i])! == expectedIntervalDialogRows[i],
            $"speed mode {i} uses the Delphi interval dialog set");
}

static void CheckHitIntervals(string root)
{
    string source = ReadSource("uFrmHitInterval.pas");
    string candidate = ReadCandidate(root, "uFrmHitInterval.cs");
    Check(source.Contains("StrToIntDef(grdHitInterval.Cells[1, I + 1], 0)", StringComparison.Ordinal) &&
          source.Contains("g_dwHitIntervals[I] := Value", StringComparison.Ordinal) &&
          source.Contains("WriteInteger('Intervals', 'Speed' + IntToStr(I)", StringComparison.Ordinal),
        "Delphi interval editor parses with StrToIntDef, applies rows in order, and writes Speed keys");
    Check(candidate.Contains("ParseDelphiInteger", StringComparison.Ordinal) &&
          candidate.Contains("NumberStyles.AllowHexSpecifier", StringComparison.Ordinal) &&
          candidate.Contains("host.SetInterval(i, unchecked((uint)value))", StringComparison.Ordinal),
        "candidate adds Delphi dollar-hex parsing while retaining signed-to-DWORD assignment");

    Check(HitIntervalRules.ParseDelphiInteger("$10") == 16 &&
          HitIntervalRules.ParseDelphiInteger("-$10") == -16 &&
          HitIntervalRules.ParseDelphiInteger("bad", 7) == 7 &&
          HitIntervalRules.ParseDelphiInteger(" 42 ") == 42 &&
          HitIntervalRules.ParseDelphiInteger("\u001F$10\t") == 16 &&
          HitIntervalRules.ParseDelphiInteger("\u00A0$10", 7) == 7 &&
          HitIntervalRules.ParseDelphiInteger("-2147483648") == int.MinValue &&
          HitIntervalRules.ParseDelphiInteger("2147483648", 7) == 7,
        "interval parser covers Delphi decimal, signed hex, whitespace, and default fallback");
    var host = new HitIntervalHost([100u, 200u, 300u]);
    Check(!HitIntervalRules.TryApply(["$10", "-1", "bad"], host, out int invalid) && invalid == 2 &&
          host.Values.SequenceEqual([16u, uint.MaxValue, 300u]) && host.Writes.Count == 0,
        "invalid later interval retains earlier source-order updates and performs no INI writes");
    Check(HitIntervalRules.TryApply(["$10", "20", "30"], host, out invalid) && invalid == -1 &&
          host.Values.SequenceEqual([16u, 20u, 30u]) && host.Writes.SequenceEqual([("Intervals", "Speed0", 16), ("Intervals", "Speed1", 20), ("Intervals", "Speed2", 30)]),
        "valid interval save updates all values and persists ordered INI keys");
}

sealed class ProcessBlacklistHost : IAddProcessBlacklistHost
{
    private readonly HashSet<string> _hashes = new(StringComparer.OrdinalIgnoreCase);
    public int Count => _hashes.Count;
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public void LockBlacklist() => LockCount++;
    public AddedProcessBlacklistEntry? Add(string processName, string md5) =>
        _hashes.Add(md5) ? new AddedProcessBlacklistEntry(processName, md5.ToUpperInvariant()) : null;
    public void UnlockBlacklist() => UnlockCount++;
    public void ShowInformation(string message, string title) { }
}

sealed class AntiPlugHost(AntiPlugUpdateSettings settings) : IAntiPlugUpdateSettingsHost
{
    private AntiPlugUpdateSettings _settings = settings;
    public AntiPlugUpdateSettings? Applied { get; private set; }
    public List<string> Events { get; } = [];
    public AntiPlugUpdateSettings GetRuntimeSettings() => _settings;
    public void ApplyRuntimeSettings(AntiPlugUpdateSettings value) { Applied = value; _settings = value; Events.Add("apply"); }
    public void WriteIniBoolean(string section, string key, bool value) => Events.Add($"bool:{section}:{key}:{value}");
    public void WriteIniInteger(string section, string key, int value) => Events.Add($"int:{section}:{key}:{value}");
    public void WriteIniString(string section, string key, string value) => Events.Add($"string:{section}:{key}:{value}");
}

sealed class HitIntervalHost(uint[] initialValues) : IHitIntervalHost
{
    public uint[] Values { get; } = initialValues;
    public int Count => Values.Length;
    public string IniFileName => "intervals.ini";
    public List<(string Section, string Key, int Value)> Writes { get; } = [];
    public uint GetInterval(int index) => Values[index];
    public void SetInterval(int index, uint value) => Values[index] = value;
    public void WriteInteger(string fileName, string section, string key, int value) => Writes.Add((section, key, value));
    public void ShowInvalidValue(string message, string title) { }
}
