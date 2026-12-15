using System.Globalization;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Managed form of Common/Grobal2.TGlobaSessionInfo for the ID server.</summary>
public sealed class DbGlobalSessionInfo
{
    public string Account { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int SessionId { get; set; }
    public int Value24 { get; set; }
    public bool Value28 { get; set; }
    public bool LoadRecord { get; set; }
    public bool StartPlay { get; set; }
    public bool HeroLoadRecord { get; set; }
    public uint AddTick { get; set; }
    public DateTime AddDate { get; set; }
}

/// <summary>Server-module row values published to the DBServer monitor.</summary>
public sealed record IdServerModuleInfo(object Module, string ModuleName, string Address, string Buffer);

/// <summary>
/// Host boundary for the VCL TClientSocket, timers, DBServer globals and module list.
/// Socket event handlers call the corresponding methods on <see cref="TFrmIDSoc"/>.
/// </summary>
public interface IIdServerClientHost
{
    string IdServerAddress { get; }
    int IdServerPort { get; }
    string ServerName { get; }
    int GetSelectCharCount();
    bool IsIdServerConnected { get; }
    bool IsIdServerActive { get; }
    void SetIdServerEndpoint(string address, int port);
    void SetIdServerActive(bool active);
    void SendIdServerText(string text);
    void CloseIdServerSocket();
    void SetReconnectTimerEnabled(bool enabled);
    void SetKeepAliveTimerEnabled(bool enabled);
    object AddModule(IdServerModuleInfo moduleInfo);
    void UpdateModuleBuffer(object moduleInfo, string buffer);
    void RemoveModule(object module);
}

/// <summary>
/// Managed port of DBServer/IDSocCli.pas. It retains the original text protocol,
/// session-list order and duplicate behavior. The nonblocking socket, VCL timers,
/// global configuration and module-monitor storage are supplied by the DBServer host.
/// </summary>
public sealed class TFrmIDSoc : IDisposable
{
    public const int SSOpenSession = 1000;
    public const int SSCloseSession = 1010;
    public const int SSSoftOutSession = 1020;
    public const int SSServerInfo = 1030;
    public const int SSKeepAlive = 1040;

    private readonly IIdServerClientHost _host;
    private readonly Func<uint> _tickCount;
    private readonly Func<DateTime> _now;
    private readonly object _sessionsLock = new();
    private readonly List<DbGlobalSessionInfo> _globalSessionList = new();
    private string _socketMessages = string.Empty;
    private uint _keepAlivePacketTick;
    private bool _disposed;

    public TFrmIDSoc(IIdServerClientHost host, Func<uint>? tickCount = null, Func<DateTime>? now = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        _now = now ?? (() => DateTime.Now);
        _host.SetReconnectTimerEnabled(false);
        _host.SetKeepAliveTimerEnabled(false);
        SocketMessages = string.Empty;
        Module = null;
        CheckServerTimeMin = _tickCount();
        CheckServerTimeMax = 0;
        CheckReceiveTick = _tickCount();
        _keepAlivePacketTick = _tickCount();
    }

    /// <summary>The incomplete tail retained between socket reads.</summary>
    public string SocketMessages { get; private set; }
    public uint CheckServerTimeMin { get; private set; }
    public uint CheckServerTimeMax { get; private set; }
    public uint CheckReceiveTick { get; private set; }
    public object? Module { get; private set; }

    /// <summary>Returns an ordered snapshot; repeated open-session messages remain repeated.</summary>
    public IReadOnlyList<DbGlobalSessionInfo> GlobalSessionSnapshot()
    {
        lock (_sessionsLock) return _globalSessionList.Select(Clone).ToArray();
    }

    public void Timer1Timer()
    {
        ThrowIfDisposed();
        if (!_host.IsIdServerActive)
        {
            _host.SetIdServerEndpoint(_host.IdServerAddress, _host.IdServerPort);
            _host.SetIdServerActive(true);
        }
    }

    public void OnSocketRead(string receivedText)
    {
        ThrowIfDisposed();
        SocketMessages += receivedText ?? string.Empty;
        if (SocketMessages.Contains(')')) ProcessSocketMsg();
    }

