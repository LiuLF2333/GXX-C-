using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var activeStart = new FakeHost { StartTimerEnabled = true };
StopServerTimerPolicy.OnTimer(activeStart);
Check(activeStart.Events.Count == 0, "startup-active branch returns without effects");

var host = new FakeHost { ServerRunning = true, HasStopWorker = true, HasCacheManager = true };
StopServerTimerPolicy.OnTimer(host);
Check(host.Events.SequenceEqual(new[]
{
    "stop-timer:false", "control:false", "log:<null>:0:False",
    "log:" + StopServerTimerPolicy.Separator + ":0:False", "log:<null>:0:False",
    "log:正在停止服务...:0:True", "free-worker", "clear-worker",
    "server-running:false", "atomic-clear", "fill:2400:0", "clear-count",
    "panel:0:停止服务", "panel:1:网关:8081  连接:0", "panel:2:更新:8001  连接:0",
    "terminate:0:1", "method:10", "terminate:1:1", "method:10",
    "terminate:2:1", "method:10", "terminate:3:1", "method:10",
    "cache-flush", "free-cache", "clear-cache", "new-pak", "new-wzl", "new-data",
    "control:true", "start-menu:true", "stop-menu:false", "clear-menu:true",
    "log:停止服务完成:0:True"
}), "normal stop path preserves exact effect order");

var fail = new FakeHost { HasStopWorker = true, ThrowAt = "free-worker" };
Expect<InvalidOperationException>(() => StopServerTimerPolicy.OnTimer(fail), "worker-free exceptions propagate");
Check(!fail.Events.Contains("clear-worker") && !fail.Events.Contains("server-running:false"),
    "free failure skips reference clear and later stop steps");

var cacheFailure = new FakeHost { HasCacheManager = true, ThrowAt = "free-cache" };
Expect<InvalidOperationException>(() => StopServerTimerPolicy.OnTimer(cacheFailure), "cache-free exceptions propagate");
Check(cacheFailure.Events.Contains("cache-flush") && cacheFailure.Events.Contains("free-cache") &&
      !cacheFailure.Events.Contains("clear-cache") && !cacheFailure.Events.Contains("new-pak"),
    "cache free failure prevents clear/recreate/menu completion");

Console.WriteLine("StopServerTimer checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeHost : IStopServerTimerHost
{
    public bool StartTimerEnabled { get; set; }
    public bool ServerRunning { get; set; }
    public bool HasStopWorker { get; set; }
    public bool HasCacheManager { get; set; }
    public string? ThrowAt { get; set; }
    public List<string> Events { get; } = [];
    public ushort UpdateGatePort => 8081;
    public ushort UpdateServerPort => 8001;
    private void Add(string value)
    {
        Events.Add(value);
        if (ThrowAt == value) throw new InvalidOperationException(value);
    }
    public void SetStopTimerEnabled(bool enabled) => Add($"stop-timer:{enabled.ToString().ToLowerInvariant()}");
    public void SetControlMenuEnabled(bool enabled) => Add($"control:{enabled.ToString().ToLowerInvariant()}");
    public void WriteLog(string? message, int level, bool withTime) => Add($"log:{message ?? "<null>"}:{level}:{withTime}");
    public void FreeStopWorker() => Add("free-worker");
    public void ClearStopWorkerReference() { Add("clear-worker"); HasStopWorker = false; }
    public void SetServerRunning(bool running) { Add($"server-running:{running.ToString().ToLowerInvariant()}"); ServerRunning = running; }
    public void AtomicClearInt850080() => Add("atomic-clear");
    public void ClearGlobalThreadRecords(int byteCount, byte value) => Add($"fill:{byteCount}:{value}");
    public void ClearInt858FF4() => Add("clear-count");
    public void SetStatusPanelText(int index, string text) => Add($"panel:{index}:{text}");
    public void SetClientThreadTerminated(int index, int value) => Add($"terminate:{index}:{value}");
    public void Method00446F10(int milliseconds) => Add($"method:{milliseconds}");
    public void Method733E80() => Add("cache-flush");
    public void FreeCacheManager() => Add("free-cache");
    public void ClearCacheManagerReference() { Add("clear-cache"); HasCacheManager = false; }
    public void RecreatePakManager() => Add("new-pak");
    public void RecreateWzlManager() => Add("new-wzl");
    public void RecreateDataManager() => Add("new-data");
    public void SetStartServerMenuEnabled(bool enabled) => Add($"start-menu:{enabled.ToString().ToLowerInvariant()}");
    public void SetStopServerMenuEnabled(bool enabled) => Add($"stop-menu:{enabled.ToString().ToLowerInvariant()}");
    public void SetClearCacheMenuEnabled(bool enabled) => Add($"clear-menu:{enabled.ToString().ToLowerInvariant()}");
}
