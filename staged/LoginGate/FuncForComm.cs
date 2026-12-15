using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Host boundary for the globals and UI owned by the original LoginGate
/// application. Methods are deliberately explicit so lifecycle order remains
/// visible and the port does not invent replacements for IOCP/config services.
/// </summary>
public interface ILoginGateCommHost
{
    bool ServiceStarted { get; set; }
    bool RunServerListAvailable { get; }
    int ClientTimeoutMilliseconds { get; }
    string ConfiguredTitle { get; }
    ILoginGateLogger Logger { get; }

    void SendStartNowMessage();
    void SendStartSuccessMessage();
    void LoadConfig();
    void ClearConnectOfIp();
    void SetWindowCaption(string caption);
    void SetServiceControls(bool started);
    void CreateRunServerList();
    void CreateGameServerList();
    void InitIocpServer();
    void StartThreadInfoTimer(int intervalMilliseconds);
    void KillThreadInfoTimer();
    void ShowAbout();

    void ClearSocketInfoRows();
    void CloseAllGameServers();
    void WaitMilliseconds(int milliseconds);
    void DisposeRunServerList();
    void DisposeGameServerList();
    void SaveBlockIpList();
    void SaveBlockIpAreaList();

    IReadOnlyList<ILoginGateKeepAliveServer> GameServers { get; }
    bool AccepterActive { get; }
    int InUseBlock { get; }
    int MaxInUseBlock { get; }
    IReadOnlyList<TClientThread> SocketClients { get; }
    void SetSocketInfoRow(int row, string ip, int port, string? status, string rateText);
    void SetConnectionStatusText(string text);

    void BlockUser(TSessionObj session);
    void FreeSocket(TUserObj? user);
    void KillTimer(nuint timerId);
    void StartServiceTimerCallback();
    void StopServiceTimerCallback();
}

/// <summary>Game server view needed by LoginGate's four-second keep-alive check.</summary>
public interface ILoginGateKeepAliveServer
{
    bool Active { get; set; }
    bool KeepAliveEnabled { get; }
    uint KeepAliveTick { get; set; }
    void SendBuffer(ReadOnlySpan<byte> buffer);
    void SetSocketStatus(ClientSocketThreadStatus status);
}

/// <summary>Mutable per-address counters matching Delphi's TAddressInfo record.</summary>
public sealed class TAddressInfo
{
    public string sIPaddr = string.Empty;
    public int nIPaddr;
    public int nCount;
    public uint dwIPCountTick1;
    public int nIPCount1;
    public uint dwIPCountTick2;
    public int nIPCount2;
    public uint dwDenyTick;
    public int nIPDenyCount;
    public uint dwIPAccountErrTick;
    public int nIPAccountErrCount;
    public uint dwIPPasswordErrTick;
    public int nIPPasswordErrCount;
    public uint dwIPPasswordProtectedErrTick;
    public int nIPPasswordProtectedErrCount;
}

/// <summary>
/// Address counters. As in Delphi, callers of Find/Add/Delete/Items/Count must
/// take the explicit lock themselves; only Clear locks internally.
/// </summary>
public sealed class TAddressListEx : IDisposable
{
    private readonly List<TAddressInfo> _addresses = new();
    private readonly object _gate = new();
    private bool _disposed;

    public TAddressInfo? this[int index] => index >= 0 && index < _addresses.Count ? _addresses[index] : null;
    public int Count => _addresses.Count;

    public TAddressInfo Add(string ip)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var info = new TAddressInfo
        {
            sIPaddr = ip ?? string.Empty,
            nIPaddr = InetAddress(ip)
        };
        _addresses.Add(info); // The source permits duplicate entries.
        return info;
    }

    public TAddressInfo? Find(string ip)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int address = InetAddress(ip);
        foreach (TAddressInfo item in _addresses)
            if (item.nIPaddr == address) return item;
        return null;
    }

    public void Delete(TAddressInfo? addressInfo)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (addressInfo is null) return;
        int index = _addresses.FindIndex(item => ReferenceEquals(item, addressInfo));
        if (index >= 0) _addresses.RemoveAt(index);
    }

    public void Clear()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Lock();
        try { _addresses.Clear(); }
        finally { UnLock(); }
    }

    public void Lock() => Monitor.Enter(_gate);
    public void UnLock() => Monitor.Exit(_gate);

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
    }

    private static int InetAddress(string? text)
    {
        // inet_addr returns INADDR_NONE for invalid input and for the broadcast
        // address. Its DWORD is stored in native little-endian order on Win32.
        if (!IPAddress.TryParse(text, out IPAddress? address) || address.AddressFamily != AddressFamily.InterNetwork)
            return -1;
        return BinaryPrimitives.ReadInt32LittleEndian(address.GetAddressBytes());
    }
}

/// <summary>
/// Delphi TTimer-based session monitor. It runs on the Windows Forms message
/// thread at 1 ms intervals, rather than on a worker thread.
/// </summary>
public sealed class TProcMsgThread : IDisposable
{
    public const int InvalidSocket = -1;