    /// <summary>Processes all complete parenthesized messages, retaining an incomplete tail.</summary>
    public void ProcessSocketMsg()
    {
        ThrowIfDisposed();
        string text = SocketMessages;
        while (text.Contains(')'))
        {
            int open = text.IndexOf('(');
            if (open < 0) break;
            int close = text.IndexOf(')', open + 1);
            if (close < 0) break;

            string data = text[(open + 1)..close];
            text = text[(close + 1)..];
            if (data.Length == 0) break;

            string body = GetValidStr3(data, out string code, '/');
            int ident = ParseInt(code);
            switch (ident)
            {
                case SSOpenSession: ProcessAddSession(body); break;
                case SSCloseSession: ProcessDelSession(body); break;
                case SSKeepAlive: ProcessGetOnlineCount(body); break;
            }
        }
        SocketMessages = text;
    }

    public void SendSocketMsg(ushort ident, string message)
    {
        ThrowIfDisposed();
        if (_host.IsIdServerConnected)
            _host.SendIdServerText(string.Format(CultureInfo.InvariantCulture, "({0}/{1})", ident, message));
    }

    public bool CheckSession(string account, string ipAddress, int sessionId)
    {
        lock (_sessionsLock)
            return _globalSessionList.Any(s => SameAccount(s.Account, account) && s.SessionId == sessionId);
    }

    public bool CheckSessionLoadRcd(string account, string ipAddress, int sessionId, out bool foundSession)
    {
        lock (_sessionsLock)
        {
            foundSession = false;
            foreach (var session in _globalSessionList)
            {
                if (!SameAccount(session.Account, account) || session.SessionId != sessionId) continue;
                foundSession = true;
                if (session.LoadRecord) return false;
                session.LoadRecord = true;
                return true;
            }
            return false;
        }
    }

    public bool CheckSessionHeroLoadRcd(string account, string ipAddress, int sessionId, out bool foundSession)
    {
        lock (_sessionsLock)
        {
            foundSession = false;
            foreach (var session in _globalSessionList)
            {
                if (!SameAccount(session.Account, account) || session.SessionId != sessionId) continue;
                foundSession = true;
                if (session.HeroLoadRecord) return false;
                session.HeroLoadRecord = true;
                return true;
            }
            return false;
        }
    }

    public bool SetSessionSaveRcd(string account)
    {
        bool found = false;
        lock (_sessionsLock)
        {
            foreach (var session in _globalSessionList)
            {
                if (!SameAccount(session.Account, account)) continue;
                session.LoadRecord = false;
                found = true;
            }
        }
        return found;
    }

    public void SetGlobaSessionNoPlay(int sessionId) => SetPlayState(sessionId, false);
    public void SetGlobaSessionPlay(int sessionId) => SetPlayState(sessionId, true);

    public bool GetGlobaSessionStatus(int sessionId)
    {
        lock (_sessionsLock)
        {
            var session = _globalSessionList.FirstOrDefault(s => s.SessionId == sessionId);
            return session?.StartPlay ?? false;
        }
    }

    public void CloseSession(string account, int sessionId)
    {
        lock (_sessionsLock)
        {
            int index = _globalSessionList.FindIndex(s => s.SessionId == sessionId && SameAccount(s.Account, account));
            if (index >= 0) _globalSessionList.RemoveAt(index);
        }
    }

    public void OpenConnect()
    {
        ThrowIfDisposed();
        _host.SetReconnectTimerEnabled(true);
        _host.SetIdServerActive(false);
        _host.SetIdServerEndpoint(_host.IdServerAddress, _host.IdServerPort);
        _host.SetIdServerActive(true);
    }

    public void CloseConnect()
    {
        ThrowIfDisposed();
        _host.SetReconnectTimerEnabled(false);
        _host.SetIdServerActive(false);
        Module = null;
    }

    public bool GetSession(string account, string ipAddress)
    {
        lock (_sessionsLock)
            return _globalSessionList.Any(s => SameAccount(s.Account, account) && s.IpAddress == ipAddress);
    }

    public void KeepAliveTimerTimer() => SendKeepAlivePacket();

    public void SendKeepAlivePacket()
    {
        ThrowIfDisposed();
        if (unchecked(_tickCount() - _keepAlivePacketTick) <= 3000) return;
        _keepAlivePacketTick = _tickCount();
        if (_host.IsIdServerConnected)
        {
            string packet = string.Format(CultureInfo.InvariantCulture, "({0}/{1}/99/{2})",
                SSServerInfo, _host.ServerName, _host.GetSelectCharCount());
            _host.SendIdServerText(packet);
        }
    }

