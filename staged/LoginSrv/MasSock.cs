// Managed port of LoginSrv/MasSock.pas.
// The VCL form and JSocket server are represented by a Socket listener and host contracts.
// Protocol text uses the Delphi build's legacy ANSI code page (configurable, CP936 by default
// on the original Chinese Windows build); update-account bodies are Delphi EDcode 6-bit data.
using System.Buffers;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;

namespace GameOfGeeM2.CSharp.LoginSrv;

public static class MasSockMessageIds
{
    public const int OpenSession = 1000;
    public const int SoftOutSession = 1020;
    public const int ServerInfo = 1030;
    public const int KeepAlive = 1040;
    public const int PasswordSuccess = 1132;
    public const int GetAccountInfo = 1133;
    public const int GetAccountInfoRet = 1134;
    public const int ChangeAccountInfo = 1135;
    public const int ChangeAccountInfoRet = 1136;
    public const int Unknown = 1007;
}

/// <summary>Byte-level 6-bit decoded fixed record from Grobal2.TAccountInfo2.</summary>
public sealed class AccountInfoUpdate
{
    public long PlayObject { get; init; }
    public long Npc { get; init; }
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
    public string L2Password { get; init; } = string.Empty;
}

/// <summary>
/// The Delphi record is packed and contains ShortString fields. The built-in codec
/// uses the observed Win32 layout (218 bytes); inject a codec if the host build differs.
/// </summary>
public interface IAccountInfoUpdateCodec
{
    int RecordSize { get; }
    AccountInfoUpdate Decode(ReadOnlySpan<byte> bytes);
}

public sealed class Win32AccountInfoUpdateCodec(Encoding legacyEncoding) : IAccountInfoUpdateCodec
{
    public const int PackedRecordSize = 218;
    public int RecordSize => PackedRecordSize;

    public AccountInfoUpdate Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != PackedRecordSize) throw new ArgumentException("Wrong TAccountInfo2 size.", nameof(bytes));
        byte[] data = bytes.ToArray();
        int offset = 0;
        long playObject = ReadInt64();
        long npc = ReadInt64();
        string account = ReadShortString(14);
        string password = ReadShortString(10);
        string userName = ReadShortString(20);
        string birthday = ReadShortString(10);
        string question1 = ReadShortString(20);
        string answer1 = ReadShortString(12);
        string question2 = ReadShortString(20);
        string answer2 = ReadShortString(12);
        string mobile = ReadShortString(13);
        string mail = ReadShortString(40);
        string l2 = ReadShortString(20);
        return new AccountInfoUpdate
        {
            PlayObject = playObject, Npc = npc, AccountName = account, Password = password,
            UserName = userName, BirthDay = birthday, Questions1 = question1, Answers1 = answer1,
            Questions2 = question2, Answers2 = answer2, MobilePhone = mobile, Mail = mail,
            L2Password = l2
        };

        long ReadInt64()
        {
            long value = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(offset));
            offset += sizeof(long);
            return value;
        }

        string ReadShortString(int maxLength)
        {
            int length = Math.Min(data[offset++], maxLength);
            string value = legacyEncoding.GetString(data, offset, length);
            offset += maxLength;
            return value;
        }
    }
}

public sealed record ServerUserLimit(string ServerName, string DisplayName, int MaximumUsers);

public sealed class MasSockOptions
{
    public IPAddress BindAddress { get; init; } = IPAddress.Any;
    public int Port { get; init; } = 5600;
    public IReadOnlySet<IPAddress> AllowedServerAddresses { get; init; } = new HashSet<IPAddress>();
    public IReadOnlyList<ServerUserLimit> UserLimits { get; init; } = Array.Empty<ServerUserLimit>();
    public int ReadyServerCount { get; init; }
    public Encoding TextEncoding { get; init; } = Encoding.GetEncoding(936);
    public IAccountInfoUpdateCodec UpdateCodec { get; init; } = new Win32AccountInfoUpdateCodec(Encoding.GetEncoding(936));
    public Func<string, int> GetSessionId { get; init; } = _ => Random.Shared.Next(1, int.MaxValue);
    public Func<string, string> ResolveServerLimitName { get; init; } = name => name;
}

public interface IMasSockAccountDatabase
{
    bool GetAccount(string accountName, out AccountInfo accountInfo);
    bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField);
}

