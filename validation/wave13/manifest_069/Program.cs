using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.MakeGameLogin;

ApplicationConfiguration.Initialize();
string gameRoot = FindGameRoot();
CheckManifest(gameRoot);
CheckHighlighter();
CheckVerifyCodeSourceAttribution(gameRoot);
CheckVmProtectAbi();
CheckClientConfigDialog();
CheckFilesConfig(gameRoot);
Console.WriteLine("Wave13 manifest_069 strict Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "uSynHighlighterSample.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void CheckManifest(string root)
{
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "069");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [@"M2Engine\uSynHighlighterSample.pas"] = [@"CSharpPort\staged\M2Engine\uSynHighlighterSample.cs"],
        [@"M2Engine\VerifyCodeUtils.pas"] = [@"CSharpPort\staged\LoginSrv\VerifyCodeUtils.cs"],
        [@"M2Engine\VMProtectSDK.pas"] = [@"CSharpPort\staged\M2Engine\VMProtectSDK.cs"],
        [@"MakeGameLogin\DelphiSource\ClientConfigDlg.pas"] = [@"CSharpPort\staged\MakeGameLogin\ClientConfigDlg.cs"],
        [@"MakeGameLogin\DelphiSource\FilesConfig.pas"] = [@"CSharpPort\staged\MakeGameLogin\FilesConfig.cs"]
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 069 has exactly five source units");
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(seen.Add(source), $"task 069 assigns {source} only once");
        Check(expected.TryGetValue(source, out string[]? mapped) && candidates.SequenceEqual(mapped),
            $"task 069 mapping matches the audit manifest for {source}");
        Check(File.Exists(Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar))),
            $"Delphi source exists for {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"assigned candidate exists for {source}: {candidate}");
    }
    Check(seen.SetEquals(expected.Keys), "task 069 source set is exact");

    Check(typeof(SynSampleHighlighter).Assembly.GetType("GameOfGeeM2.CSharp.M2Engine.VMProtectSDK32") is not null &&
          typeof(FilesConfigForm).Assembly.GetType("GameOfGeeM2.CSharp.MakeGameLogin.ClientConfigDlg") is not null &&
          typeof(FilesConfigForm).Assembly.GetType("GameOfGeeM2.CSharp.LoginSrv.VerifyCodeUtils") is not null,
        "all five assigned candidates are compiled into the strict Release validator");
}

static void CheckHighlighter()
{
    var kinds = SynSampleHighlighter.TokenizeLine("act BREAK [@head] <x> ;comment#1tail")
        .Where(token => token.Text.Length != 0)
        .Select(token => token.Kind).ToArray();
    Check(kinds.SequenceEqual([
        SampleTokenKind.Key, SampleTokenKind.Unknown, SampleTokenKind.Jump, SampleTokenKind.Unknown,
        SampleTokenKind.Paragraph, SampleTokenKind.Unknown, SampleTokenKind.ParameterLabels,
        SampleTokenKind.Unknown, SampleTokenKind.Comment, SampleTokenKind.Identifier]),
        "highlighter retains Delphi keyword and delimiter token classes");

    var scanner = new SynSampleHighlighter();
    scanner.SetLine(";open");
    Check(scanner.Next().Kind == SampleTokenKind.Comment && scanner.GetRange() == SampleRangeState.Line,
        "unterminated comment keeps its range open");
    scanner.SetLine("act");
    Check(scanner.Next().Kind == SampleTokenKind.Key && scanner.GetRange() == SampleRangeState.Line,
        "source range metadata does not change next-line token dispatch");
}

static void CheckVerifyCodeSourceAttribution(string root)
{
    string m2Source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Engine.VerifyCodeUtils.pas"));
    string loginSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LoginSrv.VerifyCodeUtils.pas"));
    string candidate = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginSrv", "VerifyCodeUtils.cs"));
    string m2Background = MethodBody(m2Source, "procedure DrawBackGround(");
    string loginBackground = MethodBody(loginSource, "procedure DrawBackGround(");

    Check(m2Background.Contains("DrawNoise(G,", StringComparison.Ordinal) &&
          m2Background.Contains("DrawLineNoise(G,", StringComparison.Ordinal) &&
          !m2Background.Contains("if IsDrawNoise", StringComparison.Ordinal),
        "M2Engine Delphi source always draws dot and line background noise");
    Check(loginBackground.Contains("if IsDrawNoise then", StringComparison.Ordinal) &&
          candidate.Contains("if (drawNoise)", StringComparison.Ordinal) &&
          candidate.Contains("LoginSrv/VerifyCodeUtils.pas", StringComparison.Ordinal),
        "the assigned shared candidate implements LoginSrv's DrawNoise-gated behavior");
    Check(!string.Equals(m2Background, loginBackground, StringComparison.Ordinal),
        "the assigned VerifyCode candidate is not source-equivalent to the M2Engine unit");

    // Preserve the candidate's LoginSrv behavior instead of applying an M2Engine-only
    // change to the same shared C# file used by LoginSrv's existing wave13/040 checks.
    var renderer = new RecordingRenderer();
    VerifyCodeUtils.MakeVerifyCode("Q", renderer, new VerifyFont("Arial", 10, 0, 0),
        waveValue: 0, drawNoise: false, random: new FixedRandom());
    Check(renderer.Events.SequenceEqual(["smoothing", "hatch", "smoothing", "captcha"]) && renderer.Curves == 0,
        "assigned LoginSrv candidate retains quiet-mode suppression of noise");
}

