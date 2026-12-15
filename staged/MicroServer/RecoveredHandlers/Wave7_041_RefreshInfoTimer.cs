namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Snapshot values read from the singleton context pool.</summary>
/// <summary>Host operations required by TFrmMain.tmrRefreshInfoTimer.</summary>
public interface IRefreshInfoTimerHost
{
    bool IsSystemInfoPageActive { get; }
    uint StartupTick { get; }
    uint GetTickCount();
    uint GetElapsedTick(uint previousTick, uint currentTick);
    int GetOnlineContextCount();
    int GetWorkThreadCount();
    int GetContextMaximumCount();
    int GetContextFreeCount();
    int GetIoDataUseCount();
    int GetIoDataFreeCount();
    int GetIoDataMaximumUseCount();
    int GetIoDataMaximumAllocatedBytes();
    int GetIoDataAllocatedBytes();
    int GetSendCount();
    long GetSendBytes();
    int GetReceiveCount();
    long GetReceiveBytes();
    long GetRealTimeSendBytes();
    long GetRealTimeReceiveBytes();
    int GatewayPort { get; }
    int UpdateServerPort { get; }
    int GatewayConnectionCount { get; }
    int QueueCount { get; }
    bool TryGetWorkingSetBytes(uint structureSize, out long workingSetBytes);
    string Format(string format, params object[] arguments);
    string FormatSize(long bytes);
    void SetWorkThreadCount(string text);
    void SetServerRunTime(string text);
    void SetApplicationMemorySize(string text);
    void SetSendCount(string text);
    void SetSendBytesSize(string text);
    void SetReceiveCount(string text);
    void SetReceiveBytesSize(string text);
    void SetContextUseCount(string text);
    void SetContextMaximumCount(string text);
    void SetContextFreeCount(string text);
    void SetIoDataUseCount(string text);
    void SetIoDataFreeCount(string text);
    void SetIoDataMaximumUseCount(string text);
    void SetIoDataMaximumMemorySize(string text);
    void SetIoDataMemorySize(string text);
    void SetStatusPanelText(int panelIndex, string text);
    void ClearRealTimeSendReceiveCounters();
}

/// <summary>
/// Behavior port of the two mutually exclusive branches of the recovered Delphi timer.
/// Every external read/write is explicit so source order and host failures remain visible.
/// </summary>
public static class RefreshInfoTimerPolicy
{
    public static void Tick(IRefreshInfoTimerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The online context count is formatted before inspecting the active page in Delphi.
        string onlineCount = host.GetOnlineContextCount().ToString(System.Globalization.CultureInfo.CurrentCulture);
        bool systemInfoPage = host.IsSystemInfoPageActive;

        if (systemInfoPage)
        {
            uint now = host.GetTickCount();
            uint elapsed = host.GetElapsedTick(host.StartupTick, now);
            int day = unchecked((int)(elapsed / 86_400_000u));
            uint remain = elapsed % 86_400_000u;
            int hour = unchecked((int)(remain / 3_600_000u));
            remain %= 3_600_000u;
            int minute = unchecked((int)(remain / 60_000u));
            remain %= 60_000u;
            int second = unchecked((int)(remain / 1_000u));

            string runtime = day > 0
                ? host.Format("%d天%d时%d分%d秒", day, hour, minute, second)
                : hour > 0
                    ? host.Format("%d时%d分%d秒", hour, minute, second)
                    : minute > 0
                        ? host.Format("%d分%d秒", minute, second)
                        : host.Format("%d秒", second);

            host.SetWorkThreadCount(host.GetWorkThreadCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            host.SetServerRunTime(runtime);

            const uint processMemoryCountersSize = 72;
            host.SetApplicationMemorySize(host.TryGetWorkingSetBytes(processMemoryCountersSize, out long workingSet)
                ? host.FormatSize(workingSet)
                : "-");

            host.SetSendCount(host.GetSendCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            long sendBytes = host.GetSendBytes();
            host.SetSendBytesSize(host.Format("%-10s(%d Bytes)", host.FormatSize(sendBytes), sendBytes));
            host.SetReceiveCount(host.GetReceiveCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            long receiveBytes = host.GetReceiveBytes();
            host.SetReceiveBytesSize(host.Format("%-10s(%d Bytes)", host.FormatSize(receiveBytes), receiveBytes));

            host.SetContextUseCount(onlineCount);
            host.SetContextMaximumCount(host.GetContextMaximumCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            host.SetContextFreeCount(host.GetContextFreeCount().ToString(System.Globalization.CultureInfo.CurrentCulture));

            host.SetIoDataUseCount(host.GetIoDataUseCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            host.SetIoDataFreeCount(host.GetIoDataFreeCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            host.SetIoDataMaximumUseCount(host.GetIoDataMaximumUseCount().ToString(System.Globalization.CultureInfo.CurrentCulture));
            host.SetIoDataMaximumMemorySize(host.FormatSize(host.GetIoDataMaximumAllocatedBytes()));
            host.SetIoDataMemorySize(host.FormatSize(host.GetIoDataAllocatedBytes()));
            return;
        }

        host.SetStatusPanelText(1, host.Format("网关:%d  连接:%d", host.GatewayPort, host.GatewayConnectionCount));
        host.SetStatusPanelText(2, host.Format("更新:%d  连接:%s", host.UpdateServerPort, onlineCount));
        host.SetStatusPanelText(3, "发送: " + host.FormatSize(host.GetRealTimeSendBytes()) + "/s");
        host.SetStatusPanelText(4, "接收: " + host.FormatSize(host.GetRealTimeReceiveBytes()) + "/s");
        host.SetStatusPanelText(5, "队列: " + host.QueueCount.ToString(System.Globalization.CultureInfo.CurrentCulture));
        host.ClearRealTimeSendReceiveCounters();
    }
}
