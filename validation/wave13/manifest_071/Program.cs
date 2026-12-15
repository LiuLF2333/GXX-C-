using System.Buffers.Binary;
using System.Drawing;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MircroServer;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        ApplicationConfiguration.Initialize();
        CheckManifest();
        CheckLoginConfigSourceContract();
        CheckLoginConfigUnboundedResolutionRanges();
        CheckIntegrationFileEdit();
        CheckDesignerIniRoundTrip();
        CheckLoginSkinRoundTrip();
        CheckCacheBuildWalks();
        Console.WriteLine("Wave13 manifest 071 checks passed.");
    }

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckLoginConfigUnboundedResolutionRanges()
{
    string dfm = ReadOutput("uFrmLoginConfig.dfm");
    string staged = ReadRepository("CSharpPort\\staged\\MakeGameLogin\\uFrmLoginConfig.cs");
    foreach (string name in new[] { "seMinPelsWidth", "seMaxPelsWidth", "seMinPelsHeight", "seMaxPelsHeight" })
    {
        int start = dfm.IndexOf($"object {name}: TSpinEdit", StringComparison.Ordinal);
        Check(start >= 0, $"DFM contains {name}");
        int end = dfm.IndexOf("\n        end", start, StringComparison.Ordinal);
        Check(end > start, $"DFM closes {name}");
        string declaration = dfm[start..end];
        Check(declaration.Contains("MinValue = 0", StringComparison.Ordinal) &&
              declaration.Contains("MaxValue = 0", StringComparison.Ordinal),
            $"Delphi leaves {name} unbounded with zero min/max");
        Check(staged.Contains($"{name} = NewSpin(int.MinValue, int.MaxValue)", StringComparison.Ordinal),
            $"C# preserves the full signed Int32 range for {name}");
    }

    int oldMinWidth = LoginConfigGlobals.gMinPelsWidth;
    int oldMaxWidth = LoginConfigGlobals.gMaxPelsWidth;
    int oldMinHeight = LoginConfigGlobals.gMinPelsHeight;
    int oldMaxHeight = LoginConfigGlobals.gMaxPelsHeight;
    try
    {
        LoginConfigGlobals.gMinPelsWidth = -1;
        LoginConfigGlobals.gMaxPelsWidth = -2;
        LoginConfigGlobals.gMinPelsHeight = -3;
        LoginConfigGlobals.gMaxPelsHeight = -4;
        using var form = new TFrmLoginConfig();
        MethodInfo init = typeof(TFrmLoginConfig).GetMethod("InitLoginConfigDlg", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FAILED: InitLoginConfigDlg method was not found");
        init.Invoke(form, null);
        Check(form.seMinPelsWidth.Value == -1 && form.seMaxPelsWidth.Value == -2 &&
              form.seMinPelsHeight.Value == -3 && form.seMaxPelsHeight.Value == -4,
            "saved signed resolution bounds survive dialog initialization without clamping");
    }
    finally
    {
        LoginConfigGlobals.gMinPelsWidth = oldMinWidth;
        LoginConfigGlobals.gMaxPelsWidth = oldMaxWidth;
        LoginConfigGlobals.gMinPelsHeight = oldMinHeight;
        LoginConfigGlobals.gMaxPelsHeight = oldMaxHeight;
    }
}

static void CheckManifest()
{
    using JsonDocument document = JsonDocument.Parse(ReadOutput("audit-assignments.json"));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "071");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["MakeGameLogin\\DelphiSource\\uFrmIntegration.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\uFrmIntegration.cs"],
        ["MakeGameLogin\\DelphiSource\\uFrmJSYDesign.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\uFrmJSYDesign.cs"],
        ["MakeGameLogin\\DelphiSource\\uFrmLoginConfig.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\uFrmLoginConfig.cs"],
        ["MakeGameLogin\\DelphiSource\\uFrmLoginSkin.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\uFrmLoginSkin.cs"],
        ["MircroServer\\DelphiSource\\uCacheBuild.pas"] = ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uCacheBuild.cs"]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 071 assigns exactly five source units");
    string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", ".."));
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? assigned) && candidates.SequenceEqual(assigned!),
            $"task 071 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"assigned Delphi source is available for {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"assigned staged candidate exists for {source}");
    }
}