static string MethodBody(string source, string signature)
{
    int start = source.IndexOf(signature, StringComparison.Ordinal);
    if (start < 0) throw new InvalidOperationException("FAILED: source method not found: " + signature);
    int end = source.IndexOf("\nend;", start, StringComparison.Ordinal);
    if (end < 0) throw new InvalidOperationException("FAILED: source method end not found: " + signature);
    return source[start..end];
}

static void CheckVmProtectAbi()
{
    Check(Marshal.SizeOf<TVMProtectDate>() == 4 &&
          Marshal.OffsetOf<TVMProtectDate>(nameof(TVMProtectDate.bMonth)).ToInt32() == 2 &&
          Marshal.SizeOf<TVMProtectSerialNumberData>() == 1296 &&
          Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.bUserData)).ToInt32() == 1041,
        "VMProtect packed licensing records retain the Delphi layout");

    foreach ((Type type, string library, CallingConvention convention, string entryPrefix) in new[]
    {
        (typeof(VMProtectSDK32), "VMProtectSDK32.dll", CallingConvention.StdCall, ""),
        (typeof(VMProtectSDK64), "VMProtectSDK64.dll", CallingConvention.StdCall, ""),
        (typeof(VMProtectSDKMacOS), "libVMProtectSDK.dylib", CallingConvention.Cdecl, "_")
    })
    {
        MethodInfo[] imports = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttribute<DllImportAttribute>() is not null).ToArray();
        Check(imports.Length == 22, $"{type.Name} declares the full 22-export set");
        foreach (MethodInfo method in imports)
        {
            DllImportAttribute import = method.GetCustomAttribute<DllImportAttribute>()!;
            Check(import.Value == library && import.EntryPoint == entryPrefix + method.Name &&
                  import.ExactSpelling && import.CallingConvention == convention,
                $"{type.Name}.{method.Name} preserves its Delphi external-library ABI");
        }
    }
    Check(VMProtectSerialState.SERIAL_STATE_FLAG_MAX_BUILD_EXPIRED == 0x40 &&
          VMProtectActivationResult.ACTIVATION_NOT_AVAILABLE == 10,
        "VMProtect state and activation constants retain Delphi ordinals");
}

static void CheckClientConfigDialog()
{
    string directory = Path.Combine(Path.GetTempPath(), "Manifest069-Config-" + Guid.NewGuid().ToString("N"));
    string configPath = Path.Combine(directory, "Config.ini");
    try
    {
        RunOnStaAction(() =>
        {
            var state = new ClientConfigDlgState();
            state.gClientConfig[0] = true;
            state.gClientConfig[95] = true;
            state.gClientConfigEx[0] = true;
            state.gHumManuallyCustomHits[0] = 321;
            var host = new ConfigHost(configPath);
            using var dialog = new ClientConfigDlg(state, host);
            CheckedListBox[] groups = Descendants(dialog).OfType<CheckedListBox>().ToArray();
            NumericUpDown[] hits = Descendants(dialog).OfType<NumericUpDown>().ToArray();
            Check(groups.Length == 2 && groups[0].Items.Count == 96 && groups[1].Items.Count == 1,
                "client configuration dialog exposes 96 settings and one extension setting");
            Check(groups[0].GetItemChecked(0) && groups[0].GetItemChecked(95) && groups[1].GetItemChecked(0) &&
                  hits.Length == 5 && hits[0].Value == 321,
                "client configuration dialog loads all three source-backed state arrays");

            groups[0].SetItemChecked(1, true);
            groups[1].SetItemChecked(0, false);
            hits[4].Value = 65_536;
            Check(state.gClientConfig[1] && !state.gClientConfigEx[0] && state.gHumManuallyCustomHits[4] == 65_536,
                "dialog changes update the corresponding shared setting values");
            dialog.SaveConfig();
            Check(File.Exists(configPath) && host.SaveCount == 1,
                "OK save writes Config.ini and reports the shared state to the host");
            string saved = File.ReadAllText(configPath);
            Check(saved.Contains("Checked0=True", StringComparison.OrdinalIgnoreCase) &&
                  saved.Contains("Checked1=True", StringComparison.OrdinalIgnoreCase) &&
                  saved.Contains("CheckedEx0=False", StringComparison.OrdinalIgnoreCase) &&
                  saved.Contains("HumManuallyCustomHits0=321", StringComparison.OrdinalIgnoreCase) &&
                  saved.Contains("HumManuallyCustomHits4=65536", StringComparison.OrdinalIgnoreCase),
                "dialog persistence keeps the Delphi Setup key names and values");
        });
    }
    finally
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}