    private readonly ILoginGateCommHost _host;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly object _gate = new();

    public int m_nProcIdx;
    public readonly List<TSessionObj> m_xUserList = new();
    public readonly List<TSessionObj> m_xTempUserList = new();

    public TProcMsgThread(ILoginGateCommHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _timer = new System.Windows.Forms.Timer { Interval = 1 };
        _timer.Tick += Run;
        _timer.Enabled = true;
    }

    public bool Enabled
    {
        get => _timer.Enabled;
        set => _timer.Enabled = value;
    }

    public void Lock() => Monitor.Enter(_gate);
    public void Unlock() => Monitor.Exit(_gate);

    public void AddSession(TSessionObj session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Lock();
        try { m_xUserList.Add(session); }
        finally { Unlock(); }
    }

    public void DelSession(TSessionObj session)
    {
        Lock();
        try { m_xUserList.Remove(session); }
        finally { Unlock(); }
    }

    public TSessionObj? GetSession(int socket)
    {
        if (socket == InvalidSocket) return null;
        Lock();
        try
        {
            foreach (TSessionObj session in m_xUserList)
                if (session.m_pUserOBJ?.Socket.Handle.ToInt64() == socket) return session;
            return null;
        }
        finally { Unlock(); }
    }

    /// <summary>Public for deterministic host-driven tests; also called by the UI timer.</summary>
    public void Run(object? sender, EventArgs e)
    {
        if (!_host.ServiceStarted) return;

        if (m_xTempUserList.Count > 0) m_xTempUserList.Clear();
        Lock();
        try { m_xTempUserList.AddRange(m_xUserList); }
        finally { Unlock(); }

        foreach (TSessionObj session in m_xTempUserList)
        {
            if (session.m_tLastGameSvr is null) continue;
            TUserObj? user = session.m_pUserOBJ;
            if (user is null) continue;

            if (!session.m_fKickFlag)
            {
                if (session.m_fHandleLogin >= 3) continue;

                // Delphi calls GetTickCount independently for each condition and
                // again when recording the timeout tick. Keep those reads
                // separate so a wrap or boundary crossing during this pass has
                // the same branch and timestamp behavior as the source.
                if (session.m_IsDelayClose && TickCount >= session.m_dwDelayCloseTick)
                {
                    session.m_fKickFlag = true;
                    session.m_IsDelayClose = false;
                    _host.FreeSocket(user);
                }
                else if (Elapsed(TickCount, session.m_dwClientTimeOutTick) > TimeoutMilliseconds)
                {
                    session.m_dwClientTimeOutTick = TickCount;
                    session.SendDefMessage(528, session.m_nSvrObject, 0, 0, 0, string.Empty);
                    session.m_fKickFlag = true;
                    _host.BlockUser(session);
                    Log(5, $"Client Connect Time Out: {user.pszIPAddr}");
                }
            }
            else if (Elapsed(TickCount, session.m_dwClientTimeOutTick) > TimeoutMilliseconds)
            {
                Log(5, $"Client Connect Time Out 2: {user.pszIPAddr}");
                session.m_dwClientTimeOutTick = TickCount;
                _host.FreeSocket(user);
            }
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= Run;
        _timer.Dispose();
        Lock();
        try
        {
            m_xUserList.Clear();
            m_xTempUserList.Clear();
        }
        finally { Unlock(); }
    }

    private int TimeoutMilliseconds => Math.Max(0, _host.ClientTimeoutMilliseconds);
    private static uint TickCount => unchecked((uint)Environment.TickCount64);
    private static uint Elapsed(uint now, uint then) => unchecked(now - then);

    private void Log(int level, string message)
    {
        if (_host.Logger.CheckLevel(level)) _host.Logger.Add(message);
    }
}

/// <summary>LoginGate service lifecycle, keep-alive, and timer dispatch.</summary>
public static class FuncForComm
{
    public const int IDM_TIMER_STARTSERVICE = 2025; // WM_USER + 1000 + 1
    public const int IDM_TIMER_STOPSERVICE = 2026;
    public const int IDM_TIMER_KEEP_ALIVE = 2027;
    public const int IDM_TIMER_THREAD_INFO = 2028;
    public const ushort SM_OUTOFCONNECTION = ServerProtocolConstants.SmOutOfConnection;

    private static readonly byte[] KeepAlivePacket = [(byte)'%', (byte)'-', (byte)'-', (byte)'$'];

    public static TProcMsgThread? g_ProcMsgThread;
    public static TAddressListEx? g_CurrIPaddrList;
    public static uint g_nProtocolKey1;

    public static void StartService(ILoginGateCommHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.ServiceStarted) return;

        RequireProcTimer().Enabled = true;
        host.Logger.Add("正在启动服务 ...");
        host.SendStartNowMessage();
        host.LoadConfig();
        host.ClearConnectOfIp();