public interface IMasSockHost
{
    IMasSockAccountDatabase AccountDatabase { get; }
    bool DisableIdSamePassword { get; }
    bool DisableQuizSameAnswer { get; }
    bool DisableIdSameL2Password { get; }
    bool DisableL2SamePassword { get; }
    bool DisablePasswordSameCharacter { get; }
    bool DisablePasswordAllNumbers { get; }
    bool DisablePasswordAllLetters { get; }
    IReadOnlyList<string> DisabledPasswordFragments { get; }
    void CloseUser(string serverName, string accountName, int sessionId);
    void Log(string message);
}

/// <summary>A connected game server and its source-compatible status fields.</summary>
public sealed class MasSockServerInfo
{
    internal MasSockServerInfo(Socket socket, IPAddress remoteAddress)
    { Socket = socket; RemoteAddress = remoteAddress; }
    internal Socket Socket { get; }
    internal SemaphoreSlim SendLock { get; } = new(1, 1);
    internal StringBuilder ReceiveText { get; } = new();
    public string ServerName { get; internal set; } = string.Empty;
    public int ServerIndex { get; internal set; }
    public int OnlineCount { get; internal set; }
    public uint KeepAliveTick { get; internal set; }
    public IPAddress RemoteAddress { get; }
    public bool IsConnected => Socket.Connected;
}

/// <summary>
/// LoginSrv game-center socket service. Call StartAsync to begin accepting sockets;
/// connections are admitted only when their remote IPv4 address is in the allow-list.
/// </summary>
public sealed class MasSockService : IAsyncDisposable
{
    private readonly MasSockOptions _options;
    private readonly IMasSockHost _host;
    private readonly object _gate = new();
    private readonly List<MasSockServerInfo> _servers = new();
    private readonly CancellationTokenSource _stop = new();
    private Socket? _listener;
    private Task? _acceptTask;
    private int _disposed;