static void CheckFilesConfig(string root)
{
    string source = File.ReadAllText(Path.Combine(root, "MakeGameLogin", "DelphiSource", "FilesConfig.pas"));
    string candidate = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "MakeGameLogin", "FilesConfig.cs"));
    Check(source.Contains("CollectClientFiles(ClientDir + 'Data\\', False, 1)", StringComparison.Ordinal) &&
          source.Contains("CollectClientFiles(ClientDir + gResourcesDirName + '\\Graphics\\', True, 2)", StringComparison.Ordinal) &&
          source.Contains("CollectClientFiles(ClientDir + gResourcesDirName + '\\Map\\', True, 4)", StringComparison.Ordinal),
        "FilesConfig Delphi source distinguishes data, recursive Graphics, and Map scan paths");
    Check(candidate.Contains("CollectClientFiles(client + \"Data\", false, 1)", StringComparison.Ordinal) &&
          candidate.Contains("Path.Combine(client, _context.ResourceDirectoryName, \"Graphics\"), true, 2", StringComparison.Ordinal) &&
          candidate.Contains("Path.Combine(client, _context.ResourceDirectoryName, \"Map\"), true, 4", StringComparison.Ordinal),
        "FilesConfig candidate maps the source scan paths to the same list categories");
    Check(source.Contains("TargetWil := ExtractFilePath(ClientPakPath) + ChangeFileExt(ClientPakPath, '.wil')", StringComparison.Ordinal) &&
          candidate.Contains("Path.GetDirectoryName(clientPakPath) + Path.DirectorySeparatorChar + Path.ChangeExtension(clientPakPath, \".wil\")", StringComparison.Ordinal),
        "FilesConfig retains the source-confirmed double-directory Wil path shape");
    Check(source.Contains("gResourcesChanged := True", StringComparison.Ordinal) &&
          candidate.Contains("_context.ResourcesChanged = true", StringComparison.Ordinal),
        "resource-mode changes set the shared source flag");

    string tempFile = Path.Combine(Path.GetTempPath(), "Manifest069-empty-pak-" + Guid.NewGuid().ToString("N"));
    try
    {
        File.WriteAllBytes(tempFile, []);
        Check(!FilesConfigForm.IsPakFile(tempFile, "password"),
            "FilesConfig rejects an input too short to contain the source-required header");
    }
    finally { File.Delete(tempFile); }
}

static IEnumerable<Control> Descendants(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        yield return child;
        foreach (Control descendant in Descendants(child)) yield return descendant;
    }
}

static T RunOnSta<T>(Func<T> action)
{
    T? result = default;
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try { result = action(); }
        catch (Exception exception) { failure = exception; }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null) throw failure;
    return result!;
}

static void RunOnStaAction(Action action) => RunOnSta(() => { action(); return true; });

sealed class ConfigHost(string configFilePath) : IClientConfigDlgHost
{
    public string ConfigFilePath { get; } = configFilePath;
    public int SaveCount { get; private set; }
    public void ConfigurationSaved(ClientConfigDlgState state) => SaveCount++;
}

sealed class FixedRandom : IVerifyCodeRandom
{
    public int Next(int maxExclusive) => 0;
}

sealed class RecordingRenderer : IVerifyCodeRenderer
{
    public VerifyRect ClipRect => new(0, 0, 40, 20);
    public int Width => 40;
    public int Height => 20;
    public List<string> Events { get; } = [];
    public int Curves { get; private set; }
    public int ColorToRgb(int delphiColor) => delphiColor;
    public void SetSmoothingMode(VerifySmoothingMode mode) => Events.Add("smoothing");
    public void SetTextRenderingHint(VerifyTextRenderingHint hint) { }
    public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle, uint foregroundArgb, uint backgroundArgb) => Events.Add("hatch");
    public void FillEllipse(float x, float y, float width, float height, uint foregroundArgb, uint backgroundArgb) => Events.Add("dot");
    public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width) => Events.Add("line");
    public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension, uint colorArgb, float width) => Curves++;
    public IVerifyCodeBitmap CreateBitmap(int width, int height) => new EmptyBitmap(width, height);
    public void FillBitmap(IVerifyCodeBitmap bitmap, int color) { }
    public bool IsFontFamilyAvailable(string familyName, byte style) => true;
    public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName, byte style, float sizePoints,
        VerifyRectF layout, VerifyStringAlignment horizontalAlignment, VerifyStringAlignment verticalAlignment,
        VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb) => Events.Add("captcha");
    public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY, int transparentColor) { }
}

sealed class EmptyBitmap(int width, int height) : IVerifyCodeBitmap
{
    private readonly int[] _pixels = new int[checked(width * height)];
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int GetPixel(int x, int y) => _pixels[checked(y * Width + x)];
    public void SetPixel(int x, int y, int color) => _pixels[checked(y * Width + x)] = color;
    public void Dispose() { }
}