static void CheckLoginConfigSourceContract()
{
    string delphi = ReadOutput("uFrmLoginConfig.pas");
    string staged = ReadRepository("CSharpPort\\staged\\MakeGameLogin\\uFrmLoginConfig.cs");
    foreach (string key in new[]
    {
        "ScreenWidth", "ScreenHeight", "BitCount", "WindowMode", "Hardware", "VSync",
        "GameLoginMinimize", "ReadLocalSvrList", "LoginCloseAllGame", "MinPelsWidth",
        "MaxPelsWidth", "MinPelsHeight", "MaxPelsHeight", "CheckServerListKey",
        "DisableUpdateGameLogin", "OnlyUpdateLogin", "ClientDirName", "IniSectionSetup",
        "IniSectionServer", "IniSectionUpgrade", "InstallProtectDrv"
    })
        Check(delphi.Contains($"'{key}'", StringComparison.Ordinal) &&
              staged.Contains($"\"{key}\"", StringComparison.Ordinal),
            $"login config preserves Delphi Setup key {key}");

    Check(delphi.Contains("gDirectoryList.IndexOf(s) < 0", StringComparison.Ordinal) &&
          delphi.Contains("gFileNameList.IndexOf(s) < 0", StringComparison.Ordinal),
        "Delphi deduplicates directory and file names with TStringList.IndexOf");
    Check(staged.Contains("names.Contains(value, StringComparer.CurrentCultureIgnoreCase)", StringComparison.Ordinal) &&
          TFrmLoginConfig.ContainsName(["Data\\Prguse.wil"], "data\\PRGUSE.WIL"),
        "TStringList default case-insensitive duplicate behavior is preserved");
    Check(new[] { "Data", "Map", "Wav", "Data\\Prguse.wil", "Data\\Prguse2.wil", "Data\\Prguse3.wil" }
        .All(value => ReadOutput("Main.pas").Contains(value, StringComparison.OrdinalIgnoreCase)),
        "the owner supplies the source default resource filters");
}

static void CheckIntegrationFileEdit()
{
    using var edit = new IntegrationFileEdit();
    int clicks = 0;
    edit.ButtonClick += (_, _) => clicks++;
    edit.Text = "resources\\配置.txt";
    Check(edit.Text == "resources\\配置.txt", "integration file edit retains editable Unicode text");
    Button browse = edit.Controls.OfType<Button>().Single();
    browse.PerformClick();
    Check(clicks == 1, "integration browse button forwards one click event");

    string delphi = ReadOutput("uFrmIntegration.pas");
    Check(delphi.Contains("IniFile.WriteString('Setup', '必备插件文件', btnPlugFileName.Text)", StringComparison.Ordinal) &&
          ReadRepository("CSharpPort\\staged\\MakeGameLogin\\uFrmIntegration.cs")
              .Contains("ini.WriteString(IniSection, \"必备插件文件\", btnPlugFileName.Text)", StringComparison.Ordinal),
        "integration plugin path is persisted directly from its edit control");
}

static void CheckDesignerIniRoundTrip()
{
    var host = new DesignerHost();
    var hints = new DesignerHints();
    using var form = new TFrmJSYDesign(host, hints);
    Control control = host.Control ?? throw new InvalidOperationException("FAILED: designer host did not populate its control");
    control.SetBounds(31, 42, 123, 24);
    control.Text = "source caption";
    hints.SetHint(control, "source hint");
    control.ForeColor = Color.FromArgb(12, 34, 56);
    form.PaintPanel.Size = new Size(444, 333);
    form.PaintPanel.Text = "source panel";

    var ini = new MemoryDesignerIni();
    form.SaveToIniStream(ini);
    Check(ini.ReadInteger("FrmJSYDlg", "CW", 0) == 428 && ini.ReadInteger("FrmJSYDlg", "CH", 0) == 295,
        "designer writes panel dimensions excluding padding");
    Check(ini.ReadString("FrmJSYDlg", "C", string.Empty) == "source panel" &&
          ini.ReadInteger("TestControl", "L", 0) == 31 && ini.ReadString("TestControl", "Hint", string.Empty) == "source hint",
        "designer writes Delphi section and recursive control keys");

    control.SetBounds(1, 2, 3, 4);
    control.Text = "changed";
    hints.SetHint(control, "changed hint");
    form.PaintPanel.Size = new Size(200, 150);
    form.PaintPanel.Text = "changed panel";
    form.LoadFromIniStream(ini);
    Check(control.Left == 31 && control.Top == 42 && control.Width == 123 && control.Height == 24 &&
          control.Text == "source caption" && hints.GetHint(control) == "source hint",
        "designer reload restores child geometry, caption, and hint");
    Check(form.PaintPanel.Width == 444 && form.PaintPanel.Height == 333 && form.PaintPanel.Text == "source panel",
        "designer reload restores panel dimensions and text");

    // The real NewUI/JSY.ini stores Delphi TColor system markers, e.g.
    // clWindowText = $FF000008 = -16777208. They must resolve as system colors
    // and retain the marker when the document is saved again.
    var systemColorIni = new MemoryDesignerIni();
    systemColorIni.WriteInteger("TestControl", "F.Color", -16777208);
    control.Font = new Font("Tahoma", 12F, FontStyle.Regular, GraphicsUnit.Point);
    form.LoadFromIniStream(systemColorIni);
    Check(control.ForeColor.ToKnownColor() == SystemColors.WindowText.ToKnownColor(),
        "Delphi clWindowText loads as the Windows system text color");
    form.SaveToIniStream(systemColorIni);
    Check(systemColorIni.ReadInteger("TestControl", "F.Color", 0) == -16777208,
        "saving preserves the Delphi system-color marker rather than freezing RGB");
}

