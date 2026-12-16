using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Narrow host boundary for the Delphi globals and engine objects used by
/// TFrmIDSoc (g_Config, UserEngine, RunSocket and MainOutMessage).
/// </summary>
public interface IIdSrvClientHost
{
    bool IsTestServer { get; }
    bool ViewAdmissionFailure { get; }
    string ServerName { get; }
    int ServerIndex { get; }
    void SetConnected(bool connected);
    void WriteLog(string message);
    void KickUser(string account, int sessionId);
    void HumanExpire(string account);
    int TotalHumanCount { set; }
    void SetServerLoad(int currentMonthly, int lastMonthly, int totalUsage, int grossTotal, int grossReset);
    IIdSrvPlayer? GetPlayObjectByUserName(string userName);
    IIdSrvPlayer? ResolvePlayObject(long nativeToken);
    IIdSrvNpc? ResolveNpc(long nativeToken);
}

public interface IIdSrvPlayer
{
    string UserEntryUserName { set; }
    string UserEntryPassword { set; }
    string UserEntryQuiz { set; }
    string UserEntryAnswer { set; }
    string UserEntryQuiz2 { set; }
    string UserEntryAnswer2 { set; }
    string UserEntryBirthDay { set; }
    string UserEntryMobilePhone { set; }
    string UserEntryPhone { set; }
    string UserEntryEmail { set; }
    void ResetScriptGotoCount();
}

public interface IIdSrvNpc
{
    void GotoLabel(IIdSrvPlayer player, string label, bool runImmediately);
}

/// <summary>Managed form of Delphi M2Definition.TSessInfo.</summary>
public sealed class IdSessionInfo
{
    public string Account { get; internal set; } = string.Empty;
    public string IpAddress { get; internal set; } = string.Empty;
    public int SessionId { get; internal set; }
    public int Payment { get; internal set; }
    public int PayMode { get; internal set; }
    public int SessionStatus { get; internal set; }
    public bool StartPlay { get; set; }
    public bool LoadRecord { get; set; }
    public uint StartTick { get; internal set; }
    public uint ActiveTick { get; internal set; }
    public int ReferenceCount { get; internal set; }
    public bool Close { get; internal set; }
    public uint CloseTick { get; internal set; }
}

/// <summary>
/// Managed representation of the packed Delphi TAccountInfo2 record.
/// Pointer fields are opaque process-local tokens and are only resolved by
/// the host in the same process; they cannot cross a machine/process boundary.
/// </summary>
public sealed record AccountInfo2
{
    public const int PackedSize = 218;
    public long PlayObjectToken { get; init; }
    public long NpcToken { get; init; }
    public string AccountName { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public string BirthDay { get; init; } = string.Empty;
    public string Questions1 { get; init; } = string.Empty;
    public string Answers1 { get; init; } = string.Empty;
    public string Questions2 { get; init; } = string.Empty;
    public string Answers2 { get; init; } = string.Empty;
    public string MobilePhone { get; init; } = string.Empty;
    public string Mail { get; init; } = string.Empty;
    public string Level2Password { get; init; } = string.Empty;
}

/// <summary>
/// C# port of the session and wire-protocol responsibilities in Delphi
/// TFrmIDSoc. UI controls/timer are replaced with an async reconnect loop;
/// VCL form lifecycle, globals, engine object lookup, and WinSock thread state
/// are exposed through IIdSrvClientHost. Text uses the host Windows ANSI code
/// page (GetACP) by default, falling back to Latin-1 when it is unavailable, to
/// match the Delphi AnsiString and short-string protocol; pass an explicit
/// encoding to override it.
/// The LOG_SESSION file logger and NEED_KEY anti-tamper memory mutation branch
/// are omitted: the logger is disabled in this source build, while the other
/// branch deliberately corrupts process state after a timer expires.
/// </summary>
public sealed class IdSrvClient : IAsyncDisposable, IDisposable
{
    public const int SsLoginCost = 103;
    public const int SsOpenSession = 1000;
    public const int SsCloseSession = 1010;
    public const int SsSoftOutSession = 1020;
    public const int SsServerInfo = 1030;
    public const int SsKeepAlive = 1040;
    public const int SsKickUser = 1110;
    public const int SsServerLoad = 1130;
    public const int SsPasswordSuccess = 1132;
    public const int SsGetAccountInfo = 1133;
    public const int SsGetAccountInfoRet = 1134;
    public const int SsChangeAccountInfo = 1135;
    public const int SsChangeAccountInfoRet = 1136;

