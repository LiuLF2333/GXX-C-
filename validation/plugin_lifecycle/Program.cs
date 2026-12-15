using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}



string directory = Path.Combine(Path.GetTempPath(), $"m2-plugin-lifecycle-{Guid.NewGuid():N}");
Directory.CreateDirectory(directory);
File.WriteAllBytes(Path.Combine(directory, "managed-test-plugin.dll"), [0]);
try
{
    // Managed plug-ins never cross the Delphi ABI boundary.  Exercise the
    // supported managed registration path on every architecture.
    var managedEvents = new List<string>();
    using (var managedManager = new PluginManager(new FakeRuntime(directory, managedEvents)))
    {
        var managed = new ManagedFixture(managedEvents);
        Plugin managedPlugin = managedManager.AddManagedPlugin(managed);
        Check(managedPlugin.IsInitialized && managedPlugin.FileName == "managed.fixture",
            "managed plugin registers without an ABI table");
        managedManager.HookEngineStartComplete();
        Check(managedEvents.SequenceEqual(["start-hook"]), "managed hook dispatches directly");
        managedManager.Dispose();
        Check(managed.DisposeCount == 1 && managedPlugin.HookEngineStartComplete is null &&
              managedManager.Count == 0, "managed plugin disposal clears hooks and runs once");
        managedManager.Dispose();
        Check(managed.DisposeCount == 1, "managed plugin disposal is idempotent");
    }

    // The Delphi M2 table is Win32-only. Verify that ABI-shaped table creation
    // fails closed on this process and that no library is loaded.
    var architectureEvents = new List<string>();
    var architectureLibrary = new FakeNativeLibrary(architectureEvents);
    using (var architectureManager = new PluginManager(new FakeRuntime(directory, architectureEvents), architectureLibrary))
    {
        architectureManager.LoadPluginList();
        if (IntPtr.Size != M2PluginAbi.NativePointerSize)
        {
            Check(architectureManager.Count == 0 && architectureEvents.SequenceEqual(["log"]),
                "file-backed M2 plugins are rejected before loading on unsupported architecture");
            Check(architectureLibrary.LoadCount == 0, "unsupported process never loads a Delphi module");
        }
    }

    if (IntPtr.Size == M2PluginAbi.NativePointerSize)
    {
        var nativeEvents = new List<string>();
        var nativeLibrary = new FakeNativeLibrary(nativeEvents);
        var nativeRuntime = new FakeRuntime(directory, nativeEvents);
        using (var nativeManager = new PluginManager(nativeRuntime, nativeLibrary))
        {
            nativeManager.LoadPluginList();
            Check(nativeManager.Count == 1, "Win32 native plugin initializes and attaches");
            Plugin nativePlugin = nativeManager.Items.Single();
            Check(nativePlugin.Description == "Managed test plugin" && nativePlugin.IsInitialized,
                "native Init description and initialized state");
            Check(nativeLibrary.InitArguments == (nativeRuntime.TablePointer, 0xA1B2C3D4u, 0),
                "native Init receives the host AppFunc table pointer, CRC, and flags");
            nativeManager.HookEngineStartComplete();
            Check(nativeEvents.SequenceEqual(["load", "init", "start-hook"]), "native export thunk dispatch");
            nativeManager.Clear();
            Check(nativeEvents.SequenceEqual(["load", "init", "start-hook", "uninit", "free", "table-dispose", "menus-remove"]),
                "native UnInit runs before module/table release");
        }
    }

    Console.WriteLine("M2 plugin lifecycle checks passed: managed registration, native ABI architecture guard, hook dispatch, and disposal ordering.");
}
finally
{
    Directory.Delete(directory, recursive: true);
}

sealed class FakeRuntime(string directory, List<string> events) : IPluginRuntime, IPluginMenuRuntime
{
    private FakeAppFunctionTable? _table;
    public string PluginDirectory { get; } = directory;
    public Encoding LegacyEncoding { get; } = Encoding.ASCII;
    public int LastFeatureFlag { get; private set; }
    public nint TablePointer => _table?.Pointer ?? 0;

