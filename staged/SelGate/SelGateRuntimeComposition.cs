using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Host callbacks which are owned by the application rather than by the SelGate
/// transport.  Keeping these callbacks explicit prevents the port from inventing
/// process-message, GameCenter IPC, or dialog behavior when it is embedded in a
/// different executable.
/// </summary>
public sealed class SelGateRuntimeHooks
{
    public Action<string>? InitializeLoggingDirectory { get; init; }
    public Action? InitializeGlobalLogLock { get; init; }
    public Action? DeleteGlobalLogLock { get; init; }
    public Action<IntPtr>? SetMainWindowHandle { get; init; }
    public Action<int>? SetGameCenterHandle { get; init; }
    public Func<int, int, int>? GetCommandLineInteger { get; init; }
    public Func<int, string>? GetCommandLineString { get; init; }
    public Action<bool>? SetNetworkCompatibilityMode { get; init; }
    public Action? InitializeMessageProcessor { get; init; }
    public Action? DestroyMessageProcessor { get; init; }
    public Action<bool>? SetMessageProcessorEnabled { get; init; }
    public Action<IntPtr>? CreateConfigAndLog { get; init; }
    public Action? DestroyConfigAndLog { get; init; }
    public Action<int, string>? SendGameCenterMessage { get; init; }
    public Action? LoadBlockedIpList { get; init; }
    public Action? LoadBlockedIpAreaList { get; init; }
    public Action? SaveBlockedIpList { get; init; }
    public Action? SaveBlockedIpAreaList { get; init; }
    public Action? ClearIpConnectionCounters { get; init; }
    public Action<IWin32Window>? ShowGeneralOptions { get; init; }
    public Action<IWin32Window>? ShowPacketRules { get; init; }
    public Action<TUserObj>? KickUser { get; init; }
}

/// <summary>
/// Concrete composition root for the staged SelGate main form.  It supplies the
/// already-portable config, logging and IOCP managers while leaving executable
/// specific services behind <see cref="SelGateRuntimeHooks"/>.
/// </summary>
public sealed class SelGateRuntimeComposition : ISelGateRuntime, IDisposable
{
    private readonly ConcurrentDictionary<int, ISelGateSession> _sessions = new();
    private readonly Func<ISelGateSession> _sessionFactory;
    private readonly Func<ManagedSelGateServerComposition>? _transportFactory;
    private readonly SelGateRuntimeHooks _hooks;
    private ManagedSelGateServerComposition? _transport;
    private bool _disposed;
    private bool _networkCompatibility;

