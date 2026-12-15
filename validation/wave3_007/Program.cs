using GameOfGeeM2.CSharp.ClientHge.PlugIn;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var runtime = new FakeRuntime();
var pluginNames = new List<string>
{
    "   ", "; ignored.dll", "missing.dll", "empty.dll", "badload.dll",
    "noinit.dll", "wrongsize.dll", "valid.dll", "noshutdown.dll"
};
var host = new FakeHost(runtime, pluginNames);
using var manager = new TPlugInManage(host);
manager.LoadPlugIn();

Check(manager.PlugList.Count == 2, "only initialized plug-ins registered");
Check(manager.PlugList[0].FileName.EndsWith(Path.Combine("PlugIn", "valid.dll"), StringComparison.Ordinal), "configured order retained");
Check(manager.PlugList[0].MD5 == "MD5-valid.dll" && manager.PlugList[0].ImageBytes.Span.SequenceEqual(new byte[] { 1, 2, 3 }), "file hash and retained image bytes");
Check(runtime.InitializedApis.All(item => item == (host.Api.Pointer, host.Api.Size)), "exact API pointer and size passed to CInit");
Check(runtime.DebugMessages.Any(message => message.StartsWith("[Exception] LoadPlugIn 1 ", StringComparison.Ordinal)), "empty-file error code");
Check(runtime.DebugMessages.Any(message => message.StartsWith("[Exception] LoadPlugIn 2 ", StringComparison.Ordinal)), "load-library error code");
Check(runtime.DebugMessages.Any(message => message.StartsWith("[Exception] LoadPlugIn 3 ", StringComparison.Ordinal)), "missing-CInit error code");
Check(runtime.DebugMessages.Any(message => message.Contains("LoadPlugIn 4 ", StringComparison.Ordinal) && message.Contains("PLUGAPISIZE:4095", StringComparison.Ordinal) && message.Contains("SizeOf(TClientAPI):4096", StringComparison.Ordinal)), "API-size mismatch error code");
Check(runtime.Modules["wrongsize.dll"].Disposed && runtime.Modules["noinit.dll"].Disposed, "failed modules released");
Check(runtime.Modules["wrongsize.dll"].UninitializeCalls == 0, "size mismatch does not call CUnInit");

manager.LoadPlugIn();
Check(manager.PlugList.Count == 4, "repeat loads append duplicates as source does");
Check(runtime.Modules["valid.dll"].InitializeCalls == 2, "duplicate configured loading invokes CInit again");

manager.UnLoadPlugIn();
Check(manager.PlugList.Count == 0, "unload clears registration list");
Check(runtime.Modules["valid.dll"].UninitializeCalls == 2, "optional CUnInit runs for each successful load");
Check(runtime.Modules["noshutdown.dll"].UninitializeCalls == 0, "CUnInit export remains optional");
Check(runtime.Modules["valid.dll"].Disposed && runtime.Modules["noshutdown.dll"].Disposed, "successful modules released");
var uninitOrder = runtime.Events.Where(value => value.StartsWith("uninit:", StringComparison.Ordinal)).ToArray();
Check(uninitOrder.SequenceEqual(["uninit:valid.dll", "uninit:valid.dll"]), "unload invokes available CUnInit exports in registration order");
manager.UnLoadPlugIn();
Check(runtime.Modules["valid.dll"].UninitializeCalls == 2, "second unload is empty");

var disposeRuntime = new FakeRuntime();
var disposeHost = new FakeHost(disposeRuntime, ["valid.dll"]);
var disposeManager = new TPlugInManage(disposeHost);
disposeManager.LoadPlugIn();
disposeManager.Dispose();
Check(disposeRuntime.Modules["valid.dll"].UninitializeCalls == 1 && disposeManager.PlugList.Count == 0, "Dispose unloads first");
var disposedThrows = false;
try { disposeManager.LoadPlugIn(); }
catch (ObjectDisposedException) { disposedThrows = true; }
Check(disposedThrows, "disposed manager rejects calls");

Console.WriteLine("PlugEngine lifecycle checks passed.");

sealed class FakeHost(IClientPluginRuntime runtime, IList<string> names) : IClientPluginHost
{
    public string SelfFilePath => "C:\\client";
    public IList<string> PlugNameList => names;
    public ClientPluginApiBlock Api { get; } = new(new IntPtr(0x1234), 4096);
    public ClientPluginApiBlock ClientApi => Api;
    public IClientPluginRuntime Runtime => runtime;
}

sealed class FakeRuntime : IClientPluginRuntime
{
    private static readonly HashSet<string> Existing = ["empty.dll", "badload.dll", "noinit.dll", "wrongsize.dll", "valid.dll", "noshutdown.dll"];
    public Dictionary<string, FakeModule> Modules { get; } = [];
    public List<(IntPtr Pointer, int Size)> InitializedApis { get; } = [];
    public List<string> DebugMessages { get; } = [];
    public List<string> Events { get; } = [];
    public bool FileExists(string path) => Existing.Contains(Path.GetFileName(path));
    public byte[] ReadAllBytes(string path) => Path.GetFileName(path) == "empty.dll" ? [] : [1, 2, 3];
    public IClientPluginModule? LoadLibrary(string path)
    {
        var name = Path.GetFileName(path);
        if (name == "badload.dll") return null;
        if (!Modules.TryGetValue(name, out var module)) Modules[name] = module = new FakeModule(name, this);
        return module;
    }
    public string RivestFile(string path) => "MD5-" + Path.GetFileName(path);
    public void DebugOutStr(string message) => DebugMessages.Add(message);
}

sealed class FakeModule(string name, FakeRuntime runtime) : IClientPluginModule
{
    public bool Disposed { get; private set; }
    public int InitializeCalls { get; private set; }
    public int UninitializeCalls { get; private set; }
    public TPlugInit? GetInitialize() => name == "noinit.dll" ? null : Initialize;
    public TPlugUnInit? GetUninitialize() => name == "noshutdown.dll" ? null : Uninitialize;
    private int Initialize(IntPtr pointer, int size)
    {
        InitializeCalls++;
        runtime.InitializedApis.Add((pointer, size));
        return name == "wrongsize.dll" ? size - 1 : size;
    }
    private void Uninitialize()
    {
        UninitializeCalls++;
        runtime.Events.Add("uninit:" + name);
    }
    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        runtime.Events.Add("dispose:" + name);
    }
}
