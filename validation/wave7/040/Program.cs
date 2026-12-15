using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new FakeHost { DialogManager = new object(), CacheManager = new object(), ServerIsRunning = true };
Wave7_040_BeginTimerStartupPolicy.OnTimer(host);
Sequence(
[
    "begin:false", "refresh:false", "menu:false", "log:<nil>:0:False",
    $"log:{Wave7_040_BeginTimerStartupPolicy.Separator}:0:False", "log:<nil>:0:False",
    $"log:{Wave7_040_BeginTimerStartupPolicy.StartingMessage}:0:True",
    "free-dialog", "clear-dialog", "server-running:false", "atomic-clear", "record-clear:0:2400",
    "active-count:0", "panel:0:停止服务", "panel:1:网关:8080  连接:0", "panel:2:更新:8000  连接:0",
    "cache-stop", "free-cache", "cache-clear", "rebuild-resource-cache", "method-72b3d0",
    "main-form:1", "cache-create:True:8", "cache-bind-controls", "cache-bind-callback:8316448", "cache-start",
    "start-timer:true", "main-form:0", "handle", "protected:0x7EA0C4:0x7EA0FC:48", "method-421fc0",
    "af8:123", "refresh:true"
], host.Events, "complete ordered startup sequence");
Check(host.MainFormReads == 2, "Application.MainForm is read independently twice");

var positiveAgain = new FakeHost { MainFormValues = new Queue<int>([1, 1]) };
Wave7_040_BeginTimerStartupPolicy.OnTimer(positiveAgain);
Check(positiveAgain.Events.Contains("cache-create:True:8"), "positive first MainForm creates cache manager");
Check(!positiveAgain.Events.Any(e => e.StartsWith("protected:", StringComparison.Ordinal)), "nonzero second MainForm skips protected call");

var zeroFirst = new FakeHost { MainFormValues = new Queue<int>([0, 0]), Handle = null };
Wave7_040_BeginTimerStartupPolicy.OnTimer(zeroFirst);
Check(!zeroFirst.Events.Any(e => e.StartsWith("cache-create:", StringComparison.Ordinal)), "zero first MainForm skips cache manager");
Check(!zeroFirst.Events.Any(e => e.StartsWith("protected:", StringComparison.Ordinal)), "nil handle skips protected call");

var failure = new FakeHost { CacheManager = new object(), ThrowAt = "free-cache" };
try { Wave7_040_BeginTimerStartupPolicy.OnTimer(failure); throw new Exception("expected callback failure"); }
catch (InvalidOperationException ex) when (ex.Message == "free-cache") { }
Check(!failure.Events.Contains("cache-clear"), "cache manager field clears only after free succeeds");
Check(!failure.Events.Contains("start-timer:true"), "exception prevents later startup operations");

Console.WriteLine("Wave7 tmrBeginTimer checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    string[] a = actual.ToArray();
    if (!expected.SequenceEqual(a))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", a)}]");
}

sealed class FakeHost : IBeginTimerStartupHost
{
    public List<string> Events { get; } = [];
    public object? DialogManager { get; set; }
    public object? CacheManager { get; set; }
    public bool ServerIsRunning { get; set; }
    public string? ThrowAt { get; set; }
    public Queue<int> MainFormValues { get; set; } = new([1, 0]);
    public object? Handle { get; set; } = new object();
    public int MainFormReads { get; private set; }
    public object? PasswordDialogManager => DialogManager;
    public bool ServerRunning => ServerIsRunning;
    public object? CacheFileManager => CacheManager;
    public ushort UpdateGatePort => 8080;
    public ushort UpdateServerPort => 8000;
    public object CacheFileNameLabel { get; } = new();
    public object CacheFilePageControl { get; } = new();
    public object? SelfHandle { get { Events.Add("handle"); return Handle; } }
    private void Event(string value)
    {
        Events.Add(value);
        if (ThrowAt == value) throw new InvalidOperationException(value);
    }
    public void SetBeginTimerEnabled(bool enabled) => Event($"begin:{enabled.ToString().ToLowerInvariant()}");
    public void SetRefreshInfoTimerEnabled(bool enabled) => Event($"refresh:{enabled.ToString().ToLowerInvariant()}");
    public void SetControlMenuEnabled(bool enabled) => Event($"menu:{enabled.ToString().ToLowerInvariant()}");
    public void SetStartServerTimerEnabled(bool enabled) => Event($"start-timer:{enabled.ToString().ToLowerInvariant()}");
    public void WriteLog(string? text, int color, bool important) => Event($"log:{text ?? "<nil>"}:{color}:{important}");
    public void FreePasswordDialogManager(object manager) => Event("free-dialog");
    public void ClearPasswordDialogManagerReference() { Event("clear-dialog"); DialogManager = null; }
    public void SetServerRunning(bool running) { Event($"server-running:{running.ToString().ToLowerInvariant()}"); ServerIsRunning = running; }
    public void AtomicClearGlobalCounter() => Event("atomic-clear");
    public void ClearGlobalRecord(byte value, int length) => Event($"record-clear:{value}:{length}");
    public void SetGlobalActiveCounter(int value) => Event($"active-count:{value}");
    public void SetStatusPanelText(int index, string text) => Event($"panel:{index}:{text}");
    public void CallCacheFileManagerStop(object manager) => Event("cache-stop");
    public void FreeCacheFileManager(object manager) => Event("free-cache");
    public void ClearCacheFileManagerReference() { Event("cache-clear"); CacheManager = null; }
    public void RebuildResourceCache() => Event("rebuild-resource-cache");
    public void Method72B3D0() => Event("method-72b3d0");
    public int ReadApplicationMainForm()
    {
        MainFormReads++;
        int value = MainFormValues.Dequeue();
        Events.Add($"main-form:{value}");
        return value;
    }
    public object CreateCacheFileManager(bool enabled, int capacity)
    {
        Event($"cache-create:{enabled}:{capacity}");
        CacheManager = new object();
        return CacheManager;
    }
    public void BindCacheFileManager(object manager, object label, object pageControl) => Event("cache-bind-controls");
    public void BindCacheFileManagerCallback(object manager, nuint callbackCode, object callbackData) => Event($"cache-bind-callback:{callbackCode}");
    public void StartCacheFileManager(object manager) => Event("cache-start");
    public void StartServerService() => Event("start-server-service");
    public void Method00423560(object handle, nuint codeAddress, nuint dataAddress, int length) =>
        Event($"protected:0x{codeAddress:X}:0x{dataAddress:X}:{length}");
    public int Method00421FC0() { Event("method-421fc0"); return 123; }
    public void SetPrivateAf8(int value) => Event($"af8:{value}");
}