static void CheckLoginSkinRoundTrip()
{
    using var original = new LoginSkinData();
    original.SetInt32(5, 0x12345678);
    original.MarqueeType = "png";
    original.GetStream(0x6F4).Write([0x89, 0x50, 0x4E, 0x47]);
    original.GetStream(0x6F4).Position = 0;
    original.GetStream(0x7F4).Write([0x2A, 0x7B, 0x01]);
    original.GetStream(0x7F4).Position = 0;

    byte[] file = LoginSkinFile.Save(original);
    byte[] guid = [0x40, 0xDB, 0xAE, 0xE6, 0x70, 0x43, 0xF9, 0x4B, 0x96, 0xD5, 0x45, 0x7D, 0x91, 0xAC, 0x87, 0x36];
    Check(file.AsSpan(0, 16).SequenceEqual(guid) && BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(16, 4)) == 5,
        "skin writer emits the source GUID and version 5 header");
    int payloadLength = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(20, 4));
    Check(payloadLength == file.Length - 28 &&
          BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(24, 4)) == LoginSkinFile.Crc32(file.AsSpan(28)),
        "skin writer stores payload size and source CRC32");

    using var restored = new LoginSkinData();
    Check(LoginSkinFile.TryLoad(file, restored), "skin reader accepts a valid saved stream");
    Check(restored.GetInt32(5) == 0x12345678 && restored.MarqueeType == "png" &&
          restored.GetStream(0x6F4).ToArray().SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }) &&
          restored.GetStream(0x7F4).ToArray().SequenceEqual(new byte[] { 0x2A, 0x7B, 0x01 }),
        "skin round trip preserves fixed fields, marquee type, and first/last image streams");
    file[^1] ^= 0xFF;
    Check(!LoginSkinFile.TryLoad(file, restored), "skin reader rejects a payload with a broken source CRC");
}

