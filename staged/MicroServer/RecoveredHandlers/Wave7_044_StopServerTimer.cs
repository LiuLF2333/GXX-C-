namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Host effects required by TFrmMain.tmrStopTimer in source order.</summary>
public interface IStopServerTimerHost
{
    bool StartTimerEnabled { get; }
    void SetStopTimerEnabled(bool enabled);
    void SetControlMenuEnabled(bool enabled);
    void WriteLog(string? message, int level, bool withTime);

    bool HasStopWorker { get; }
    void FreeStopWorker();
    void ClearStopWorkerReference();

    bool ServerRunning { get; }
    void SetServerRunning(bool running);
    void AtomicClearInt850080();
    void ClearGlobalThreadRecords(int byteCount, byte value);
    void ClearInt858FF4();

    void SetStatusPanelText(int index, string text);
    ushort UpdateGatePort { get; }
    ushort UpdateServerPort { get; }

    void SetClientThreadTerminated(int index, int value);
    void Method00446F10(int milliseconds);

    bool HasCacheManager { get; }
    void Method733E80();
    void FreeCacheManager();
    void ClearCacheManagerReference();

    void RecreatePakManager();
    void RecreateWzlManager();
    void RecreateDataManager();

    void SetStartServerMenuEnabled(bool enabled);
    void SetStopServerMenuEnabled(bool enabled);
    void SetClearCacheMenuEnabled(bool enabled);
}

/// <summary>Behavioral slice for Delphi TFrmMain.tmrStopTimer.</summary>
public static class StopServerTimerPolicy
{
    public const string Separator = "---------------------------------------------------------------------------------------";
    public const int ThreadRecordBytes = 0x960;

    public static void OnTimer(IStopServerTimerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        // Delphi branches directly to the local-string cleanup/return when startup is active.
        if (host.StartTimerEnabled)
            return;

        host.SetStopTimerEnabled(false);
        host.SetControlMenuEnabled(false);
        host.WriteLog(null, 0, false);
        host.WriteLog(Separator, 0, false);
        host.WriteLog(null, 0, false);
        host.WriteLog("正在停止服务...", 0, true);

        if (host.HasStopWorker)
        {
            host.FreeStopWorker();
            host.ClearStopWorkerReference();
        }

        if (host.ServerRunning)
            host.SetServerRunning(false);

        host.AtomicClearInt850080();
        host.ClearGlobalThreadRecords(ThreadRecordBytes, 0);
        host.ClearInt858FF4();

        host.SetStatusPanelText(0, "停止服务");
        host.SetStatusPanelText(1, string.Format("网关:{0}  连接:0", host.UpdateGatePort));
        host.SetStatusPanelText(2, string.Format("更新:{0}  连接:0", host.UpdateServerPort));

        for (int index = 0; index < 4; index++)
        {
            host.SetClientThreadTerminated(index, 1);
            host.Method00446F10(10);
        }

        if (host.HasCacheManager)
        {
            host.Method733E80();
            host.FreeCacheManager();
            host.ClearCacheManagerReference();
        }

        // The machine code overwrites these roots without freeing their prior values.
        host.RecreatePakManager();
        host.RecreateWzlManager();
        host.RecreateDataManager();

        host.SetControlMenuEnabled(true);
        host.SetStartServerMenuEnabled(!host.ServerRunning);
        host.SetStopServerMenuEnabled(host.ServerRunning);
        host.SetClearCacheMenuEnabled(!host.ServerRunning);
        host.WriteLog("停止服务完成", 0, true);
    }
}