        host.SetWindowCaption(string.IsNullOrEmpty(host.ConfiguredTitle)
            ? "LoginGate"
            : $"LoginGate - [{host.ConfiguredTitle}]");
        host.SetServiceControls(started: true);
        host.CreateRunServerList();
        host.CreateGameServerList();
        // Set before IOCP initialization so StopService can clean up if it throws.
        host.ServiceStarted = true;
        host.InitIocpServer();

        host.Logger.Add("服务已启动成功...");
        host.StartThreadInfoTimer(1000);
        host.ShowAbout();
        host.SendStartSuccessMessage();
    }

    public static void StopService(ILoginGateCommHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ServiceStarted = false;
        host.KillThreadInfoTimer();
        host.Logger.Add("正在停止服务...");
        host.ClearSocketInfoRows();
        host.SetServiceControls(started: false);

        try
        {
            host.CloseAllGameServers();
            host.WaitMilliseconds(80);
            host.DisposeRunServerList();
            host.WaitMilliseconds(20);
            host.DisposeGameServerList();
        }
        catch
        {
            // Delphi intentionally swallows teardown errors and continues cleanup.
        }

        host.ClearConnectOfIp();
        host.SaveBlockIpList();
        host.SaveBlockIpAreaList();
        RequireProcTimer().Enabled = false;
        host.Logger.Add("服务停止成功...");
    }

    public static void KeepAlive(ILoginGateCommHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ServiceStarted) return;
        try
        {
            uint now = TickCount;
            foreach (ILoginGateKeepAliveServer server in host.GameServers)
            {
                if (server.Active) server.SendBuffer(KeepAlivePacket);
                if (!server.Active || !server.KeepAliveEnabled) continue;
                if (Elapsed(now, server.KeepAliveTick) > 25_000)
                {
                    server.KeepAliveTick = TickCount;
                    server.Active = false;
                    server.SetSocketStatus(ClientSocketThreadStatus.TimedOut);
                }
            }
        }
        catch (Exception ex)
        {
            if (host.Logger.CheckLevel(5)) host.Logger.Add($"Keep Alive Except: {ex.Message}");
        }
    }

    public static void ShowThreadInfo(ILoginGateCommHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ServiceStarted || !host.RunServerListAvailable) return;

        int row = 1;
        foreach (TClientThread client in host.SocketClients)
        {
            if (!host.AccepterActive)
            {
                row++;
                continue;
            }
            if (!client.Active) continue;

            string? status = client.m_tSockThreadStutas switch
            {
                ClientSocketThreadStatus.Connecting => "连接中..",
                ClientSocketThreadStatus.Connected => "已连接",
                ClientSocketThreadStatus.TimedOut => "超时",
                _ => null
            };
            string rate = FormatRate(client.m_dwSendBytes, client.m_dwRecvBytes);
            client.m_dwSendBytes = 0;
            client.m_dwRecvBytes = 0;
            host.SetSocketInfoRow(row, client.ServerIP, client.ServerPort, status, rate);
            host.SetConnectionStatusText($"连接: {host.InUseBlock}/{host.MaxInUseBlock}");
            row++;
        }
    }

    /// <summary>Dispatches the four WM_TIMER identifiers used by the Delphi unit.</summary>
    public static void OnTimerProc(ILoginGateCommHost host, nuint timerId)
    {
        ArgumentNullException.ThrowIfNull(host);
        switch (timerId)
        {
            case IDM_TIMER_STARTSERVICE:
                host.KillTimer(timerId);
                host.StartServiceTimerCallback();
                break;
            case IDM_TIMER_STOPSERVICE:
                host.KillTimer(timerId);
                host.StopServiceTimerCallback();
                break;
            case IDM_TIMER_KEEP_ALIVE:
                KeepAlive(host);
                break;
            case IDM_TIMER_THREAD_INFO:
                ShowThreadInfo(host);
                break;
        }
    }

    private static TProcMsgThread RequireProcTimer() =>
        g_ProcMsgThread ?? throw new InvalidOperationException("LoginGate's session timer has not been created.");

    /// <summary>Formats the LoginGate traffic display with Delphi's default %f precision.</summary>
    public static string FormatRate(uint sent, uint received) =>
        $"{FormatDirection('↑', sent)}  {FormatDirection('↓', received)}";

    private static string FormatDirection(char arrow, uint bytes)
    {
        if (bytes > 1024 * 1000)
            return string.Format(CultureInfo.CurrentCulture, "{0}{1:F2}M", arrow, bytes / (1024.0 * 1000));
        if (bytes > 1024)
            return string.Format(CultureInfo.CurrentCulture, "{0}{1:F2}K", arrow, bytes / 1024.0);
        return string.Format(CultureInfo.CurrentCulture, "{0}{1}B", arrow, bytes);
    }

    private static uint TickCount => unchecked((uint)Environment.TickCount64);
    private static uint Elapsed(uint now, uint then) => unchecked(now - then);
}