    public MasSockService(MasSockOptions options, IMasSockHost host)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        if (options.Port is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(options.Port));
        if (options.UpdateCodec.RecordSize <= 0) throw new ArgumentException("Invalid account update codec.", nameof(options));
    }

    public IReadOnlyList<MasSockServerInfo> Servers { get { lock (_gate) return _servers.ToArray(); } }
    public IPEndPoint? LocalEndPoint => _listener?.LocalEndPoint as IPEndPoint;
    public event Action<MasSockServerInfo>? ServerConnected;
    public event Action<MasSockServerInfo>? ServerDisconnected;
    public event Action<int>? OnlineCountChanged;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_listener is not null) return;
        var listener = new Socket(_options.BindAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Bind(new IPEndPoint(_options.BindAddress, _options.Port));
        listener.Listen(128);
        _listener = listener;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        _acceptTask = AcceptLoopAsync(linked.Token);
        _host.Log($"游戏中心服务启动成功({_options.BindAddress}:{_options.Port})...");
        await Task.CompletedTask;
    }

    public bool CheckReadyServers()
    { lock (_gate) return _servers.Count >= _options.ReadyServerCount; }

    public int GetOnlineHumCount()
    { lock (_gate) return _servers.Where(s => s.ServerIndex != 99).Sum(s => s.OnlineCount); }

    public bool IsNotUserFull(string serverName)
    {
        ServerUserLimit? limit = FindLimit(serverName);
        if (limit is null) return true;
        return GetLimitCurrentCount(limit.ServerName) <= limit.MaximumUsers;
    }

    public int ServerStatus(string serverName)
    {
        lock (_gate)
        {
            if (!_servers.Any(s => s.ServerIndex != 99 && s.ServerName == serverName)) return 0;
        }
        ServerUserLimit? limit = FindLimit(serverName);
        if (limit is null) return 0;
        int current = GetLimitCurrentCount(limit.ServerName);
        int max = limit.MaximumUsers;
        if (current <= max / 2) return 1;
        if (current <= max - max / 5) return 2;
        if (current < max) return 3;
        if (current >= max) return 4;
        return 0;
    }

    public async Task SendServerMsgAsync(ushort ident, string serverName, string message,
        CancellationToken cancellationToken = default)
    {
        string target = _options.ResolveServerLimitName(serverName);
        string frame = $"({ident.ToString(CultureInfo.InvariantCulture)}/{message})";
        await BroadcastAsync(frame, s => target.Length == 0 || s.ServerName.Length == 0 ||
            string.Equals(s.ServerName, target, StringComparison.OrdinalIgnoreCase) || s.ServerIndex == 99,
            cancellationToken).ConfigureAwait(false);
    }

    public Task SendServerMsgAAsync(ushort ident, string message, CancellationToken cancellationToken = default) =>
        BroadcastAsync($"({ident.ToString(CultureInfo.InvariantCulture)}/{message})", _ => true, cancellationToken);

    public Task StopAsync()
    {
        _stop.Cancel();
        try { _listener?.Dispose(); } catch { }
        _listener = null;
        lock (_gate)
        {
            foreach (MasSockServerInfo server in _servers.ToArray()) RemoveServerLocked(server);
        }
        return _acceptTask ?? Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await StopAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        Socket? listener = _listener;
        if (listener is null) return;
        while (!cancellationToken.IsCancellationRequested)
        {
            Socket socket;
            try { socket = await listener.AcceptAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException ex) { _host.Log($"MasSock accept: {ex.Message}"); continue; }

            IPAddress remote = ((IPEndPoint)socket.RemoteEndPoint!).Address.MapToIPv4();
            if (!_options.AllowedServerAddresses.Contains(remote))
            {
                _host.Log("非法地址连接:" + remote);
                socket.Dispose();
                continue;
            }
            var info = new MasSockServerInfo(socket, remote);
            lock (_gate) _servers.Add(info);
            ServerConnected?.Invoke(info);
            _ = ReceiveLoopAsync(info, cancellationToken);
        }
    }

    private async Task ReceiveLoopAsync(MasSockServerInfo server, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
        try
        {
            while (!cancellationToken.IsCancellationRequested && server.Socket.Connected)
            {
                int count = await server.Socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken).ConfigureAwait(false);
                if (count == 0) break;
                string text = _options.TextEncoding.GetString(buffer, 0, count);
                IReadOnlyList<string> frames;
                lock (server.ReceiveText)
                {
                    server.ReceiveText.Append(text);
                    frames = MasSockFrameParserPolicy.Drain(server.ReceiveText);
                }
                foreach (string payload in frames)
                {
                    try { await ProcessMessageAsync(server, payload, cancellationToken).ConfigureAwait(false); }
                    catch (Exception ex) { _host.Log("TFrmMasSoc.MSocketClientRead: " + ex.Message); }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException ex) { _host.Log("MasSock receive: " + ex.Message); }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            lock (_gate) RemoveServerLocked(server);
        }
    }

    private async Task ProcessMessageAsync(MasSockServerInfo server, string payload, CancellationToken cancellationToken)
    {
        string rest = payload;
        string codeText = TakeToken(ref rest, '/');
        int code = ParseInt(codeText, -1);
        switch (code)
        {
            case MasSockMessageIds.SoftOutSession:
            {
                string account = TakeToken(ref rest, '/');
                int sessionId = ParseInt(rest, 0);
                _host.CloseUser(server.ServerName, account, sessionId);
                break;
            }
            case MasSockMessageIds.ServerInfo:
            {
                server.ServerName = TakeToken(ref rest, '/');
                server.ServerIndex = ParseInt(TakeToken(ref rest, '/'), 0);
                server.OnlineCount = ParseInt(TakeToken(ref rest, '/'), 0);
                server.KeepAliveTick = Tick32();
                SortServerList(server);
                int current = GetOnlineHumCount();
                OnlineCountChanged?.Invoke(current);
                await SendServerMsgAAsync(MasSockMessageIds.KeepAlive,
                    current.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
                break;
            }
            case MasSockMessageIds.Unknown:
                await SendServerMsgAAsync(MasSockMessageIds.Unknown, rest, cancellationToken).ConfigureAwait(false);
                break;
            case MasSockMessageIds.PasswordSuccess:
            {
                string account = rest;
                int sessionId = _options.GetSessionId(account);
                string body = string.Join('/', account, sessionId.ToString(CultureInfo.InvariantCulture), "1", "5", server.RemoteAddress.ToString());
                await SendServerMsgAsync(MasSockMessageIds.OpenSession, server.ServerName, body, cancellationToken).ConfigureAwait(false);
                break;
            }
            case MasSockMessageIds.GetAccountInfo:
            {
                string account = TakeToken(ref rest, '/');
                if (account.Length == 0 || !_host.AccountDatabase.GetAccount(account, out AccountInfo accountInfo)) break;
                string body = rest + " /" + accountInfo.UserName + " \t" + accountInfo.Password + " \t" +
                    accountInfo.Questions1 + " \t" + accountInfo.Answers1 + " \t" +
                    accountInfo.Questions2 + " \t" + accountInfo.Answers2 + " \t" +
                    accountInfo.BirthDay + " \t" + accountInfo.MobilePhone + " \t" + accountInfo.Phone + " \t" + accountInfo.Mail + " \t";
                await SendServerMsgAsync(MasSockMessageIds.GetAccountInfoRet, server.ServerName, body, cancellationToken).ConfigureAwait(false);
                break;
            }
            case MasSockMessageIds.ChangeAccountInfo:
                await ChangeAccountInfoAsync(server, rest, cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private async Task ChangeAccountInfoAsync(MasSockServerInfo server, string encoded, CancellationToken cancellationToken)
    {
        byte[] decoded = EDcode.DecodeString(_options.TextEncoding.GetBytes(encoded));
        if (decoded.Length != _options.UpdateCodec.RecordSize) return;
        AccountInfoUpdate update;
        try { update = _options.UpdateCodec.Decode(decoded); }
        catch (Exception ex) { _host.Log("TFrmMasSoc.DecodeAccountInfo: " + ex.Message); return; }

        if (!_host.AccountDatabase.GetAccount(update.AccountName, out AccountInfo account))
        {
            await SendChangeResult(server, -1, encoded, cancellationToken).ConfigureAwait(false);
            return;
        }

        int error = ValidateAccountInfo(update, account);
        if (error == 0)
        {
            account.Password = update.Password;
            account.UserName = update.UserName;
            account.BirthDay = update.BirthDay;
            account.Questions1 = update.Questions1;
            account.Answers1 = update.Answers1;
            account.Questions2 = update.Questions2;
            account.Answers2 = update.Answers2;
            account.MobilePhone = update.MobilePhone;
            account.Mail = update.Mail;
            account.L2Password = update.L2Password;
            if (!_host.AccountDatabase.UpdateAccount(account, AccountUpdateField.AllField)) error = -20;
        }
        await SendChangeResult(server, error, encoded, cancellationToken).ConfigureAwait(false);
    }

    private int ValidateAccountInfo(AccountInfoUpdate u, AccountInfo existing)
    {
        int error = 0;
        if (u.Password.Length < 3 || !ValidString(u.Password)) error = -2;
        else if (_host.DisableIdSamePassword && Eq(u.AccountName, u.Password)) error = -3;
        else if (_host.DisablePasswordSameCharacter && u.Password.Length > 0 && u.Password.All(c => c == u.Password[0])) error = -4;
        else if (_host.DisablePasswordAllNumbers && u.Password.Length > 0 && u.Password.All(char.IsAsciiDigit)) error = -5;
        else if (_host.DisablePasswordAllLetters && u.Password.Length > 0 && u.Password.All(char.IsAsciiLetter)) error = -6;
        else if (_host.DisabledPasswordFragments.Any(fragment => fragment.Length > 0 && u.Password.Contains(fragment, StringComparison.Ordinal))) error = -7;
        if (error != 0) return error;

        if (!ValidString(u.UserName)) return -8;
        if (!ValidString(u.Questions1)) return -9;
        if (!ValidString(u.Answers1)) return -10;
        if (!ValidString(u.Questions2)) return -11;
        if (!ValidString(u.Answers2)) return -12;
        if (!ValidString(u.MobilePhone) || u.MobilePhone.Any(c => !char.IsAsciiDigit(c))) return -13;
        if (!ValidString2(u.Mail)) return -14;
        if (_host.DisableQuizSameAnswer && Eq(u.Questions1, u.Answers1)) return -15;
        if (_host.DisableQuizSameAnswer && Eq(u.Questions2, u.Answers2)) return -16;
        if (!ValidString(u.L2Password)) return -17;
        if (u.L2Password.Length > 0 && _host.DisableIdSameL2Password && Eq(existing.AccountName, u.L2Password)) return -18;
        if (u.L2Password.Length > 0 && _host.DisableL2SamePassword && Eq(u.Password, u.L2Password)) return -19;
        return 0;
    }

    private Task SendChangeResult(MasSockServerInfo server, int error, string encoded, CancellationToken token) =>
        SendServerMsgAsync(MasSockMessageIds.ChangeAccountInfoRet, server.ServerName,
            error.ToString(CultureInfo.InvariantCulture) + "/" + encoded, token);

    private async Task BroadcastAsync(string frame, Func<MasSockServerInfo, bool> predicate, CancellationToken token)
    {
        byte[] data = _options.TextEncoding.GetBytes(frame);
        MasSockServerInfo[] servers;
        lock (_gate) servers = _servers.Where(s => s.Socket.Connected && predicate(s)).ToArray();
        foreach (MasSockServerInfo server in servers)
        {
            await server.SendLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                int sent = 0;
                while (sent < data.Length)
                    sent += await server.Socket.SendAsync(data.AsMemory(sent), SocketFlags.None, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                _host.Log("TFrmMasSoc.SendServerMsg: " + ex.Message);
                try { server.Socket.Dispose(); } catch { }
            }
            finally { server.SendLock.Release(); }
        }
    }

    private void SortServerList(MasSockServerInfo item)
    {
        lock (_gate)
        {
            int old = _servers.IndexOf(item);
            if (old < 0) return;
            _servers.RemoveAt(old);
            for (int i = 0; i < _servers.Count; i++)
            {
                MasSockServerInfo candidate = _servers[i];
                if (!string.Equals(candidate.ServerName, item.ServerName, StringComparison.Ordinal))
                    continue;

                // Match SortServerList's source ordering. It inserts before the first
                // lower same-name index (descending index order); if an equal/higher
                // entry comes first, it searches the rest of that group for a lower
                // index and inserts immediately before it.
                if (candidate.ServerIndex < item.ServerIndex)
                {
                    _servers.Insert(i, item);
                    return;
                }

                int insert = i + 1;
                for (int j = insert; j < _servers.Count; j++)
                {
                    MasSockServerInfo later = _servers[j];
                    if (string.Equals(later.ServerName, item.ServerName, StringComparison.Ordinal) &&
                        later.ServerIndex < item.ServerIndex)
                    {
                        _servers.Insert(j, item);
                        for (int k = j + 1; k < _servers.Count; k++)
                        {
                            MasSockServerInfo duplicateCandidate = _servers[k];
                            if (string.Equals(duplicateCandidate.ServerName, item.ServerName, StringComparison.Ordinal) &&
                                duplicateCandidate.ServerIndex == item.ServerIndex)
                            {
                                _servers.RemoveAt(k);
                                break;
                            }
                        }
                        return;
                    }
                    insert = j + 1;
                }

                _servers.Insert(insert, item);
                return;
            }
            _servers.Add(item);
        }
    }

    private int GetLimitCurrentCount(string name)
    {
        lock (_gate) return _servers.Where(s => s.ServerIndex != 99 && s.ServerName == name).Sum(s => s.OnlineCount);
    }

    private ServerUserLimit? FindLimit(string serverName) => _options.UserLimits.FirstOrDefault(l => l.ServerName == serverName);

    private void RemoveServerLocked(MasSockServerInfo server)
    {
        if (!_servers.Remove(server)) return;
        try { server.Socket.Dispose(); } catch { }
        server.SendLock.Dispose();
        ServerDisconnected?.Invoke(server);
    }

    private static string TakeToken(ref string value, char delimiter)
    {
        int i = 0;
        while (i < value.Length && value[i] == delimiter) i++;
        if (i > 0) value = value[i..];
        int end = value.IndexOf(delimiter);
        if (end < 0) { string last = value; value = string.Empty; return last; }
        string token = value[..end];
        value = value[(end + 1)..];
        return token;
    }

    // SysUtils.StrToIntDef (used by MasSock.pas) accepts Delphi's `$` hexadecimal
    // notation as well as decimal text. Keep decimal formatting and its fallback intact.
    private static int ParseInt(string value, int fallback)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            return parsed;
        if (value.StartsWith('$') && value.Length > 1 &&
            int.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out parsed))
            return parsed;
        return fallback;
    }
    private static uint Tick32() => unchecked((uint)Environment.TickCount64);
    private static bool Eq(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static bool ValidString(string value) => value.IndexOfAny(['/', '@', '$', '<', '>']) < 0;
    private static bool ValidString2(string value) => value.IndexOfAny(['/', '$', '<', '>']) < 0;

}
