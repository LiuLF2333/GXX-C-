using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

string root = FindRepoRoot(AppContext.BaseDirectory);
VerifyManifestAndPriorCoverage(root);
VerifyPluginInterfaceAbi();
VerifyPowerBase64();
VerifyPluginHelpers();
VerifyPluginManagerLifecycle();
VerifyPluginManagerRefOutputsOnThrow();
VerifyPluginNativeLoadPath();
VerifyManagedPluginPath();
VerifySearchHighlighter();
Console.WriteLine("manifest_064 Release mapping, compilation, ABI, helper, manager, and painter checks passed.");

static void VerifyManifestAndPriorCoverage(string root)
{
    string manifestPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "064");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["M2Engine\\plgSearchHighlighter.pas"] = ["CSharpPort\\staged\\M2Engine\\plgSearchHighlighter.cs"],
        ["M2Engine\\PluginImplement.pas"] = ["CSharpPort\\staged\\M2Engine\\PluginImplement.cs"],
        ["M2Engine\\PluginInterface.pas"] = ["CSharpPort\\staged\\M2Engine\\PluginInterface.cs"],
        ["M2Engine\\PluginManager.pas"] = ["CSharpPort\\staged\\M2Engine\\PluginManager.cs"],
        ["M2Engine\\PowerBase64.pas"] = ["CSharpPort\\staged\\M2Engine\\PowerBase64.cs"]
    };

    JsonElement[] assignments = task.GetProperty("files").EnumerateArray().ToArray();
    Check(assignments.Length == expected.Count, "manifest task 064 has exactly five source assignments");
    foreach (JsonElement assignment in assignments)
    {
        string source = assignment.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"known manifest source {source}");
        Check(File.Exists(Path.Combine(root, "GameOfGeeM2", source.Replace('\\', Path.DirectorySeparatorChar))),
            $"Delphi source exists: {source}");
        string[] actual = assignment.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"exact candidate mapping for {source}");
        foreach (string candidate in actual)
            Check(File.Exists(Path.Combine(root, "GameOfGeeM2", candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"staged candidate exists: {candidate}");
    }

    string validation = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation");
    Check(File.Exists(Path.Combine(validation, "port_045", "PowerBase64.Check.csproj")), "PowerBase64 already has a focused validator");
    Check(File.Exists(Path.Combine(validation, "port_048", "PluginInterface.LayoutCheck.csproj")), "PluginInterface already has an ABI layout validator");
    Check(File.Exists(Path.Combine(validation, "port_049", "Port049.csproj")), "PluginImplement already has helper behavior checks");
    Check(File.Exists(Path.Combine(validation, "wave3_001", "SearchHighlighter.Check.csproj")), "search highlighter already has painter behavior checks");
    static bool ReferencesPluginManagerCandidate(string projectPath)
    {
        string project = File.ReadAllText(projectPath);
        return project.Contains("staged/M2Engine/PluginManager.cs", StringComparison.OrdinalIgnoreCase) ||
               project.Contains("staged\\M2Engine\\PluginManager.cs", StringComparison.OrdinalIgnoreCase);
    }

    Check(!Directory.EnumerateFiles(Path.Combine(validation, "wave12"), "*.csproj", SearchOption.AllDirectories)
            .Any(ReferencesPluginManagerCandidate),
        "wave12 validators do not compile the PluginManager candidate");
    string wave13 = Path.Combine(validation, "wave13");
    Check(!Directory.EnumerateFiles(wave13, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.StartsWith(Path.Combine(wave13, "manifest_064"), StringComparison.OrdinalIgnoreCase))
            .Any(ReferencesPluginManagerCandidate),
        "prior wave13 validators do not compile the PluginManager candidate");
    string adjacentUiProject = File.ReadAllText(Path.Combine(wave13, "manifest_051", "Manifest051.Check.csproj"));
    Check(adjacentUiProject.Contains("staged/M2Engine/Forms/uFrmPlugManager.cs", StringComparison.OrdinalIgnoreCase) &&
          !ReferencesPluginManagerCandidate(Path.Combine(wave13, "manifest_051", "Manifest051.Check.csproj")),
        "wave13 task 051 covers the plug-in manager form, not the PluginManager core candidate");
}