static void CheckCacheBuildWalks()
{
    string root = Path.Combine(Path.GetTempPath(), "manifest071-" + System.Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        string resources = "Patch";
        (string Relative, string Name)[] accepted =
        [
            ("Data", "base.MAP"), ("Data", "base.wzl"), ("Data", "base.mp3"),
            ("Data\\ui\\nested", "form.uib"), ("Data\\books", "book.uib"),
            ("Data\\minimap", "mini.mmap"), ("Map", "map.map"),
            ("Wav", "music.WAV"), ("Wav", "sound.lst"),
            ("Patch\\Data", "archive.pak"), ("Patch\\Map", "patch.map"),
            ("Patch\\Graphics", "graphics.wzl"), ("Patch\\Graphics", "graphics.pak"),
            ("Patch\\HMapData", "height.wzl"), ("Patch\\Mir3MapData", "mir3.pak")
        ];
        foreach ((string relative, string name) in accepted)
        {
            string directory = Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, name), [1, 2, 3, 4]);
        }
        string nonRecursive = Path.Combine(root, "Data", "minimap", "nested");
        Directory.CreateDirectory(nonRecursive);
        File.WriteAllBytes(Path.Combine(nonRecursive, "ignored.mmap"), [1]);
        File.WriteAllBytes(Path.Combine(root, "Wav", "other.lst"), [1]);
        File.WriteAllBytes(Path.Combine(root, "Data", "ignored.bin"), [1]);

        var log = new CacheLog();
        var progress = new CacheProgress();
        var shared = new List<CacheBuild.SharedResource>();
        var keys = new CacheKeys();
        var backend = new CacheBackend();
        CacheBuild.CacheStats stats = CacheBuild.Build(root, resources, log, progress, shared, keys, backend);

        Check(stats.Total == accepted.Length && stats.Failed == 0 && stats.Generated == 12 && stats.Existed == 3,
            $"eleven Delphi resource scans classify raw, WZL, and PAK candidates as expected ({stats})");
        Check(log.Lines.Take(9).SequenceEqual(new[]
        {
            "正在加载Data\\...", "正在加载Map\\...", "正在加载Wav\\...",
            "正在加载Patch\\Data\\...", "正在加载Patch\\Map\\...", "正在加载Patch\\Graphics\\...",
            "正在加载Patch\\HMapData\\...", "正在加载Patch\\Mir3MapData\\...",
            $"正在缓存资源文件 [{accepted.Length}]..."
        }) && log.Lines.Skip(9).Count(line => line.StartsWith("缓存文件: ", StringComparison.Ordinal)) == 3,
            "cache builder logs Delphi scan headings, candidate total, and successful archive writes");
        Check(progress.Items.Count == accepted.Length && progress.Items.Select((item, index) => item.Done == index + 1 && item.Total == accepted.Length).All(x => x),
            "cache progress uses one-based processed count and full candidate total");
        Check(shared.Count == accepted.Length && shared.Any(item => item.Kind == CacheBuild.ShareKind.Pak) &&
              shared.Any(item => item.Kind == CacheBuild.ShareKind.Wzl) && shared.Any(item => item.Kind == CacheBuild.ShareKind.Wav) &&
              shared.Any(item => item.Kind == CacheBuild.ShareKind.Map),
            "cache scan publishes each candidate with its Delphi shared-resource kind");
        Check(backend.RawWrites == 9 && keys.Requests == 3,
            "raw candidates use the codec adapter while each missing pak queries its key source");

        Check(CacheBuild.IsRawCacheExtension(".MP3") && CacheBuild.IsRawCacheExtension(".mmap") &&
              CacheBuild.IsRawCacheExtension(".MAP") && !CacheBuild.IsRawCacheExtension(".pak"),
            "raw cache extension set is exactly the five source extensions");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static string ReadOutput(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
static string ReadRepository(string relativePath) => File.ReadAllText(Path.Combine(
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "..")),
    relativePath.Replace('\\', Path.DirectorySeparatorChar)));

sealed class DesignerHints : IDesignerHintStore
{
    private readonly Dictionary<Control, string> _values = new();
    public string GetHint(Control control) => _values.TryGetValue(control, out string? value) ? value : string.Empty;
    public void SetHint(Control control, string value) => _values[control] = value;
}

sealed class DesignerHost : IJSYDesignHost
{
    public Control? Control { get; private set; }
    public void PopulateDesignContent(Control paintPanel)
    {
        Control = new Label { Name = "TestControl", Text = "initial", Bounds = new Rectangle(4, 5, 60, 18) };
        paintPanel.Controls.Add(Control);
    }
    public void DesignSelectionChanged(Control? control) { }
    public void DesignerChanged() { }
}

sealed class CacheLog : CacheBuild.ICacheLog
{
    public List<string> Lines { get; } = [];
    public void Line(string message) => Lines.Add(message);
}

sealed class CacheProgress : CacheBuild.ICacheProgress
{
    public List<(string FileName, int Done, int Total)> Items { get; } = [];
    public void Step(string fileName, int done, int total) => Items.Add((fileName, done, total));
}

sealed class CacheKeys : CacheBuild.ICacheKeySource
{
    public int Requests { get; private set; }
    public string PasswordOf(string archivePath) { Requests++; return "source-tested-password"; }
}

sealed class CacheBackend : CacheBuild.ICacheBackend
{
    public int RawWrites { get; private set; }
    public bool IsRawCacheUpToDate(string sourcePath, string cachePath) => false;
    public void WriteRawCache(string sourcePath, string cachePath)
    {
        File.WriteAllBytes(cachePath, [0xCA, 0xFE]);
        RawWrites++;
    }
    public bool IsPakCacheUpToDate(string sourcePath, string cachePath) => false;
    public bool BuildPakCache(string sourcePath, string cachePath, string password, out string diagnostic)
    {
        File.WriteAllBytes(cachePath, [0xBA, 0xBE]);
        diagnostic = string.Empty;
        return true;
    }
}
}
