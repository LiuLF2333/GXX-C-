using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Test.Check(Marshal.SizeOf<TScriptCmdParam>() == (IntPtr.Size == 8 ? 272 : 136), "TScriptCmdParam layout changed.");
Test.Check(Marshal.SizeOf<TAppFuncDef>() == (IntPtr.Size == 8 ? 24_024 : 12_012), "TAppFuncDef layout changed.");
Test.Check(Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.Memory)).ToInt32() == IntPtr.Size,
    "TAppFuncDef.PluginID/Memory offset changed.");

var pathRoot = Path.Combine(Path.GetTempPath(), "m2-plugin-paths-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(pathRoot);
try
{
    Directory.CreateDirectory(Path.Combine(pathRoot, "nested"));
    string normalPath = Path.Combine(pathRoot, "normal.dll");
    string nestedPath = Path.Combine(pathRoot, "nested", "nested.dll");
    string outsidePath = Path.Combine(Path.GetDirectoryName(pathRoot)!, Path.GetFileName(pathRoot) + "-outside.dll");
    File.WriteAllBytes(normalPath, Array.Empty<byte>());
    File.WriteAllBytes(nestedPath, Array.Empty<byte>());
    File.WriteAllBytes(outsidePath, Array.Empty<byte>());

    Test.Check(PluginManager.TryResolveConfiguredPluginPath(pathRoot, "normal.dll", out string resolvedNormal) &&
               Path.GetFullPath(resolvedNormal) == Path.GetFullPath(normalPath),
        "A normal relative PlugList entry resolves beneath the plugin directory.");
    Test.Check(PluginManager.TryResolveConfiguredPluginPath(pathRoot, Path.Combine("nested", "nested.dll"), out string resolvedNested) &&
               Path.GetFullPath(resolvedNested) == Path.GetFullPath(nestedPath),
        "A nested relative PlugList entry remains supported.");
    Test.Check(!PluginManager.TryResolveConfiguredPluginPath(pathRoot, Path.Combine("..", Path.GetFileName(outsidePath)), out _),
        "Parent-directory traversal cannot escape the plugin directory.");
    Test.Check(!PluginManager.TryResolveConfiguredPluginPath(pathRoot, outsidePath, out _),
        "A rooted PlugList path cannot replace the configured plugin directory.");
    Test.Check(!PluginManager.TryResolveConfiguredPluginPath(pathRoot, string.Empty, out _) &&
               !PluginManager.TryResolveConfiguredPluginPath(pathRoot, "   ", out _),
        "Empty plugin path entries are rejected.");

    // Existing reparse points must not redirect an apparently relative entry out
    // of the plugin root. Skip only when this process cannot create a symlink.
    try
    {
        string link = Path.Combine(pathRoot, "outside-link.dll");
        File.CreateSymbolicLink(link, outsidePath);
        Test.Check(!PluginManager.TryResolveConfiguredPluginPath(pathRoot, "outside-link.dll", out _),
            "A symlink entry cannot redirect plugin loading outside the configured directory.");
    }
    catch (Exception ex) when (ex is UnauthorizedAccessException or PlatformNotSupportedException or IOException)
    {
        // The lexical rooted/traversal checks above remain mandatory on hosts
        // where the OS does not allow the test process to create symlinks.
    }
}
finally
{
    Directory.Delete(pathRoot, recursive: true);
    string outsidePath = Path.Combine(Path.GetDirectoryName(pathRoot)!, Path.GetFileName(pathRoot) + "-outside.dll");
    if (File.Exists(outsidePath)) File.Delete(outsidePath);
}

var folder = Path.Combine(Path.GetTempPath(), "m2-plugin-loading-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
string escapedPlugin = Path.Combine(Path.GetDirectoryName(folder)!, Path.GetFileName(folder) + "-escaped.dll");
try
{
    File.WriteAllText(Path.Combine(folder, "PlugList.txt"), "sample.dll\n");
    File.WriteAllBytes(Path.Combine(folder, "sample.dll"), Array.Empty<byte>());
    File.WriteAllBytes(escapedPlugin, Array.Empty<byte>());

    File.WriteAllText(Path.Combine(folder, "PlugList.txt"),
        "../" + Path.GetFileName(escapedPlugin) + Environment.NewLine + Path.GetFullPath(escapedPlugin) + Environment.NewLine);
    var pathRuntime = new FakeRuntime(folder, () => { });
    var pathLibrary = new FakeNativeLibrary();
    using (var manager = new PluginManager(pathRuntime, pathLibrary))
    {
        manager.LoadPluginList();
        Test.Check(manager.Count == 0 && pathRuntime.TableCreateCount == 0 && pathLibrary.LoadCount == 0,
            "Traversal and rooted PlugList entries are rejected before ABI table creation or native load.");
    }
    File.WriteAllText(Path.Combine(folder, "PlugList.txt"), "sample.dll\n");

    if (IntPtr.Size == 4)
    {

    int initCalls = 0, uninitCalls = 0, tableDisposals = 0;
    string seenCommand = string.Empty;
    string seenDescription = string.Empty;
    int seenNativeCommandCode = -1;
    PluginAbi.Init init = (nint appFunc, uint crc, int extParam, nint description, ref uint descriptionLength) =>
    {
        initCalls++;
        Test.Check(appFunc == (nint)0x1234 && crc == 0xABCDu && extParam == 0,
            "Init received an unexpected AppFunc pointer, CRC, or ExtParam.");
        byte[] bytes = Encoding.ASCII.GetBytes("fixture plugin\0");
        Marshal.Copy(bytes, 0, description, bytes.Length);
        descriptionLength = (uint)bytes.Length;
        return 1;
    };
    PluginAbi.UnInit uninit = () => uninitCalls++;
    PluginAbi.LoadCommand loadCondition = command =>
    {
        seenCommand = Marshal.PtrToStringAnsi(command) ?? string.Empty;
        return 3;
    };
    PluginAbi.ProcessScript processCondition = commandParam =>
    {
        var native = Marshal.PtrToStructure<NativeScriptCommandParam>(commandParam);
        seenNativeCommandCode = native.CommandCode;
        return 1;
    };
    var library = new FakeNativeLibrary();
    library.Set("Init", init);
    library.Set("UnInit", uninit);
    library.Set("HookNpcLoadConditionCmd", loadCondition);
    library.Set("HookNpcConditionProcess", processCondition);
    var runtime = new FakeRuntime(folder, () => tableDisposals++);
    using (var manager = new PluginManager(runtime, library))
    {
        manager.LoadPluginList();
        Test.Check(manager.Count == 1 && initCalls == 1, "Configured native plugin did not initialize once.");
        var plugin = manager.Items[0];
        Test.Check(plugin.Description == "fixture plugin", "Init description was not decoded.");
        int code = manager.HookNpcLoadConditionCmd("SAMPLE");
        Test.Check(code == 2003 && seenCommand == "SAMPLE", "NPC condition command was not registered through its hook.");
        Test.Check(manager.HookNpcConditionProcess(code, new PluginScriptCommandParam()),
            "NPC condition process hook result was not returned.");
        Test.Check(seenNativeCommandCode == 3, "The script parameter did not receive the plugin-local command code.");
    }
    Test.Check(uninitCalls == 1 && library.FreeCount == 1 && tableDisposals == 1,
        "Plugin disposal did not call UnInit and release the module/table exactly once.");

    File.WriteAllText(Path.Combine(folder, "PlugList.txt"), "broken.dll\n");
    File.WriteAllBytes(Path.Combine(folder, "broken.dll"), Array.Empty<byte>());
    int failedLoadUnInitCalls = 0, failedLoadTableDisposals = 0;
    var brokenLibrary = new FakeNativeLibrary(throwOnLookup: "HookGetIPLocal");
    brokenLibrary.Set("Init", init);
    brokenLibrary.Set("UnInit", (PluginAbi.UnInit)(() => failedLoadUnInitCalls++));
    using (var manager = new PluginManager(new FakeRuntime(folder, () => failedLoadTableDisposals++), brokenLibrary))
    {
        manager.LoadPluginList();
        Test.Check(manager.Count == 0, "Plugin with an export-binding failure must not be attached.");
    }
    Test.Check(failedLoadUnInitCalls == 1 && brokenLibrary.FreeCount == 1 && failedLoadTableDisposals == 1,
        "A post-Init binding failure must UnInit and release its module/table.");
    }
    else
    {
        int rejectedTableDisposals = 0;
        var rejectedLibrary = new FakeNativeLibrary();
        using (var manager = new PluginManager(new FakeRuntime(folder, () => rejectedTableDisposals++), rejectedLibrary))
        {
            manager.LoadPluginList();
            Test.Check(manager.Count == 0, "Win32-only M2 plug-ins must be rejected in an x64 process.");
        }
        Test.Check(rejectedLibrary.LoadCount == 0 && rejectedTableDisposals == 1,
            "Architecture rejection must happen before native load and dispose the AppFunc table.");
    }

    // Exercise the real NativeLibrary path through PluginManager. Kernel32 has
    // no plug-in Init export, so this covers module load, missing-export abort,
    // module release and AppFunc table cleanup without Delphi objects.
    if (OperatingSystem.IsWindows())
    {
        var systemFolder = Path.Combine(Path.GetTempPath(), "m2-plugin-system-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(systemFolder);
        try
        {
            var kernel32 = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
            File.Copy(kernel32, Path.Combine(systemFolder, "kernel32.dll"));
            File.WriteAllText(Path.Combine(systemFolder, "PlugList.txt"), "kernel32.dll\n");
            int nativeTableDisposals = 0;
            var trackingLibrary = new TrackingNativeLibrary();
            var systemRuntime = new FakeRuntime(systemFolder, () => nativeTableDisposals++);
            int managerCountAfterFailedLoad;
            using (var manager = new PluginManager(systemRuntime, trackingLibrary))
            {
                manager.LoadPluginList();
                managerCountAfterFailedLoad = manager.Count;
            }
            Test.Check(managerCountAfterFailedLoad == 0, "A DLL without Init should not attach as a plugin.");
            if (IntPtr.Size == 4)
            {
                Test.Check(trackingLibrary.LoadCount == 1 && trackingLibrary.FreeCount == 1,
                    "Missing-Init load did not release its real native module.");
            }
            else
            {
                Test.Check(trackingLibrary.LoadCount == 0 && trackingLibrary.FreeCount == 0,
                    "x64 architecture rejection must happen before real native load.");
            }
            Test.Check(nativeTableDisposals == 1, "Missing-Init load did not dispose its AppFunc table.");
        }
        finally { Directory.Delete(systemFolder, recursive: true); }
    }

    Console.WriteLine("Managed plugin Init/export dispatch/unload and native module load checks passed.");
}
finally
{
    Directory.Delete(folder, recursive: true);
    if (File.Exists(escapedPlugin)) File.Delete(escapedPlugin);
}

sealed class FakeNativeLibrary : IPluginNativeLibrary
{
    private readonly Dictionary<string, nint> _exports = new(StringComparer.Ordinal);
    private readonly List<Delegate> _roots = new();
    private readonly string? _throwOnLookup;
    public FakeNativeLibrary(string? throwOnLookup = null) => _throwOnLookup = throwOnLookup;
    public int FreeCount { get; private set; }
    public int LoadCount { get; private set; }
    public void Set<T>(string name, T callback) where T : Delegate
    {
        _roots.Add(callback);
        _exports.Add(name, Marshal.GetFunctionPointerForDelegate(callback));
    }
    public nint Load(string path) { LoadCount++; return (nint)0x5678; }
    public bool TryGetExport(nint module, string name, out nint address)
    {
        if (name == _throwOnLookup) throw new InvalidOperationException("fixture export lookup failure");
        return _exports.TryGetValue(name, out address);
    }
    public void Free(nint module) => FreeCount++;
}

sealed class TrackingNativeLibrary : IPluginNativeLibrary
{
    private readonly NativePluginLibrary _inner = new();
    public int LoadCount { get; private set; }
    public int FreeCount { get; private set; }
    public nint Load(string path) { LoadCount++; return _inner.Load(path); }
    public bool TryGetExport(nint module, string name, out nint address) => _inner.TryGetExport(module, name, out address);
    public void Free(nint module) { FreeCount++; _inner.Free(module); }
}

sealed class FakeRuntime : IPluginRuntime
{
    private readonly Action _onTableDispose;
    public int TableCreateCount { get; private set; }
    public FakeRuntime(string directory, Action onTableDispose)
    {
        PluginDirectory = directory;
        _onTableDispose = onTableDispose;
    }
    public string PluginDirectory { get; }
    public Encoding LegacyEncoding => Encoding.Latin1;
    public void Log(string message, bool showDialog = true) { }
    public bool CreateAppFunctionTable(Plugin plugin, int featureFlag, out IPluginAppFunctionTable? table, out string error)
    {
        TableCreateCount++;
        Test.Check(featureFlag == -1, "Plugin manager did not request the complete AppFunc table.");
        table = new FakeAppFunctionTable(_onTableDispose);
        error = string.Empty;
        return true;
    }
    public void LoadEmbeddedInternalPlugins(PluginManager manager, string settingsFile) { }
}

static class Test
{
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

sealed class FakeAppFunctionTable : IPluginAppFunctionTable
{
    private readonly Action _onDispose;
    public FakeAppFunctionTable(Action onDispose) => _onDispose = onDispose;
    public nint Pointer => (nint)0x1234;
    public int Size => 24_024;
    public uint Crc => 0xABCD;
    public void Dispose() => _onDispose();
}