    public SelGateRuntimeComposition(
        ISelGateConfig config,
        ISelGateLog log,
        Func<ISelGateSession> sessionFactory,
        SelGateRuntimeHooks? hooks = null,
        ManagedSelGateServerComposition? transport = null,
        Func<ManagedSelGateServerComposition>? transportFactory = null)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        Log = log ?? throw new ArgumentNullException(nameof(log));
        _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));
        _transportFactory = transportFactory;
        _hooks = hooks ?? new SelGateRuntimeHooks();
        _transport = transport;
        FormHandleMessageId = SelGateMiscConstants.SG_FORMHANDLE;
        StartNowMessageId = SelGateMiscConstants.SG_STARTNOW;
        StartedMessageId = SelGateMiscConstants.SG_STARTOK;
        StartNowText = Protocol._STR_NOW_START;
        StartedText = Protocol._STR_STARTED;
    }

    public ISelGateConfig Config { get; }
    public ISelGateLog Log { get; }
    public ISelGateServerStack? ServerStack => _transport?.ServerStack;
    public ISelGateGameServerManager? GameServerManager => _transport?.GameServerManager;
    public ISelGateRunServerManager? RunServerManager => _transport?.RunServerManager;
    public bool ServiceStarted { get; set; }
    public bool CanClose { get; set; }
    public bool LoginDataLogging { get; set; }
    public uint TickCount => unchecked((uint)Environment.TickCount);
    public int FormHandleMessageId { get; set; }
    public int StartNowMessageId { get; set; }
    public int StartedMessageId { get; set; }
    public string StartNowText { get; set; } = "正在启动...";
    public string StartedText { get; set; } = "启动成功";
    public event Action<bool>? EmbeddedModeChanged;

    public void SetEmbeddedMode(bool embedded) => EmbeddedModeChanged?.Invoke(embedded);

    public void InitializeLoggingDirectory(string folderName) => _hooks.InitializeLoggingDirectory?.Invoke(folderName);
    public void InitializeGlobalLogLock() => _hooks.InitializeGlobalLogLock?.Invoke();
    public void DeleteGlobalLogLock() => _hooks.DeleteGlobalLogLock?.Invoke();
    public void SetMainWindowHandle(IntPtr hwnd) => _hooks.SetMainWindowHandle?.Invoke(hwnd);
    public void SetGameCenterHandle(int hwnd) => _hooks.SetGameCenterHandle?.Invoke(hwnd);
    public int GetCommandLineInteger(int oneBasedIndex, int defaultValue) => _hooks.GetCommandLineInteger?.Invoke(oneBasedIndex, defaultValue) ?? defaultValue;
    public string GetCommandLineString(int oneBasedIndex) => _hooks.GetCommandLineString?.Invoke(oneBasedIndex) ?? string.Empty;
    public void SetNetworkCompatibilityMode(bool enabled) { _networkCompatibility = enabled; _hooks.SetNetworkCompatibilityMode?.Invoke(enabled); }
    public bool NetworkCompatibilityMode => _networkCompatibility;
    public void InitializeMessageProcessor() => _hooks.InitializeMessageProcessor?.Invoke();
    public void DestroyMessageProcessor() => _hooks.DestroyMessageProcessor?.Invoke();
    public void SetMessageProcessorEnabled(bool enabled) => _hooks.SetMessageProcessorEnabled?.Invoke(enabled);
    public void CreateConfigAndLog(IntPtr memoHandle) => _hooks.CreateConfigAndLog?.Invoke(memoHandle);
    public void DestroyConfigAndLog() => _hooks.DestroyConfigAndLog?.Invoke();
    public void SendGameCenterMessage(int ident, string text) => _hooks.SendGameCenterMessage?.Invoke(ident, text);
    public void LoadBlockedIpList() => _hooks.LoadBlockedIpList?.Invoke();
    public void LoadBlockedIpAreaList() => _hooks.LoadBlockedIpAreaList?.Invoke();
    public void SaveBlockedIpList() => _hooks.SaveBlockedIpList?.Invoke();
    public void SaveBlockedIpAreaList() => _hooks.SaveBlockedIpAreaList?.Invoke();
    public void ClearIpConnectionCounters() => _hooks.ClearIpConnectionCounters?.Invoke();

    public void CreateServerManagers()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _transport ??= _transportFactory?.Invoke() ?? new ManagedSelGateServerComposition();
    }

    public void DestroyRunServerManager() { _transport?.Dispose(); _transport = null; }
    public void DestroyGameServerManager() { /* owned by the transport composition */ }
    public void ShowGeneralOptions(IWin32Window owner) => _hooks.ShowGeneralOptions?.Invoke(owner);
    public void ShowPacketRules(IWin32Window owner) => _hooks.ShowPacketRules?.Invoke(owner);

    public ISelGateSession CreateSession()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _sessionFactory();
    }

    public bool TryGetSession(int sessionId, out ISelGateUserContext? session)
    {
        if (_sessions.TryGetValue(sessionId, out var found)) { session = found; return true; }
        session = null; return false;
    }

    public void RegisterSession(int sessionId, ISelGateSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _sessions[sessionId] = session;
    }

    public void UnregisterSession(int sessionId, ISelGateSession session)
    {
        if (_sessions.TryGetValue(sessionId, out var current) && ReferenceEquals(current, session))
            _sessions.TryRemove(new KeyValuePair<int, ISelGateSession>(sessionId, current));
    }

    public void CloseSessionById(int sessionId)
    {
        if (_sessions.TryRemove(sessionId, out ISelGateSession? session) && session is SelGateSessionAdapter adapter)
            adapter.CloseClientSocket();
    }
    public void BroadcastDeleteSocket(ISelGateGameServerConnection connection, Action<ISelGateUserContext, object?> completed)
    {
        foreach (var session in _sessions.Values) completed(session, connection);
    }
    public void DeletePendingSend(ISelGateUserContext session)
    {
        if (session is SelGateSessionAdapter adapter) adapter.CloseClientSocket();
    }
    public void KickUser(TUserObj user) => _hooks.KickUser?.Invoke(user);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sessions.Clear();
        _transport?.Dispose();
        _transport = null;
    }
}
