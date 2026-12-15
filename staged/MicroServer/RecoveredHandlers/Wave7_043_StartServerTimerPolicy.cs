namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

public enum StartServerResourceKind
{
    Pak = 0,
    Wzl = 1,
    Other = 2
}

public interface IStartServerResourceList
{
    void Add(string name);
    void Clear();
}

public interface IStartServerClientSlot
{
    uint Terminated { get; set; }
    byte Started { get; }
}

public interface IStartServerGatewaySingleton
{
    void SetEvent(string callbackName, object callbackData);
    void SetIndexedEvent(int slot, string callbackName, object callbackData);
    void SetPort(ushort port);
    bool SetActive(bool active);
}

/// <summary>
/// Required host binding for the recovered VCL/IOCP operations in
/// TFrmMain.tmrStartServerTimer. The host must make each operation observable and
/// preserve its native exception behavior; no operation is silently skipped.
/// </summary>
public interface IStartServerTimerHost
{
    object Self { get; }
    object? CacheManager { get; set; }
    void FreeCachedObjects(object cacheManager);
    void FreeObject(object value);

    IStartServerResourceList CreatePakManager();
    IStartServerResourceList CreateWzlManager();
    IStartServerResourceList CreateDataManager();
    IStartServerResourceList PakManager { get; set; }
    IStartServerResourceList WzlManager { get; set; }
    IStartServerResourceList DataManager { get; set; }

    int ApplicationResourceNameCount { get; }
    string GetApplicationResourceName(int index);
    byte GetApplicationResourceKind(int index);

    void RegisterMainServerCallback(string callbackName, object callbackData);
    bool SetMainServerActive(bool active);
    void NotifyMainServerState(int state);
    bool MainServerRunning { get; }
    void Log(string message, int level, bool withTime);
    void RaiseStartupFailure();

    object? GatewaySingleton { get; set; }
    IStartServerGatewaySingleton? GetOrCreateGatewaySingleton();
    void SetGatewayPort(ushort port);
    bool SetGatewayActive(bool active);

    ushort UpdateServerPort { get; }
    ushort UpdateGatePort { get; }
    void ClearGlobalRegistrationBuffer(int byteCount);
    int RegisteredClientCount { get; set; }
    void SetStatusPanelText(int panelIndex, string text);
    IReadOnlyList<IStartServerClientSlot?> ClientSlots { get; }
    void StopClient(IStartServerClientSlot slot);

    void SetControlMenuEnabled(bool enabled);
    void SetStartMenuEnabled(bool enabled);
    void SetStopMenuEnabled(bool enabled);
    void SetClearCacheMenuEnabled(bool enabled);
    void SetStartTimerEnabled(bool enabled);
}

/// <summary>Exact source-order projection of the Delphi server start timer callback.</summary>
public static class StartServerTimerPolicy
{
    public static void OnTick(IStartServerTimerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        object? oldCacheManager = host.CacheManager;
        if (oldCacheManager is not null)
        {
            host.FreeCachedObjects(oldCacheManager);
            host.FreeObject(oldCacheManager);
            host.CacheManager = null;
        }

        IStartServerResourceList pak = host.CreatePakManager();
        host.PakManager = pak;
        IStartServerResourceList wzl = host.CreateWzlManager();
        host.WzlManager = wzl;
        IStartServerResourceList data = host.CreateDataManager();
        host.DataManager = data;

        int remaining = unchecked(host.ApplicationResourceNameCount - 1);
        int index = 0;
        while (index <= remaining)
        {
            string name = host.GetApplicationResourceName(index);
            string copiedName = name[..name.Length];
            byte kind = host.GetApplicationResourceKind(index);
            if (kind == (byte)StartServerResourceKind.Pak)
                pak.Add(copiedName);
            else if (kind == (byte)StartServerResourceKind.Wzl)
                wzl.Add(copiedName);
            else
                data.Add(copiedName);

            index = unchecked(index + 1);
            remaining = unchecked(remaining - 1);
        }

        pak.Clear();
        wzl.Clear();
        data.Clear();

        host.RegisterMainServerCallback("Method_7EE620", host.Self);
        host.SetMainServerActive(false);
        host.NotifyMainServerState(0);
        host.RegisterMainServerCallback("Method_7F00A0", host.Self);

        if (!host.SetMainServerActive(true))
        {
            host.Log($"微端更新服务端口[{host.UpdateServerPort}]侦听失败", 0, true);
            host.RaiseStartupFailure();
        }

        host.RegisteredClientCount = 0;
        object? previousGateway = host.GatewaySingleton;
        if (previousGateway is not null)
        {
            host.FreeObject(previousGateway);
            host.GatewaySingleton = null;
        }

        IStartServerGatewaySingleton? gateway = host.GetOrCreateGatewaySingleton();
        host.GatewaySingleton = gateway;
        if (gateway is null)
        {
            host.Log("微端网关连接服务未启动: 网关单例建立失败", 0, true);
        }
        else
        {
            gateway.SetEvent("Method_7F01A0", host.Self);
            gateway.SetIndexedEvent(2, "Method_7F02B0", host.Self);
            gateway.SetEvent("Method_7F0430", host.Self);
            gateway.SetIndexedEvent(3, "Method_7F03D0", host.Self);
            gateway.SetIndexedEvent(0, "Method_7F0450", host.Self);
            gateway.SetPort(host.UpdateGatePort);
            if (!gateway.SetActive(true))
            {
                host.Log($"微端网关连接服务端口[{host.UpdateGatePort}]侦听失败", 0, true);
                host.RaiseStartupFailure();
            }
        }

        host.ClearGlobalRegistrationBuffer(0x960);
        host.RegisteredClientCount = 0;
        host.SetStatusPanelText(0, "启动服务");
        host.SetStatusPanelText(1, $"网关:{host.UpdateGatePort}  连接:0");
        host.SetStatusPanelText(2, $"更新:{host.UpdateServerPort}  连接:0");

        for (int slotIndex = 0; slotIndex <= 3; slotIndex++)
        {
            IStartServerClientSlot? slot = slotIndex < host.ClientSlots.Count
                ? host.ClientSlots[slotIndex]
                : null;
            if (slot is null)
                throw new NullReferenceException("Delphi F0B00 client slot is nil.");
            slot.Terminated = 0;
            if (slot.Started != 0)
                host.StopClient(slot);
        }

        host.SetControlMenuEnabled(true);
        host.SetStartMenuEnabled(!host.MainServerRunning);
        host.SetStopMenuEnabled(host.MainServerRunning);
        host.SetClearCacheMenuEnabled(!host.MainServerRunning);
        host.Log("启动服务完成", 0, true);
        host.SetStartTimerEnabled(false);
    }
}