static void VerifyPluginInterfaceAbi()
{
    Check(M2PluginAbi.InterfaceVersion == 15, "M2 PluginInterface version");
    Check(Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.PluginID)).ToInt32() == 0, "PluginID is the first AppFunc field");
    Check(M2PluginAbi.NativePointerSize == 4 && M2PluginAbi.AppFunctionPointerCount == 3003 &&
          M2PluginAbi.AppFunctionTableSize == 12_012,
        "M2 PluginInterface records the 32-bit Delphi AppFunc table size");
    if (IntPtr.Size == M2PluginAbi.NativePointerSize)
    {
        M2PluginAbi.EnsureSupportedProcessArchitecture();
        Check(Marshal.SizeOf<TAppFuncDef>() == M2PluginAbi.AppFunctionTableSize,
            "Win32 AppFunc table matches the Delphi size");
    }
    else
    {
        bool rejected = false;
        try { M2PluginAbi.EnsureSupportedProcessArchitecture(); }
        catch (PlatformNotSupportedException) { rejected = true; }
        Check(rejected, "x64 process cannot claim the Win32 M2 native ABI");
    }
}

static void VerifyPowerBase64()
{
    Check(PowerBase64.EncodeBase64("Man"u8) == "t9mb", "custom alphabet encodes the Delphi Man vector");
    Span<byte> decoded = stackalloc byte[3];
    Check(PowerBase64.DecodeBase64("t9mb", decoded) == 3 && decoded.SequenceEqual("Man"u8),
        "custom alphabet decodes the Delphi Man vector");
    byte[] undersized = [0xCC, 0xCC];
    Check(PowerBase64.DecodeBase64("t9mb", undersized) == 3 && undersized.SequenceEqual(new byte[] { 0xCC, 0xCC }),
        "undersized output reports required size without writing");
}

static void VerifyPluginHelpers()
{
    using PluginTList list = PluginImplement.TListCreate();
    PluginImplement.TListAdd(list, 0x11);
    PluginImplement.TListAdd(list, 0x22);
    PluginImplement.TListExchange(list, 0, 1);
    Check(PluginImplement.TListGetItem(list, 0) == 0x22 && PluginImplement.TListIndexOf(list, 0x11) == 1,
        "TList preserves pointer order and identity operations");

    using PluginMemoryStream stream = PluginImplement.TMemoryStreamCreate();
    byte[] content = [1, 2, 3];
    Check(PluginImplement.TMemoryStreamWrite(stream, content) == content.Length, "memory stream writes all bytes");
    Check(PluginImplement.TMemoryStreamSeek(stream, 0, 0) == 0, "Delphi seek-origin ordinal zero means beginning");
    byte[] copy = new byte[3];
    Check(PluginImplement.TMemoryStreamRead(stream, copy) == 3 && copy.SequenceEqual(content), "memory stream reads stored bytes");
}