    public bool CreateAppFunctionTable(Plugin plugin, int featureFlag, out IPluginAppFunctionTable? table, out string error)
    {
        LastFeatureFlag = featureFlag;
        if (IntPtr.Size != M2PluginAbi.NativePointerSize)
        {
            table = null;
            error = "M2 AppFunc uses the Win32 Delphi ABI.";
            return false;
        }
        _table = new FakeAppFunctionTable(events);
        table = _table;
        error = string.Empty;
        return true;
    }

    public void LoadEmbeddedInternalPlugins(PluginManager manager, string settingsFile)
    {
        File.WriteAllText(Path.Combine(PluginDirectory, "PlugList.txt"), "managed-test-plugin.dll");
    }

    public void Log(string message, bool showDialog = true) => events.Add("log");
    public void RemovePluginMenus(Plugin plugin) => events.Add("menus-remove");
}

sealed class ManagedFixture(List<string> events) : IManagedPlugin
{
    public string Name => "managed.fixture";
    public string Description => "managed fixture";
    public PluginHookSet Hooks => new() { HookEngineStartComplete = () => events.Add("start-hook") };
    public int DisposeCount { get; private set; }
    public void Dispose()
    {
        DisposeCount++;
        events.Add("managed-dispose");
    }
}

sealed class FakeAppFunctionTable(List<string> events) : IPluginAppFunctionTable
{
    private bool _disposed;
    public nint Pointer { get; } = Marshal.AllocHGlobal(64);
    public int Size => 64;
    public uint Crc => 0xA1B2C3D4;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Marshal.FreeHGlobal(Pointer);
        events.Add("table-dispose");
    }
}

sealed class FakeNativeLibrary : IPluginNativeLibrary
{
    private readonly List<string> _events;
    private readonly List<Delegate> _roots = new();
    private readonly nint _module = 0x5678;
    private readonly PluginAbi.Init _init;
    private readonly PluginAbi.EngineSignal _start;
    private readonly PluginAbi.UnInit _uninit;
    public int InitResult { get; init; } = 1;
    public int LoadCount { get; private set; }
    public (nint Pointer, uint Crc, int ExtParam) InitArguments { get; private set; }

    public FakeNativeLibrary(List<string> events)
    {
        _events = events;
        _init = Init;
        _start = () => _events.Add("start-hook");
        _uninit = () => _events.Add("uninit");
        _roots.Add(_init); _roots.Add(_start); _roots.Add(_uninit);
    }

    public nint Load(string path) { LoadCount++; _events.Add("load"); return _module; }

    public bool TryGetExport(nint module, string name, out nint address)
    {
        if (module == _module)
        {
            if (name == "Init") { address = Marshal.GetFunctionPointerForDelegate(_init); return true; }
            if (name == "UnInit") { address = Marshal.GetFunctionPointerForDelegate(_uninit); return true; }
            if (name == "HookEngineStartComplete") { address = Marshal.GetFunctionPointerForDelegate(_start); return true; }
        }
        address = 0;
        return false;
    }

    public void Free(nint module)
    {
        TestAssert.Check(module == _module, "free receives the module returned by load");
        _events.Add("free");
    }

    private int Init(nint appFunc, uint crc, int extParam, nint description, ref uint descriptionLength)
    {
        InitArguments = (appFunc, crc, extParam);
        _events.Add("init");
        if (InitResult == 0) return 0;
        byte[] bytes = Encoding.ASCII.GetBytes("Managed test plugin\0");
        int count = Math.Min(bytes.Length, checked((int)descriptionLength));
        Marshal.Copy(bytes, 0, description, count);
        descriptionLength = (uint)count;
        return 1;
    }
}

static class TestAssert
{
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}



