using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new FakeHost { IsSystemInfoPageActive = true, Elapsed = 90_061_234 };
RefreshInfoTimerPolicy.Tick(host);
Check(host.Events[0] == "online", "online count reads before page selection");
Check(host.ServerRunTime == "1天1时1分1秒", "runtime formatting chooses largest nonzero unit branch");
Check(host.WorkThreads == "9", "work thread count is shown directly");
Check(host.WorkingSetSize == "size:2048", "working set success is formatted");
Check(host.SendBytes == "size:10000/10000/", "Delphi width specifier is forwarded to host Format");
Check(host.ContextReadCount == 3, "context pool is reread for online, max and free counts");
Check(host.IoReadOrder.SequenceEqual(["use", "free", "maxuse", "maxmem", "mem"]), "IO data pool is reread in source order");
Check(!host.Cleared, "system-info branch does not clear real-time counters");

host = new FakeHost { IsSystemInfoPageActive = false };
RefreshInfoTimerPolicy.Tick(host);
Check(host.Events.SequenceEqual(["online", "panel1", "panel2", "sendrate", "panel3", "recvrate", "panel4", "panel5", "clear"]),
    "status branch preserves panel and clear order");
Check(host.Panels[1] == "网关:8080  连接:7" && host.Panels[2] == "更新:8000  连接:12", "ports/status counts populate first two panels");
Check(host.Panels[3] == "发送: size:33/s" && host.Panels[4] == "接收: size:44/s", "real-time byte counters populate rate panels");
Check(host.Cleared, "real-time counters clear after every panel update");

host = new FakeHost { IsSystemInfoPageActive = true, MemoryQuerySucceeds = false };
RefreshInfoTimerPolicy.Tick(host);
Check(host.WorkingSetSize == "-", "working-set query failure selects dash");

host = new FakeHost { IsSystemInfoPageActive = false, FailPanel = 3 };
try { RefreshInfoTimerPolicy.Tick(host); throw new Exception("panel setter exception should escape"); }
catch (InvalidOperationException ex) when (ex.Message == "panel failed") { }
Check(!host.Cleared, "panel failure skips real-time counter clear");

Console.WriteLine("Wave7 refresh-info timer checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IRefreshInfoTimerHost
{
    public bool IsSystemInfoPageActive { get; init; }
    public uint StartupTick => 10;
    public uint Elapsed { get; init; } = 1_234;
    public int FailPanel { get; init; }
    public bool MemoryQuerySucceeds { get; init; } = true;
    public List<string> Events { get; } = [];
    public Dictionary<int, string> Panels { get; } = [];
    public string ServerRunTime { get; private set; } = "";
    public string WorkThreads { get; private set; } = "";
    public string WorkingSetSize { get; private set; } = "";
    public string SendBytes { get; private set; } = "";
    public bool Cleared { get; private set; }
    public int ContextReadCount { get; private set; }
    public List<string> IoReadOrder { get; } = [];
    public string ServerAddressText => "";
    public string PasswordText => "";
    public string ResourcesDirectoryText => "";
    public string LogDataIpText => "";
    public string LogDataFilterFileText => "";
    public int GatewayPort => 8080;
    public int UpdateServerPort => 8000;
    public int GatewayConnectionCount => 7;
    public int QueueCount => 9;
    public uint GetTickCount() { Events.Add("tick"); return unchecked(StartupTick + Elapsed); }
    public uint GetElapsedTick(uint previousTick, uint currentTick) { Events.Add("elapsed"); return unchecked(currentTick - previousTick); }
    public int GetOnlineContextCount() { Events.Add("online"); ContextReadCount++; return 12; }
    public int GetWorkThreadCount() => 9;
    public int GetContextMaximumCount() { ContextReadCount++; return 100; }
    public int GetContextFreeCount() { ContextReadCount++; return 88; }
    public int GetIoDataUseCount() { IoReadOrder.Add("use"); return 2; }
    public int GetIoDataFreeCount() { IoReadOrder.Add("free"); return 6; }
    public int GetIoDataMaximumUseCount() { IoReadOrder.Add("maxuse"); return 5; }
    public int GetIoDataMaximumAllocatedBytes() { IoReadOrder.Add("maxmem"); return 2048; }
    public int GetIoDataAllocatedBytes() { IoReadOrder.Add("mem"); return 1024; }
    public int GetSendCount() => 3;
    public long GetSendBytes() => 10_000;
    public int GetReceiveCount() => 4;
    public long GetReceiveBytes() => -10;
    public long GetRealTimeSendBytes() { Events.Add("sendrate"); return 33; }
    public long GetRealTimeReceiveBytes() { Events.Add("recvrate"); return 44; }
    public bool TryGetWorkingSetBytes(uint structureSize, out long workingSetBytes)
    {
        if (structureSize != 72) throw new InvalidOperationException("process memory structure size is not 72 bytes");
        workingSetBytes = 2048;
        return MemoryQuerySucceeds;
    }
    public string Format(string format, params object[] arguments)
    {
        if (format == "%-10s(%d Bytes)") return $"{arguments[0]}/{arguments[1]}/";
        if (format == "网关:%d  连接:%d") return $"网关:{arguments[0]}  连接:{arguments[1]}";
        if (format == "更新:%d  连接:%s") return $"更新:{arguments[0]}  连接:{arguments[1]}";
        return format.Contains("天", StringComparison.Ordinal)
            ? $"{arguments[0]}天{arguments[1]}时{arguments[2]}分{arguments[3]}秒"
            : format.Contains("时", StringComparison.Ordinal)
                ? $"{arguments[0]}时{arguments[1]}分{arguments[2]}秒"
                : format.Contains("分", StringComparison.Ordinal)
                    ? $"{arguments[0]}分{arguments[1]}秒"
                    : $"{arguments[0]}秒";
    }
    public string FormatSize(long bytes) => $"size:{bytes}";
    public void SetWorkThreadCount(string text) => WorkThreads = text;
    public void SetServerRunTime(string text) => ServerRunTime = text;
    public void SetApplicationMemorySize(string text) => WorkingSetSize = text;
    public void SetSendCount(string text) { }
    public void SetSendBytesSize(string text) => SendBytes = text;
    public void SetReceiveCount(string text) { }
    public void SetReceiveBytesSize(string text) { }
    public void SetContextUseCount(string text) { }
    public void SetContextMaximumCount(string text) { }
    public void SetContextFreeCount(string text) { }
    public void SetIoDataUseCount(string text) { }
    public void SetIoDataFreeCount(string text) { }
    public void SetIoDataMaximumUseCount(string text) { }
    public void SetIoDataMaximumMemorySize(string text) { }
    public void SetIoDataMemorySize(string text) { }
    public void SetStatusPanelText(int panelIndex, string text)
    {
        Events.Add($"panel{panelIndex}");
        if (FailPanel == panelIndex) throw new InvalidOperationException("panel failed");
        Panels[panelIndex] = text;
    }
    public void ClearRealTimeSendReceiveCounters() { Events.Add("clear"); Cleared = true; }
}