static void VerifyPluginManagerLifecycle()
{
    var runtime = new TestPluginRuntime();
    var manager = new PluginManager(runtime);
    var functionTable = new TestFunctionTable();
    int hooks = 0;
    int uninitializations = 0;
    int moduleReleases = 0;
    Plugin plugin = manager.AddEmbeddedPlugin("embedded.dll", "test plugin",
        new PluginHookSet { HookEngineReadyToStart = () => hooks++ },
        functionTable, () => uninitializations++, () => moduleReleases++);

    Check(manager.Count == 1 && plugin.IsInitialized && plugin.Description == "test plugin",
        "embedded initialization registers a live plugin");
    manager.HookEngineReadyToStart();
    Check(hooks == 1, "manager broadcasts engine-ready hook");

    manager.Remove(plugin);
    Check(manager.Count == 0 && plugin.IsInitialized && uninitializations == 0 && moduleReleases == 0,
        "Remove detaches a plugin without disposing it, as in Delphi");
    plugin.Dispose();
    Check(uninitializations == 1 && moduleReleases == 1 && functionTable.DisposeCount == 1,
        "detached plugin still releases resources when explicitly disposed");

    var ownedTable = new TestFunctionTable();
    int ownedUninitializations = 0;
    int ownedModuleReleases = 0;
    manager.AddEmbeddedPlugin("owned.dll", "owned plugin", new PluginHookSet(), ownedTable,
        () => ownedUninitializations++, () => ownedModuleReleases++);
    manager.Dispose();
    manager.Dispose();
    Check(ownedUninitializations == 1 && ownedModuleReleases == 1 && ownedTable.DisposeCount == 1,
        "manager disposal uninitializes and releases owned plugin resources exactly once");

    // A host-managed module may have no release callback (for example, the
    // host owns its lifetime separately).  Disposal must still complete the
    // managed lifecycle: detach the plugin, clear callbacks, and report it as
    // uninitialized after releasing the ABI table.
    var hostOnlyManager = new PluginManager(new TestPluginRuntime());
    var hostOnlyTable = new TestFunctionTable();
    int hostOnlyHooks = 0;
    var hostOnly = hostOnlyManager.AddEmbeddedPlugin("host-only.dll", "host-only",
        new PluginHookSet { HookEngineReadyToStart = () => hostOnlyHooks++ },
        hostOnlyTable, null, null);
    hostOnlyManager.HookEngineReadyToStart();
    Check(hostOnlyHooks == 1 && hostOnly.IsInitialized, "host-only plugin starts initialized");
    hostOnly.Dispose();
    Check(!hostOnly.IsInitialized && hostOnlyTable.DisposeCount == 1,
        "host-only plugin disposal clears initialized state and ABI table");
    hostOnlyManager.HookEngineReadyToStart();
    Check(hostOnlyHooks == 1, "host-only plugin callback is cleared after disposal");
    hostOnlyManager.Dispose();
}

static void VerifyPluginManagerRefOutputsOnThrow()
{
    var manager = new PluginManager(new TestPluginRuntime());
    manager.AddEmbeddedPlugin("throwing.dll", "throwing hooks", new PluginHookSet
    {
        HookGetIPLocal = (nint ip, nint destination, ref uint length) =>
        {
            length = 91;
            throw new InvalidOperationException("test");
        },
        HookDecryptScriptFile = (nint source, uint sourceLength, nint destination, ref uint length) =>
        {
            length = 92;
            throw new InvalidOperationException("test");
        },
        HookDecryptScriptLine = (nint source, uint sourceLength, nint destination, ref uint length) =>
        {
            length = 93;
            throw new InvalidOperationException("test");
        },
        HookGetVariableText = (nint npc, nint player, nint variable, nint value, ref uint length) =>
        {
            length = 94;
            throw new InvalidOperationException("test");
        },
        HookBaseObjectAttack = (nint instance, nint target, int magic, ref int power) =>
        {
            power = 95;
            throw new InvalidOperationException("test");
        },
        HookPlayerProcessMsgBegin = (nint player, ushort ident, int wParam, nint p1, nint p2,
            nint p3, nint msgObject, uint deliveryTime, nint message, ref int handled) =>
        {
            handled = 1;
            throw new InvalidOperationException("test");
        },
        HookDummyObjectRunBegin = (nint dummy, ref int handled) =>
        {
            handled = 1;
            throw new InvalidOperationException("test");
        },
    }, new TestFunctionTable(), null, () => { });

    uint length = 11;
    Check(!manager.HookGetIPLocal(0, 0, ref length) && length == 91,
        "GetIPLocal preserves ref length written before a plugin throws");
    length = 12;
    Check(!manager.HookDecryptScriptFile(0, 0, 0, ref length) && length == 92,
        "DecryptScriptFile preserves ref length written before a plugin throws");
    length = 13;
    Check(!manager.HookDecryptScriptLine(0, 0, 0, ref length) && length == 93,
        "DecryptScriptLine preserves ref length written before a plugin throws");
    length = 14;
    Check(!manager.HookGetVariableText(0, 0, 0, 0, ref length) && length == 94,
        "GetVariableText preserves ref length written before a plugin throws");

    int power = 15;
    manager.HookBaseObjectAttack(0, 0, 0, ref power);
    Check(power == 95, "attack hook preserves ref power written before a plugin throws");
    bool handled = false;
    manager.HookPlayerProcessMsgBegin(0, 0, 0, 0, 0, 0, 0, 0, 0, ref handled);
    Check(handled, "message hook preserves ref handled written before a plugin throws");
    handled = false;
    manager.HookDummyObjectRunBegin(0, ref handled);
    Check(handled, "dummy-run hook preserves ref handled written before a plugin throws");
    manager.Dispose();
}