    private readonly IIdSrvClientHost _host;
    private readonly Encoding _ansiEncoding;
    private readonly Decoder _receiveDecoder;
    private readonly Func<string, int, CancellationToken, Task<Socket>> _connectAsync;
    private readonly object _sessionsLock = new();
    private readonly object _receiveLock = new();
    private readonly object _connectionLock = new();
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly List<IdSessionInfo> _sessions = new();
    private readonly CancellationTokenSource _stop = new();
    private Socket? _socket;
    private Socket? _decoderSocket;
    private Task? _reconnectTask;
    private string _address = string.Empty;
    private int _port;
    private string _receiveText = string.Empty;
    private int _disposed;
    private bool _hostConnected;
    private bool _closed;

    public IdSrvClient(IIdSrvClientHost host, Encoding? ansiEncoding = null)
        : this(host, ansiEncoding, ConnectSocketAsync)
    {
    }

    internal IdSrvClient(
        IIdSrvClientHost host,
        Encoding? ansiEncoding,
        Func<string, int, CancellationToken, Task<Socket>> connectAsync)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _ansiEncoding = ansiEncoding ?? CreateDefaultAnsiEncoding();
        _receiveDecoder = _ansiEncoding.GetDecoder();
        _connectAsync = connectAsync ?? throw new ArgumentNullException(nameof(connectAsync));
    }

    public IReadOnlyList<IdSessionInfo> SnapshotSessions()
    {
        lock (_sessionsLock) return _sessions.ToArray();
    }

    public int GetSessionCount()
    {
        lock (_sessionsLock) return _sessions.Count;
    }

    /// <summary>Load [Server] IDSAddr/IDSPort, like FormCreate, then connect.</summary>
    public void Initialize(string configPath)
    {
        if (!string.IsNullOrWhiteSpace(configPath) && File.Exists(configPath))
        {
            var section = ReadIniSection(configPath, "Server");
            _address = section.TryGetValue("IDSAddr", out var address) ? address : "127.0.0.1";
            _port = section.TryGetValue("IDSPort", out var portText) && int.TryParse(portText, out var port) ? port : 5600;
        }

        _host.SetConnected(false);
        _host.WriteLog($"开始连接登录服务器({_address}:{_port})...");
        if (_reconnectTask is null)
            _reconnectTask = ReconnectLoopAsync(_stop.Token);
    }

