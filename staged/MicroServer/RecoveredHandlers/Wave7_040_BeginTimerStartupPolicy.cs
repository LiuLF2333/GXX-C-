namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Explicit boundary for TFrmMain.tmrBeginTimer's VCL/runtime operations.</summary>
public interface IBeginTimerStartupHost
{
    void SetBeginTimerEnabled(bool enabled);
    void SetRefreshInfoTimerEnabled(bool enabled);
    void SetControlMenuEnabled(bool enabled);
    void SetStartServerTimerEnabled(bool enabled);
    void WriteLog(string? text, int color, bool important);

    object? PasswordDialogManager { get; }
    void FreePasswordDialogManager(object manager);
    void ClearPasswordDialogManagerReference();
    bool ServerRunning { get; }
    void SetServerRunning(bool running);
    void AtomicClearGlobalCounter();
    void ClearGlobalRecord(byte value, int length);
    void SetGlobalActiveCounter(int value);
    ushort UpdateGatePort { get; }
    ushort UpdateServerPort { get; }
    void SetStatusPanelText(int index, string text);

    object? CacheFileManager { get; }
    void CallCacheFileManagerStop(object manager);
    void FreeCacheFileManager(object manager);
    void ClearCacheFileManagerReference();
    void RebuildResourceCache();
    void Method72B3D0();

    int ReadApplicationMainForm();
    object CreateCacheFileManager(bool enabled, int capacity);
    void BindCacheFileManager(object manager, object label, object pageControl);
    void BindCacheFileManagerCallback(object manager, nuint callbackCode, object callbackData);
    void StartCacheFileManager(object manager);
    object CacheFileNameLabel { get; }
    object CacheFilePageControl { get; }
    void StartServerService();
    object? SelfHandle { get; }
    void Method00423560(object handle, nuint codeAddress, nuint dataAddress, int length);
    int Method00421FC0();
    void SetPrivateAf8(int value);
}

/// <summary>Exact ordered behavior of the recovered Delphi tmrBeginTimer event.</summary>
public static class Wave7_040_BeginTimerStartupPolicy
{
    public const string Separator = "---------------------------------------------------------------------------------------";
    public const string StartingMessage = "正在启动服务...";
    public const string StoppedMessage = "停止服务";
    public const nuint ProtectedCodeAddress = 0x007EA0C4;
    public const nuint ProtectedDataAddress = 0x007EA0FC;

    public static void OnTimer(IBeginTimerStartupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetBeginTimerEnabled(false);
        host.SetRefreshInfoTimerEnabled(false);
        host.SetControlMenuEnabled(false);
        host.WriteLog(null, 0, false);
        host.WriteLog(Separator, 0, false);
        host.WriteLog(null, 0, false);
        host.WriteLog(StartingMessage, 0, true);

        object? oldDialogManager = host.PasswordDialogManager;
        if (oldDialogManager is not null)
        {
            host.FreePasswordDialogManager(oldDialogManager);
            host.ClearPasswordDialogManagerReference();
        }

        if (host.ServerRunning)
            host.SetServerRunning(false);

        host.AtomicClearGlobalCounter();
        host.ClearGlobalRecord(0, 0x960);
        host.SetGlobalActiveCounter(0);
        host.SetStatusPanelText(0, StoppedMessage);
        host.SetStatusPanelText(1, string.Format(System.Globalization.CultureInfo.InvariantCulture, "网关:{0}  连接:0", host.UpdateGatePort));
        host.SetStatusPanelText(2, string.Format(System.Globalization.CultureInfo.InvariantCulture, "更新:{0}  连接:0", host.UpdateServerPort));

        object? oldCacheManager = host.CacheFileManager;
        if (oldCacheManager is not null)
        {
            host.CallCacheFileManagerStop(oldCacheManager);
            host.FreeCacheFileManager(oldCacheManager);
            host.ClearCacheFileManagerReference();
        }

        // 007EC130 performs the resource cache rebuild; it precedes the separate no-arg call.
        host.RebuildResourceCache();
        host.Method72B3D0();

        if (host.ReadApplicationMainForm() > 0)
        {
            object manager = host.CreateCacheFileManager(true, 8);
            host.BindCacheFileManager(manager, host.CacheFileNameLabel, host.CacheFilePageControl);
            host.BindCacheFileManagerCallback(manager, 0x007EE620, host);
            host.StartCacheFileManager(manager);
        }

        host.SetStartServerTimerEnabled(true);

        // This getter is deliberately read again: the source tests its second result for equality to 0.
        if (host.ReadApplicationMainForm() == 0)
        {
            object? handle = host.SelfHandle;
            if (handle is not null)
                host.Method00423560(handle, ProtectedCodeAddress, ProtectedDataAddress, 0x30);
        }

        int result = host.Method00421FC0();
        host.SetPrivateAf8(result);
        host.SetRefreshInfoTimerEnabled(true);
    }
}