static void VerifyPluginNativeLoadPath()
{
    // Exercise NativeLibrary.Load against a real Windows system DLL without
    // inventing a Delphi object or invoking Init. kernel32 has no plug-in Init
    // export, so this verifies the loader's rejection and resource cleanup path.
    if (!OperatingSystem.IsWindows()) return;

    string systemDll = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
    Check(File.Exists(systemDll), "Windows kernel32 DLL exists for native loader check");
    var manager = new PluginManager(new TestPluginRuntime());
    var plugin = manager.AddPlugin();
    plugin.FileName = "kernel32.dll";
    var functionTable = new TestFunctionTable();

    bool loaded = plugin.TryLoad(systemDll, functionTable, out string error);
    Check(!loaded, "native DLL without Init export is rejected");
    if (IntPtr.Size == M2PluginAbi.NativePointerSize)
        Check(error.Contains("does not export Init", StringComparison.Ordinal), "missing Init error is reported");
    else
        Check(error.Contains("Win32-only", StringComparison.Ordinal), "non-Win32 process is rejected before native load");
    Check(!plugin.IsInitialized && manager.Count == 0, "failed native load detaches uninitialized plugin");
    Check(functionTable.DisposeCount == 1, "failed native load disposes the callback table once");
    plugin.Dispose();
    Check(functionTable.DisposeCount == 1, "repeated failed-load cleanup is idempotent");
    manager.Dispose();
}

static void VerifyManagedPluginPath()
{
    var runtime = new TestPluginRuntime();
    var managed = new TestManagedPlugin();
    var nativeLibrary = new TestNativePluginLibrary();
    var manager = new PluginManager(runtime, nativeLibrary);
    Plugin plugin = manager.AddManagedPlugin(managed);

    Check(plugin.IsInitialized && plugin.Description == "managed plugin" &&
          manager.ConfiguredPlugins.SequenceEqual(["managed.plugin"]),
        "managed plugin registration preserves identity without native loading");
    manager.HookEngineReadyToStart();
    Check(managed.EngineReadyCalls == 1, "managed plugin hook is dispatched directly");
    Check(runtime.AppFunctionTableCreations == 0 && nativeLibrary.LoadCalls == 0,
        "managed registration does not create a Delphi ABI table or load a native DLL");
    manager.Dispose();
    manager.Dispose();
    Check(managed.DisposeCount == 1, "managed plugin is disposed exactly once");
}

static void VerifySearchHighlighter()
{
    var editor = new TestEditor(new TestSearchEngine([new(2, 3), new(5, 3)]), "xneedley", new(2, 1));
    using var plugin = new TSearchTextHightlighterSynEditPlugin(editor);
    var canvas = new TestCanvas();
    plugin.AfterPaint(canvas, default, 1, 1);
    Check(canvas.Rectangles.SequenceEqual([new SearchPixelRect(50, 5, 74, 25)]),
        "search highlighter skips the match at BlockBegin and paints the other result");
    Check(canvas.FontSaves == 1 && canvas.FontRestores == 1 && canvas.FontReleases == 1,
        "search highlighter restores font after successful paint and releases its snapshot");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindRepoRoot(string start)
{
    for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "M2Engine", "PluginManager.pas")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 workspace.");
}