    /// <summary>Compatibility entry point; connection is maintained asynchronously.</summary>
    public void Run()
    {
        lock (_receiveLock)
        {
            try { ProcessAvailableFramesLocked(); }
            catch (Exception) { _host.WriteLog("[Exception] TFrmIdSoc.DecodeSocStr"); }
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var reconnectTask = Volatile.Read(ref _reconnectTask);
            if (reconnectTask is not null)
            {
                try { await reconnectTask.WaitAsync(cancellationToken).ConfigureAwait(false); }
                catch (OperationCanceledException) { }
                return;
            }

            try { await Task.Delay(50, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task ReconnectLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (Volatile.Read(ref _socket) is not { Connected: true })
            {
                Socket? candidate = null;
                try
                {
                    candidate = await _connectAsync(_address, _port, cancellationToken).ConfigureAwait(false);
                    if (!TryPublishConnectedSocket(candidate, out var connectedSocket, out var oldSocket))
                    {
                        oldSocket?.Dispose();
                        candidate.Dispose();
                        candidate = null;
                        break;
                    }
                    candidate = null;
                    oldSocket?.Dispose();
                    await ReceiveSocketAsync(connectedSocket, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { candidate?.Dispose(); break; }
                catch (Exception ex) when (ex is SocketException or IOException or ArgumentException)
                {
                    candidate?.Dispose();
                }
            }

            try { await Task.Delay(1000, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private static async Task<Socket> ConnectSocketAsync(string address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(address, port, cancellationToken).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private bool TryPublishConnectedSocket(Socket candidate, out Socket connectedSocket, out Socket? oldSocket)
    {
        connectedSocket = candidate;
        oldSocket = null;
        lock (_connectionLock)
        {
            if (_closed) return false;
            oldSocket = _socket;
            _socket = candidate;
            _hostConnected = true;
            _host.SetConnected(true);
            if (_closed || !ReferenceEquals(_socket, candidate)) return false;
            _host.WriteLog($"登录服务器({_address}:{_port})连接成功.");
            return true;
        }
    }

    private async Task ReceiveSocketAsync(Socket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        while (!cancellationToken.IsCancellationRequested && ReferenceEquals(Volatile.Read(ref _socket), socket))
        {
            int count;
            try { count = await socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            catch (SocketException) { await HandleDisconnectAsync(socket).ConfigureAwait(false); return; }
            catch (ObjectDisposedException) { return; }
            if (count == 0)
            {
                await HandleDisconnectAsync(socket).ConfigureAwait(false);
                return;
            }

            lock (_receiveLock)
            {
                AppendDecodedLocked(socket, buffer, count);
                try { ProcessAvailableFramesLocked(); }
                catch (Exception) { _host.WriteLog("[Exception] TFrmIdSoc.DecodeSocStr"); }
            }
        }
    }

    private void AppendDecodedLocked(Socket socket, byte[] buffer, int count)
    {
        if (!ReferenceEquals(_decoderSocket, socket))
        {
            _receiveDecoder.Reset();
            _decoderSocket = socket;
            _receiveText = string.Empty;
        }

        var chars = new char[_ansiEncoding.GetMaxCharCount(count)];
        int written = _receiveDecoder.GetChars(buffer, 0, count, chars, 0, flush: false);
        if (written > 0)
            _receiveText += new string(chars, 0, written);
    }

    private async Task HandleDisconnectAsync(Socket socket)
    {
        bool logDisconnect = false;
        bool currentConnection = false;
        lock (_connectionLock)
        {
            if (!ReferenceEquals(_socket, socket)) return;
            _socket = null;
            currentConnection = true;
            if (_hostConnected)
            {
                ClearSession();
                _hostConnected = false;
                _host.SetConnected(false);
                logDisconnect = true;
            }
        }
        socket.Dispose();
        if (currentConnection)
        {
            lock (_receiveLock)
            {
                if (ReferenceEquals(_decoderSocket, socket))
                {
                    _receiveDecoder.Reset();
                    _decoderSocket = null;
                    _receiveText = string.Empty;
                }
            }
        }
        if (logDisconnect) _host.WriteLog($"登录服务器({_address}:{_port})断开连接.");
        await Task.CompletedTask.ConfigureAwait(false);
    }

    public void SendOnlineHumCountMsg(int count) =>
        SendSocket($"({SsServerInfo}/{_host.ServerName}/{_host.ServerIndex}/{count})");

    public void SendHumanLogOutMsg(string userId, int id)
    {
        lock (_sessionsLock)
        {
            var session = _sessions.FirstOrDefault(x => x.SessionId == id && x.Account == userId);
            if (session is not null)
            {
                session.CloseTick = TickCount;
                session.Close = true;
            }
        }
        SendSocket($"({SsSoftOutSession}/{userId}/{id})");
    }

    public void SendLogon(string account) => SendSocket($"({SsPasswordSuccess}/{account})");

    public void SendGetAccountInfo(string account, string userName) =>
        SendSocket($"({SsGetAccountInfo}/{account}/{userName})");

    public void SendChangeAccountInfo(AccountInfo2 info)
    {
        ArgumentNullException.ThrowIfNull(info);
        SendSocket($"({SsChangeAccountInfo}/{Encode6Bit(SerializeAccountInfo(info))})");
    }

    public void SendLogonCostMsg(string account, int time) => SendSocket($"({SsLoginCost}/{account}/{time})");

    public void SendSocket(string message)
    {
        var socket = Volatile.Read(ref _socket);
        if (socket is null || !socket.Connected) return;
        var bytes = _ansiEncoding.GetBytes(message);
        _sendGate.Wait();
        try
        {
            if (Volatile.Read(ref _socket) != socket) return;
            var sent = 0;
            while (sent < bytes.Length) sent += socket.Send(bytes, sent, bytes.Length - sent, SocketFlags.None);
        }
        catch (SocketException ex)
        {
            _host.WriteLog($"[Exception] IDSocket.SendSocket: {ex.Message}");
            _ = HandleDisconnectAsync(socket);
        }
        finally { _sendGate.Release(); }
    }

    public IdSessionInfo? GetAdmission(string account, string ipAddress, int sessionId, out int payMode, out int payment)
    {
        payMode = payment = 0;
        IdSessionInfo? found = null;
        bool closedMatch = false;
        lock (_sessionsLock)
        {
            foreach (var session in _sessions)
            {
                if (session.SessionId != sessionId || session.Account != account) continue;
                closedMatch = true;
                // Delphi keeps scanning after a closed match: duplicate records
                // can exist when fixed-length account storage truncates distinct
                // incoming account strings to the same value.
                if (session.Close) continue;
                payment = RemapPayment(session.Payment);
                payMode = session.PayMode;
                found = session;
                break;
            }
        }
        if (found is null && _host.ViewAdmissionFailure)
            _host.WriteLog(closedMatch
                ? $"[非法登录] 全局会话验证失败--关闭({account}/{ipAddress}/{sessionId})"
                : $"[非法登录] 全局会话验证失败1({account}/{ipAddress}/{sessionId})");
        return found;
    }

    public IdSessionInfo? GetAdmissionEx(string account, string ipAddress, out int sessionId, out int payMode, out int payment)
    {
        sessionId = payMode = payment = 0;
        IdSessionInfo? found;
        lock (_sessionsLock) found = _sessions.FirstOrDefault(x => !x.Close && x.Account == account);
        if (found is not null)
        {
            sessionId = found.SessionId;
            payMode = found.PayMode;
            payment = RemapPayment(found.Payment);
        }
        else if (_host.ViewAdmissionFailure)
        {
            _host.WriteLog($"[非法登录] 全局会话验证失败2({account}/{ipAddress}/{sessionId})");
        }
        return found;
    }

    public void GetSessionList(ICollection<IdSessionInfo> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_sessionsLock) foreach (var session in _sessions) destination.Add(session);
    }

    public void Close()
    {
        Socket? socket;
        lock (_connectionLock)
        {
            _closed = true;
            socket = _socket;
            _socket = null;
            if (_hostConnected) ClearSession();
            _hostConnected = false;
            _host.SetConnected(false);
        }
        _stop.Cancel();
        try { socket?.Shutdown(SocketShutdown.Both); }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
        socket?.Dispose();
        lock (_receiveLock)
        {
            _receiveDecoder.Reset();
            _decoderSocket = null;
            _receiveText = string.Empty;
        }
    }

    public void ClearSession()
    {
        lock (_sessionsLock) _sessions.Clear();
    }

    private void ProcessAvailableFramesLocked()
    {
        if (_receiveText.IndexOf(')') < 0) return;
        var pending = _receiveText;
        // Snapshot and clear before dispatch so same-thread Run() reentry
        // cannot replay this batch, matching Delphi Run's shared-buffer copy.
        _receiveText = string.Empty;
        while (TryArrestFrame(pending, out var frame, out var remainder))
        {
            pending = remainder;
            if (frame.Length == 0) continue;
            var code = ParseInt(Take(ref frame, '/'));
            switch (code)
            {
                case SsOpenSession: GetPasswdSuccess(frame); break;
                case SsCloseSession: GetCancelAdmission(frame); break;
                case SsKeepAlive: _host.TotalHumanCount = ParseInt(frame); break;
                case SsKickUser: GetCancelAdmissionA(frame); break;
                case SsServerLoad: GetServerLoad(frame); break;
                case SsGetAccountInfoRet: SetPlayerAccountInfo(frame); break;
                case SsChangeAccountInfoRet: SetPlayerChangeAccountInfoRet(frame); break;
            }
        }
        _receiveText = pending + _receiveText;
    }

    private void GetPasswdSuccess(string data)
    {
        try
        {
            var account = Take(ref data, '/');
            var sessionId = ParseInt(Take(ref data, '/'));
            var payment = ParseInt(Take(ref data, '/'));
            var payMode = ParseInt(Take(ref data, '/'));
            var ip = Take(ref data, '/');
            NewSession(account, ip, sessionId, payment, payMode);
        }
        catch (Exception ex) { _host.WriteLog($"[Exception] TFrmIdSoc.GetPasswdSuccess: {ex.Message}"); }
    }

    private void GetCancelAdmission(string data)
    {
        try
        {
            _ = Take(ref data, '/');
            DelSession(ParseInt(data));
        }
        catch (Exception ex) { _host.WriteLog($"[Exception] TFrmIdSoc.GetCancelAdmission: {ex.Message}"); }
    }

    private void GetCancelAdmissionA(string data)
    {
        try
        {
            var account = Take(ref data, '/');
            var sessionId = ParseInt(data);
            if (_host.IsTestServer) return;
            _host.HumanExpire(account);
            DelSession(sessionId);
        }
        catch (Exception ex) { _host.WriteLog($"[Exception] FrmIdSoc.GetCancelAdmissionA: {ex.Message}"); }
    }

    private void GetServerLoad(string data)
    {
        var current = ParseInt(Take(ref data, '/'));
        var last = ParseInt(Take(ref data, '/'));
        var total = ParseInt(Take(ref data, '/'));
        var gross = ParseInt(Take(ref data, '/'));
        var reset = ParseInt(Take(ref data, '/'));
        _host.SetServerLoad(current, last, total, gross, reset);
    }

    private void SetPlayerAccountInfo(string data)
    {
        var encodedUser = Take(ref data, '/');
        var userName = DropLast(encodedUser);
        var player = _host.GetPlayObjectByUserName(userName);
        if (player is null) return;
        var values = new string[10];
        for (var i = 0; i < values.Length; i++) values[i] = DropLast(Take(ref data, '\t'));
        player.UserEntryUserName = values[0];
        player.UserEntryPassword = values[1];
        player.UserEntryQuiz = values[2];
        player.UserEntryAnswer = values[3];
        player.UserEntryQuiz2 = values[4];
        player.UserEntryAnswer2 = values[5];
        player.UserEntryBirthDay = values[6];
        player.UserEntryMobilePhone = values[7];
        player.UserEntryPhone = values[8];
        player.UserEntryEmail = values[9];
    }

    private void SetPlayerChangeAccountInfoRet(string data)
    {
        var code = ParseInt(Take(ref data, '/'), -1);
        if (data.Length != GetEncodeSize(AccountInfo2.PackedSize)) return;
        AccountInfo2 info;
        try { info = DeserializeAccountInfo(Decode6Bit(data)); }
        catch (FormatException) { return; }
        var player = _host.ResolvePlayObject(info.PlayObjectToken);
        if (player is null) return;
        var npc = _host.ResolveNpc(info.NpcToken);
        if (npc is null) return;
        var label = code switch
        {
            0 => "@ChangeAccountInfoOK",
            -1 => "@ChangeAccountInfo_Error_NotExists",
            -2 or -7 => "@ChangeAccountInfo_Error_Password",
            -3 => "@ChangeAccountInfo_Error_PasswordSame",
            -4 or -5 or -6 => "@ChangeAccountInfo_Error_PasswordSimple",
            -8 => "@ChangeAccountInfo_Error_UserName",
            -9 => "@ChangeAccountInfo_Error_Quiz1",
            -10 => "@ChangeAccountInfo_Error_Answer1",
            -11 => "@ChangeAccountInfo_Error_Quiz2",
            -12 => "@ChangeAccountInfo_Error_Answer2",
            -13 => "@ChangeAccountInfo_Error_MobilePhone",
            -14 => "@ChangeAccountInfo_Error_Mail",
            -15 => "@ChangeAccountInfo_Error_Quiz1Answer1Same",
            -16 => "@ChangeAccountInfo_Error_Quiz2Answer2Same",
            -17 => "@ChangeAccountInfo_Error_L2Password",
            -18 => "@ChangeAccountInfo_Error_L2PasswordSameAccount",
            -19 => "@ChangeAccountInfo_Error_L2PasswordSamePassword",
            -20 => "@ChangeAccountInfoError",
            _ => string.Empty
        };
        if (label.Length != 0)
        {
            player.ResetScriptGotoCount();
            npc.GotoLabel(player, label, false);
        }
    }

    private void NewSession(string account, string ip, int sessionId, int payment, int payMode)
    {
        var now = TickCount;
        lock (_sessionsLock)
        {
            var session = _sessions.FirstOrDefault(x => x.Account == account);
            if (session is null)
            {
                session = new IdSessionInfo();
                _sessions.Add(session);
            }
            session.Account = TruncateAnsi(account, 10);
            session.IpAddress = TruncateAnsi(ip, 15);
            session.SessionId = sessionId;
            session.Payment = payment;
            session.PayMode = payMode;
            session.SessionStatus = 0;
            session.StartTick = now;
            session.ActiveTick = now;
            session.ReferenceCount = 1;
            session.Close = false;
            session.CloseTick = now;
        }
    }

    private void DelSession(int sessionId)
    {
        string account = string.Empty;
        lock (_sessionsLock)
        {
            var index = _sessions.FindLastIndex(x => x.SessionId == sessionId);
            if (index >= 0)
            {
                account = _sessions[index].Account;
                _sessions.RemoveAt(index);
            }
        }
        if (account.Length != 0) _host.KickUser(account, sessionId);
    }

    private static int RemapPayment(int payment) => payment switch { 0 => 1, 1 => 2, 2 => 3, _ => 0 };
    private static uint TickCount => unchecked((uint)Environment.TickCount64);
    private static int ParseInt(string value, int fallback = 0) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : fallback;
    private static string DropLast(string value) => value.Length == 0 ? value : value[..^1];

    private string TruncateAnsi(string value, int maxBytes)
    {
        if (maxBytes <= 0) return string.Empty;
        var bytes = _ansiEncoding.GetBytes(value);
        return _ansiEncoding.GetString(bytes, 0, Math.Min(bytes.Length, maxBytes));
    }

    private static Encoding CreateDefaultAnsiEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            try
            {
                return Encoding.GetEncoding(
                    checked((int)GetACP()),
                    EncoderFallback.ReplacementFallback,
                    DecoderFallback.ReplacementFallback);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { }
        }
        return Encoding.Latin1;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    // HUtil32.GetValidStr3_Ex skips any leading delimiters, then takes one field.
    private static string Take(ref string source, char divider)
    {
        var start = 0;
        while (start < source.Length && source[start] == divider) start++;
        if (start >= source.Length) { source = string.Empty; return string.Empty; }
        var end = source.IndexOf(divider, start);
        if (end < 0)
        {
            var only = source[start..];
            source = string.Empty;
            return only;
        }
        var field = source[start..end];
        source = source[(end + 1)..];
        return field;
    }

    private static bool TryArrestFrame(string source, out string frame, out string remainder)
    {
        frame = string.Empty;
        remainder = source;
        var start = source.IndexOf('(');
        if (start < 0) return false;
        var end = source.IndexOf(')', start + 1);
        if (end < 0) return false;
        frame = source[(start + 1)..end];
        remainder = source[(end + 1)..];
        return true;
    }

    private static int GetEncodeSize(int size) => checked((size * 4 + 2) / 3);

    /// <summary>Delphi EDcode.EncodeBuffer N variant: unpadded 6-bit bytes shifted by 0x3c.</summary>
    public static string Encode6Bit(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty) return string.Empty;
        var chars = new char[GetEncodeSize(source.Length)];
        var input = 0;
        var output = 0;
        while (input + 3 <= source.Length)
        {
            var a = source[input++]; var b = source[input++]; var c = source[input++];
            chars[output++] = (char)(((a >> 2) & 0x3f) + 0x3c);
            chars[output++] = (char)((((a << 4) | (b >> 4)) & 0x3f) + 0x3c);
            chars[output++] = (char)((((b << 2) | (c >> 6)) & 0x3f) + 0x3c);
            chars[output++] = (char)((c & 0x3f) + 0x3c);
        }
        var remaining = source.Length - input;
        if (remaining == 1)
        {
            var a = source[input];
            chars[output++] = (char)(((a >> 2) & 0x3f) + 0x3c);
            chars[output] = (char)(((a << 4) & 0x3f) + 0x3c);
        }
        else if (remaining == 2)
        {
            var a = source[input]; var b = source[input + 1];
            chars[output++] = (char)(((a >> 2) & 0x3f) + 0x3c);
            chars[output++] = (char)((((a << 4) | (b >> 4)) & 0x3f) + 0x3c);
            chars[output] = (char)(((b << 2) & 0x3f) + 0x3c);
        }
        return new string(chars);
    }

    public static byte[] Decode6Bit(string encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        var result = new byte[encoded.Length * 3 / 4];
        var acc = 0;
        var bits = 0;
        var output = 0;
        foreach (var ch in encoded)
        {
            var v = ch - 0x3c;
            if ((uint)v >= 64) throw new FormatException("Invalid Delphi 6-bit character.");
            acc = (acc << 6) | v;
            bits += 6;
            if (bits >= 8)
            {
                bits -= 8;
                if (output < result.Length) result[output++] = (byte)(acc >> bits);
                acc &= (1 << bits) - 1;
            }
        }
        if (output != result.Length) Array.Resize(ref result, output);
        return result;
    }

    private byte[] SerializeAccountInfo(AccountInfo2 info)
    {
        var bytes = new byte[AccountInfo2.PackedSize];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, info.PlayObjectToken);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), info.NpcToken);
        var offset = 16;
        WriteShortString(bytes, ref offset, info.AccountName, 14);
        WriteShortString(bytes, ref offset, info.Password, 10);
        WriteShortString(bytes, ref offset, info.UserName, 20);
        WriteShortString(bytes, ref offset, info.BirthDay, 10);
        WriteShortString(bytes, ref offset, info.Questions1, 20);
        WriteShortString(bytes, ref offset, info.Answers1, 12);
        WriteShortString(bytes, ref offset, info.Questions2, 20);
        WriteShortString(bytes, ref offset, info.Answers2, 12);
        WriteShortString(bytes, ref offset, info.MobilePhone, 13);
        WriteShortString(bytes, ref offset, info.Mail, 40);
        WriteShortString(bytes, ref offset, info.Level2Password, 20);
        return bytes;
    }

    private AccountInfo2 DeserializeAccountInfo(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != AccountInfo2.PackedSize) throw new FormatException("Invalid TAccountInfo2 length.");
        var playObject = BinaryPrimitives.ReadInt64LittleEndian(bytes);
        var npc = BinaryPrimitives.ReadInt64LittleEndian(bytes[8..]);
        var offset = 16;
        return new AccountInfo2
        {
            PlayObjectToken = playObject, NpcToken = npc,
            AccountName = ReadShortString(bytes, ref offset, 14), Password = ReadShortString(bytes, ref offset, 10),
            UserName = ReadShortString(bytes, ref offset, 20), BirthDay = ReadShortString(bytes, ref offset, 10),
            Questions1 = ReadShortString(bytes, ref offset, 20), Answers1 = ReadShortString(bytes, ref offset, 12),
            Questions2 = ReadShortString(bytes, ref offset, 20), Answers2 = ReadShortString(bytes, ref offset, 12),
            MobilePhone = ReadShortString(bytes, ref offset, 13), Mail = ReadShortString(bytes, ref offset, 40),
            Level2Password = ReadShortString(bytes, ref offset, 20)
        };
    }

    private void WriteShortString(byte[] destination, ref int offset, string value, int capacity)
    {
        var encoded = _ansiEncoding.GetBytes(value);
        var count = Math.Min(encoded.Length, capacity);
        destination[offset++] = (byte)count;
        encoded.AsSpan(0, count).CopyTo(destination.AsSpan(offset, count));
        offset += capacity;
    }

    private string ReadShortString(ReadOnlySpan<byte> source, ref int offset, int capacity)
    {
        var count = Math.Min(source[offset++], capacity);
        var value = _ansiEncoding.GetString(source.Slice(offset, count));
        offset += capacity;
        return value;
    }

    private Dictionary<string, string> ReadIniSection(string path, string section)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var inSection = false;
        foreach (var raw in File.ReadLines(path, _ansiEncoding))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inSection = string.Equals(line[1..^1], section, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inSection) continue;
            var split = line.IndexOf('=');
            if (split > 0) values[line[..split].Trim()] = line[(split + 1)..].Trim();
        }
        return values;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Close();
        ClearSession();
        _sendGate.Dispose();
        _stop.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        Dispose();
        if (_reconnectTask is not null)
        {
            try { await _reconnectTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
    }
}