    /// <summary>Socket error handler: Delphi sets ErrorCode to zero and closes the socket.</summary>
    public void OnSocketError(ref int errorCode)
    {
        errorCode = 0;
        _host.CloseIdServerSocket();
    }

    public void OnSocketConnect(string remoteAddress, int localPort, int remotePort)
    {
        ThrowIfDisposed();
        CheckServerTimeMin = _tickCount();
        CheckServerTimeMax = 0;
        CheckReceiveTick = _tickCount();
        _host.SetKeepAliveTimerEnabled(true);
        // Preserve the source's format: both endpoint address slots use RemoteAddress.
        string address = string.Format(CultureInfo.CurrentCulture, "{0}:{1} → {2}:{3}",
            remoteAddress, localPort, remoteAddress, remotePort);
        var info = new IdServerModuleInfo(this, _host.ServerName, address, "0/0");
        Module = _host.AddModule(info);
    }

    public void OnSocketDisconnect()
    {
        Module = null;
        _host.SetKeepAliveTimerEnabled(false);
        _host.RemoveModule(this);
    }

    public void ProcessAddSession(string data)
    {
        data = GetValidStr3(data, out string account, '/');
        data = GetValidStr3(data, out string sessionId, '/');
        data = GetValidStr3(data, out string value24, '/');
        data = GetValidStr3(data, out _, '/'); // Original parses but ignores the fourth field.
        data = GetValidStr3(data, out string ipAddress, '/');
        var session = new DbGlobalSessionInfo
        {
            Account = account,
            IpAddress = ipAddress,
            SessionId = ParseInt(sessionId),
            Value24 = ParseInt(value24),
            StartPlay = false,
            LoadRecord = false,
            HeroLoadRecord = false,
            AddTick = _tickCount(),
            AddDate = _now()
        };
        lock (_sessionsLock) _globalSessionList.Add(session);
    }

    public void ProcessDelSession(string data)
    {
        data = GetValidStr3(data, out string account, '/');
        int sessionId = ParseInt(data);
        lock (_sessionsLock)
        {
            int index = _globalSessionList.FindIndex(s => s.SessionId == sessionId && SameAccount(s.Account, account));
            if (index >= 0) _globalSessionList.RemoveAt(index);
        }
    }

    public void ProcessGetOnlineCount(string data)
    {
        CheckServerTimeMin = unchecked(_tickCount() - CheckReceiveTick);
        if (CheckServerTimeMin > CheckServerTimeMax) CheckServerTimeMax = CheckServerTimeMin;
        CheckReceiveTick = _tickCount();
        if (Module is not null)
            _host.UpdateModuleBuffer(Module, string.Format(CultureInfo.InvariantCulture, "{0}/{1}", CheckServerTimeMin, CheckServerTimeMax));
    }

    public void Dispose()
    {
        if (_disposed) return;
        lock (_sessionsLock)
        {
            _globalSessionList.Clear();
            _disposed = true;
        }
        _host.SetReconnectTimerEnabled(false);
        _host.SetKeepAliveTimerEnabled(false);
    }

    private void SetPlayState(int sessionId, bool playing)
    {
        lock (_sessionsLock)
        {
            var session = _globalSessionList.FirstOrDefault(s => s.SessionId == sessionId);
            if (session is not null) session.StartPlay = playing;
        }
    }

    private static bool SameAccount(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static int ParseInt(string value) => int.TryParse(value, NumberStyles.Integer,
        CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;

    private static string GetValidStr3(string source, out string token, char delimiter)
    {
        int start = 0;
        while (start < source.Length && source[start] == delimiter) start++;
        if (start == source.Length) { token = string.Empty; return source; }
        int end = source.IndexOf(delimiter, start);
        if (end < 0) { token = source[start..]; return string.Empty; }
        token = source[start..end];
        return end + 1 < source.Length ? source[(end + 1)..] : string.Empty;
    }

    private static DbGlobalSessionInfo Clone(DbGlobalSessionInfo source) => new()
    {
        Account = source.Account,
        IpAddress = source.IpAddress,
        SessionId = source.SessionId,
        Value24 = source.Value24,
        Value28 = source.Value28,
        LoadRecord = source.LoadRecord,
        StartPlay = source.StartPlay,
        HeroLoadRecord = source.HeroLoadRecord,
        AddTick = source.AddTick,
        AddDate = source.AddDate
    };

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