sealed class TestPluginRuntime : IPluginRuntime
{
    public string PluginDirectory => Path.GetTempPath();
    public Encoding LegacyEncoding => Encoding.Latin1;
    public int AppFunctionTableCreations { get; private set; }
    public void Log(string message, bool showDialog = true) { }
    public bool CreateAppFunctionTable(Plugin plugin, int featureFlag, out IPluginAppFunctionTable? table, out string error)
    {
        AppFunctionTableCreations++;
        table = new TestFunctionTable();
        error = string.Empty;
        return true;
    }
    public void LoadEmbeddedInternalPlugins(PluginManager manager, string settingsFile) { }
}

sealed class TestNativePluginLibrary : IPluginNativeLibrary
{
    public int LoadCalls { get; private set; }
    public nint Load(string path) { LoadCalls++; throw new InvalidOperationException("Unexpected native load."); }
    public bool TryGetExport(nint module, string name, out nint address) { address = 0; return false; }
    public void Free(nint module) { }
}

sealed class TestFunctionTable : IPluginAppFunctionTable
{
    public nint Pointer => 1;
    public int Size => IntPtr.Size * 3003;
    public uint Crc => 0;
    public int DisposeCount { get; private set; }
    public void Dispose() => DisposeCount++;
}

sealed class TestManagedPlugin : IManagedPlugin
{
    public string Name => "managed.plugin";
    public string Description => "managed plugin";
    public int EngineReadyCalls { get; private set; }
    public int DisposeCount { get; private set; }
    public PluginHookSet Hooks => new() { HookEngineReadyToStart = () => EngineReadyCalls++ };
    public void Dispose() => DisposeCount++;
}

sealed class TestSearchEngine(IReadOnlyList<SearchHighlightMatch> matches) : ITextSearchEngine
{
    public string Pattern => "needle";
    public IReadOnlyList<SearchHighlightMatch> FindAll(string lineText) => matches;
}

sealed class TestEditor(ITextSearchEngine searchEngine, string line, SearchBufferCoord blockBegin) : ISearchHighlightEditor
{
    public ITextSearchEngine? SearchEngine => searchEngine;
    public SearchBufferCoord BlockBegin => blockBegin;
    public string GetLine(int zeroBasedLineIndex) => zeroBasedLineIndex == 0 ? line : throw new ArgumentOutOfRangeException(nameof(zeroBasedLineIndex));
    public SearchBufferCoord BufferToDisplayPos(SearchBufferCoord bufferCoord) => bufferCoord;
    public SearchPixelPoint RowColumnToPixels(SearchBufferCoord displayCoord) => new(displayCoord.X * 10, displayCoord.Y * 5);
    public int CharWidth => 8;
    public int LineHeight => 20;
}

sealed class TestCanvas : ISearchHighlightCanvas
{
    public int FontSaves { get; private set; }
    public int FontRestores { get; private set; }
    public int FontReleases { get; private set; }
    public List<SearchPixelRect> Rectangles { get; } = [];
    public IDisposable SaveFont() { FontSaves++; return new FontSnapshot(() => FontReleases++); }
    public void RestoreFont(IDisposable savedFont) => FontRestores++;
    public void SetBrush(int? color, bool solid) { }
    public void SetPen(int? color, bool solid) { }
    public void FillRectangle(SearchPixelRect rectangle) => Rectangles.Add(rectangle);
    public void DrawText(string text, SearchPixelRect clipRectangle, int x, int y) { }

    private sealed class FontSnapshot(Action release) : IDisposable
    {
        public void Dispose() => release();
    }

}
