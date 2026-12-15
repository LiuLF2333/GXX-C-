using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using LoginGateEDcode = GameOfGeeM2.CSharp.LoginGate.EDcode;

namespace GameOfGeeM2.CSharp.LoginSrv;

public sealed record LoginSrvGateRoute(string Address, int Port, bool Enabled);
public sealed record LoginSrvRoute(string ServerName, string Title, string RemoteAddress, string PublicAddress,
    IReadOnlyList<LoginSrvGateRoute> Gates)
{
    public int SelectedGateIndex { get; set; }
}

/// <summary>
/// Managed LoginSrv GSocket path for gateway open/send/close frames, protocol certification,
/// ID/password authentication, session issuance, and select-server routing. This follows the
/// corresponding LMain.pas handlers and keeps unsupported account commands out of the success
/// path. Each accepted gateway must be listed in !ServerAddr.txt.
/// </summary>
public sealed class LoginSrvGateService : IAsyncDisposable
{
    private const int DefBlockSize = 22;
    private const ushort CmSelectServer = 104;
    private const ushort CmProtocol = 2000;
    private const ushort CmIdPassword = 2001;
    private const ushort SmCertificationSuccess = 500;
    private const ushort SmCertificationFail = 501;
    private const ushort SmPasswordFail = 503;
    private const ushort SmStartFail = 526;
    private const ushort SmPasswordOkSelectServer = 529;
    private const ushort SmSelectServerOk = 530;
    private const ushort SmCheckIsMySelfServer = 8889;
    private const ushort SsOpenSession = 1000;
    private const ushort SsCloseSession = 1010;
    private const int CurrentVersionDate = 20100705;

    private readonly IPAddress _bindAddress;
    private readonly int _port;
    private readonly IReadOnlySet<IPAddress> _allowedGatewayAddresses;
    private readonly SqliteAccountDB _database;
    private readonly MasSockService _mas;
    private readonly LSShare.TConfig _config;
    private readonly IReadOnlyList<LoginSrvRoute> _routes;
    private readonly Encoding _encoding;
    private readonly Action<string> _log;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly object _stateGate = new();
    private readonly Dictionary<Socket, GatewayConnection> _gateways = new();
    private readonly List<LoginUser> _sessions = new();
    private Task? _acceptTask;
    private int _nextSocketId;
    private int _disposed;

    public LoginSrvGateService(IPAddress bindAddress, int port, IReadOnlySet<IPAddress> allowedGatewayAddresses,
        SqliteAccountDB database, MasSockService mas, LSShare.TConfig config,
        IReadOnlyList<LoginSrvRoute> routes, Encoding legacyEncoding, Action<string> log)
    {
        _bindAddress = bindAddress ?? throw new ArgumentNullException(nameof(bindAddress));
        if (port is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        _port = port;
        _allowedGatewayAddresses = allowedGatewayAddresses ?? throw new ArgumentNullException(nameof(allowedGatewayAddresses));
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _mas = mas ?? throw new ArgumentNullException(nameof(mas));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _routes = routes ?? throw new ArgumentNullException(nameof(routes));
        _encoding = legacyEncoding ?? throw new ArgumentNullException(nameof(legacyEncoding));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _listener = new TcpListener(_bindAddress, _port);
    }

    public IPEndPoint? LocalEndPoint => _listener.LocalEndpoint as IPEndPoint;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_acceptTask is not null) return Task.CompletedTask;
        _listener.Start(128);
        _acceptTask = AcceptLoopAsync(cancellationToken);
        return Task.CompletedTask;
    }

    public void CloseAccountSession(string serverName, string accountName, int sessionId)
    {
        string targetServerName = serverName;
        lock (_stateGate)
        {
            LoginUser? session = _sessions.LastOrDefault(s => s.SessionId == sessionId &&
                string.Equals(s.AccountName, accountName, StringComparison.OrdinalIgnoreCase) && !s.Kicked);
            if (session is not null)
            {
                targetServerName = session.ServerName;
                _sessions.Remove(session);
                session.Gate.Users.Remove(session.SocketId);
            }
        }
        _ = _mas.SendServerMsgAsync(SsCloseSession, targetServerName, accountName + "/" + sessionId.ToString(CultureInfo.InvariantCulture));
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        try { _listener.Stop(); } catch { }
        Socket[] sockets;
        lock (_stateGate) sockets = _gateways.Keys.ToArray();
        foreach (Socket socket in sockets) try { socket.Dispose(); } catch { }
        if (_acceptTask is not null)
        {
            try { await _acceptTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        lock (_stateGate)
        {
            _gateways.Clear();
            _sessions.Clear();
        }
        _stop.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        while (!linked.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(linked.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (linked.IsCancellationRequested) { break; }
            catch (SocketException ex) { _log("Login Gate accept: " + ex.Message); continue; }

            IPAddress remote = ((IPEndPoint)client.Client.RemoteEndPoint!).Address.MapToIPv4();
            if (!_allowedGatewayAddresses.Contains(remote))
            {
                _log("拒绝未授权网关连接: " + remote);
                client.Dispose();
                continue;
            }

            GatewayConnection? gateway = null;
            lock (_stateGate)
            {
                if (_gateways.Count < _config.GateList.Length)
                {
                    gateway = new GatewayConnection(client, Interlocked.Increment(ref _nextSocketId).ToString(CultureInfo.InvariantCulture), remote.ToString());
                    _gateways.Add(client.Client, gateway);
                }
            }
            if (gateway is null)
            {
                client.Dispose();
                _log("登录网关连接已满: " + remote);
                continue;
            }
            _log("登录网关连接成功: " + remote);
            _ = ReceiveLoopAsync(gateway, linked.Token);
        }
    }

    private async Task ReceiveLoopAsync(GatewayConnection gate, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[8192];
        try
        {
            NetworkStream stream = gate.Client.GetStream();
            while (!cancellationToken.IsCancellationRequested)
            {
                int count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (count == 0) break;
                gate.OuterPending.Append(_encoding.GetString(buffer, 0, count));
                foreach (string frame in DrainFrames(gate.OuterPending, '%', '$'))
                    await ProcessGatewayFrameAsync(gate, frame, cancellationToken).ConfigureAwait(false);
                if (gate.OuterPending.Length > 1_048_576)
                    throw new InvalidDataException("Login Gate receive buffer exceeded 1 MiB without a complete frame.");
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException ex) { _log("Login Gate connection: " + ex.Message); }
        catch (SocketException ex) { _log("Login Gate connection: " + ex.Message); }
        catch (Exception ex) { _log("Login Gate frame: " + ex.Message); }
        finally
        {
            lock (_stateGate)
            {
                _gateways.Remove(gate.Client.Client);
                foreach (LoginUser user in gate.Users.Values.ToArray()) RemoveUserLocked(user);
            }
            try { gate.Client.Dispose(); } catch { }
            _log("登录网关连接断开: " + gate.RemoteAddress);
        }
    }

    private async Task ProcessGatewayFrameAsync(GatewayConnection gate, string frame, CancellationToken token)
    {
        if (frame.Length == 0) return;
        char operation = frame[0];
        string rest = frame[1..];
        switch (operation)
        {
            case '-':
                await SendRawAsync(gate, "%++$", token).ConfigureAwait(false);
                gate.KeepAliveTick = Tick32();
                return;
            case 'S':
                if (rest.StartsWith("127.0.0.", StringComparison.Ordinal))
                    gate.GateAddress = MapPublicGateAddress(rest);
                return;
            case 'O':
            {
                (string socketId, string addressData) = TakeToken(rest, '/');
                (string gateAddress, string userAddress) = TakeToken(addressData, '/');
                if (gateAddress.Length == 0) gateAddress = gate.GateAddress;
                var user = new LoginUser(gate, socketId, userAddress.Length == 0 ? gate.RemoteAddress : userAddress, gateAddress);
                lock (_stateGate)
                {
                    if (gate.Users.TryGetValue(socketId, out LoginUser? existing)) RemoveUserLocked(existing);
                    gate.Users[socketId] = user;
                }
                _log("登录用户连接: " + user.UserAddress + " / " + gateAddress);
                return;
            }
            case 'A':
            {
                (string socketId, string data) = TakeToken(rest, '/');
                LoginUser? user;
                lock (_stateGate) gate.Users.TryGetValue(socketId, out user);
                if (user is null) return;
                user.Pending.Append(data);
                foreach (string message in DrainFrames(user.Pending, '#', '!'))
                    await ProcessUserMessageAsync(user, message, token).ConfigureAwait(false);
                if (user.Pending.Length > 65536) user.Pending.Clear(); // Delphi caps each user receive string at 4069 bytes.
                return;
            }
            case 'X':
                lock (_stateGate)
                    if (gate.Users.TryGetValue(rest, out LoginUser? closing)) RemoveUserLocked(closing);
                gate.Users.Remove(rest);
                return;
            default:
                _log("忽略未知 LoginSrv 网关消息: " + operation);
                return;
        }
    }

    private async Task ProcessUserMessageAsync(LoginUser user, string message, CancellationToken token)
    {
        // LoginGate prepends the '#' frame route byte '1' before TDefaultMessage;
        // LMain.DecodeUserData removes the '#' delimiter, then drops that route byte.
        if (message.Length < DefBlockSize + 1) return;
        message = message[1..];
        var bytes = Encoding.ASCII.GetBytes(message);
        LoginGateEDcode.DefaultMessage command;
        try { command = LoginGateEDcode.DecodeMessage(bytes.AsSpan(0, DefBlockSize)); }
        catch (Exception ex) { _log("LoginSrv protocol decode: " + ex.Message); return; }
        byte[] data = bytes.AsSpan(DefBlockSize).ToArray();
        switch (command.Ident)
        {
            case CmProtocol:
                await SendCommandAsync(user, command.Recog < CurrentVersionDate ? SmCertificationFail : SmCertificationSuccess, 0, token: token).ConfigureAwait(false);
                break;
            case CmIdPassword:
                await LoginAsync(user, data, token).ConfigureAwait(false);
                // The source sends this compatibility marker after every CM_IDPASSWORD.
                await SendCommandAsync(user, SmCheckIsMySelfServer, 0, token: token).ConfigureAwait(false);
                break;
            case CmSelectServer:
                await SelectServerAsync(user, data, token).ConfigureAwait(false);
                break;
            default:
                _log($"当前迁移的 LoginSrv 暂不处理消息 {command.Ident}，没有回传成功响应。");
                break;
        }
    }

    private async Task LoginAsync(LoginUser user, byte[] encodedData, CancellationToken token)
    {
        string decoded;
        try { decoded = DecodeLegacyString(encodedData); }
        catch (Exception ex) { _log("LoginSrv credential decode: " + ex.Message); return; }
        (string accountName, string rest) = TakeToken(decoded, '/');
        (string password, string loginMac) = TakeToken(rest, '/');
        accountName = RemoveNullTail(accountName);
        password = RemoveNullTail(password);
        loginMac = RemoveNullTail(loginMac);

        if (accountName.Length == 0 || !_database.GetAccount(accountName, out AccountInfo account) || account.IsDisable)
        {
            await SendCommandAsync(user, SmPasswordFail, -1, token: token).ConfigureAwait(false);
            return;
        }

        uint now = Tick32();
        if (_config.boUnLockAccount && account.ErrorCount >= 5 &&
            unchecked(now - account.LastActionTick) >= unchecked((uint)(_config.dwUnLockAccountTime * 60 * 1000)))
        {
            account.ErrorCount = 0;
            account.LastActionTick = unchecked(now - 70_000u);
        }
        if (account.ErrorCount >= 5 && unchecked(now - account.LastActionTick) <= 60_000)
        {
            account.LastActionTick = now;
            _database.UpdateAccount(account, AccountUpdateField.PartField);
            await SendCommandAsync(user, SmPasswordFail, -2, token: token).ConfigureAwait(false);
            return;
        }

        if (!string.Equals(account.Password, password, StringComparison.Ordinal))
        {
            account.ErrorCount++;
            account.LastActionTick = now;
            _database.UpdateAccount(account, AccountUpdateField.PartField);
            await SendCommandAsync(user, SmPasswordFail, -1, token: token).ConfigureAwait(false);
            return;
        }

        user.AccountName = accountName;
        user.Password = password;
        user.SessionId = LSShare.GetSessionID();
        user.LoginMac = loginMac;
        user.PayCost = true;
        int accountCost = _config.AccountCostList.TryGetValue(accountName, out int idCost) ? idCost : 0;
        int ipCost = _config.IPaddrCostList.TryGetValue(user.UserAddress, out int foundIpCost) ? foundIpCost : 0;
        user.IdDay = accountCost & 0xffff;
        user.IdHour = (int)((uint)accountCost >> 16);
        user.IpDay = ipCost & 0xffff;
        user.IpHour = (int)((uint)ipCost >> 16);
        user.LoginTick = now;
        user.ProtocolCertified = false;
        user.SelectedServer = false;

        account.LoginDate = SqliteAccountDB.Date2MyDate(DateTime.Now);
        account.LoginIP = Ipv4ToNetworkOrder(user.UserAddress);
        bool needsProfileUpdate = (string.IsNullOrEmpty(account.UserName) || string.IsNullOrEmpty(account.Questions2)) && !_config.boNewLoginDlg;
        if (needsProfileUpdate) account.ErrorCount = 0;
        _database.UpdateAccount(account, AccountUpdateField.PartField);

        LoginUser? duplicate;
        lock (_stateGate)
        {
            duplicate = _sessions.LastOrDefault(s => string.Equals(s.AccountName, accountName, StringComparison.OrdinalIgnoreCase) && !s.Kicked);
            if (duplicate is not null) duplicate.Kicked = true;
            else _sessions.Add(user);
        }
        if (duplicate is not null)
        {
            await _mas.SendServerMsgAsync(SsCloseSession, duplicate.ServerName,
                duplicate.AccountName + "/" + duplicate.SessionId.ToString(CultureInfo.InvariantCulture), token).ConfigureAwait(false);
            _ = RemoveKickedSessionAfterSourceGracePeriodAsync(duplicate);
            await SendCommandAsync(user, SmPasswordFail, -3, token: token).ConfigureAwait(false);
            return;
        }

        if (needsProfileUpdate)
        {
            byte[] profile = PackUpdateRecords(account);
            await SendCommandAsync(user, 531, 0, data: LoginGateEDcode.EncodeString(profile), token: token).ConfigureAwait(false);
        }

        string serverList = string.Concat(_config.ServerNameList.Select(name => name + "/" + _mas.ServerStatus(name).ToString(CultureInfo.InvariantCulture) + "/"));
        int wireCost = user.PayCost ? accountCost : 0;
        await SendCommandAsync(user, SmPasswordOkSelectServer, wireCost, unchecked((ushort)user.IpDay),
            unchecked((ushort)user.IpHour), unchecked((ushort)_config.ServerNameList.Count),
            LoginGateEDcode.EncodeString(_encoding.GetBytes(serverList)), token).ConfigureAwait(false);
        _log("账号登录成功: " + accountName + " / " + user.UserAddress);
    }

    private async Task SelectServerAsync(LoginUser user, byte[] encodedData, CancellationToken token)
    {
        string serverName = RemoveNullTail(DecodeLegacyString(encodedData));
        if (user.AccountName.Length == 0 || user.SelectedServer || serverName.Length == 0 || !IsSessionActive(user)) return;
        LoginSrvGateRoute? selected = null;
        lock (_stateGate)
        {
            LoginSrvRoute? route = _routes.FirstOrDefault(candidate => candidate.ServerName == serverName &&
                candidate.PublicAddress == user.Gate.GateAddress);
            if (route is not null && TrySelectGate(route, out LoginSrvGateRoute chosen)) selected = chosen;
        }
        if (selected is null)
        {
            await SendCommandAsync(user, SmStartFail, 0, token: token).ConfigureAwait(false);
            return;
        }
        if (!_mas.IsNotUserFull(serverName))
        {
            await SendCommandAsync(user, SmStartFail, 0, token: token).ConfigureAwait(false);
            return;
        }

        string address = _config.boDynamicIPMode ? user.GateAddress : selected.Address;
        int payMode = user.IdDay > 0 ? 1 : 5;
        if (user.IdHour > 0) payMode = 2;
        if (user.IpHour > 0) payMode = 4;
        if (user.IpDay > 0) payMode = 3;
        user.SelectedServer = true;
        user.ServerName = serverName;
        await _mas.SendServerMsgAsync(SsOpenSession, serverName,
            string.Join('/', user.AccountName, user.SessionId.ToString(CultureInfo.InvariantCulture), user.PayCost ? "1" : "0",
                payMode.ToString(CultureInfo.InvariantCulture), user.UserAddress), token).ConfigureAwait(false);
        string payload = string.Join('/', address, selected.Port.ToString(CultureInfo.InvariantCulture),
            user.SessionId.ToString(CultureInfo.InvariantCulture), user.AccountName);
        await SendCommandAsync(user, SmSelectServerOk, user.SessionId, data: LoginGateEDcode.EncodeString(_encoding.GetBytes(payload)), token: token).ConfigureAwait(false);
    }

    private bool TrySelectGate(LoginSrvRoute route, out LoginSrvGateRoute selected)
    {
        selected = null!;
        for (int n = route.SelectedGateIndex + 1; n < route.Gates.Count; n++)
        {
            if (!route.Gates[n].Enabled || string.IsNullOrWhiteSpace(route.Gates[n].Address)) continue;
            route.SelectedGateIndex = n;
            selected = route.Gates[n];
            return true;
        }
        for (int n = 0; n < Math.Min(route.SelectedGateIndex, route.Gates.Count); n++)
        {
            if (!route.Gates[n].Enabled || string.IsNullOrWhiteSpace(route.Gates[n].Address)) continue;
            route.SelectedGateIndex = n;
            selected = route.Gates[n];
            return true;
        }
        // Delphi route selection begins at the current index and searches indices after it,
        // then wraps before it. Index zero is the first valid default, so allow it on first use.
        if (route.SelectedGateIndex == 0 && route.Gates.Count > 0 && route.Gates[0].Enabled)
        {
            selected = route.Gates[0];
            return true;
        }
        return false;
    }

    private bool IsSessionActive(LoginUser user)
    { lock (_stateGate) return _sessions.Contains(user) && !user.Kicked; }

    private async Task RemoveKickedSessionAfterSourceGracePeriodAsync(LoginUser session)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(2), _stop.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { return; }
        lock (_stateGate) _sessions.Remove(session);
    }

    private byte[] PackUpdateRecords(AccountInfo account)
    {
        var record = new List<byte>(250);
        AddShortString(account.AccountName, 10);
        AddShortString(account.Password, 10);
        AddShortString(account.UserName, 20);
        AddShortString(account.IDCard, 14);
        AddShortString(account.Phone, 14);
        AddShortString(account.Questions1, 20);
        AddShortString(account.Answers1, 12);
        AddShortString(account.Mail, 40);
        AddShortString(string.Empty, 10); // TUserEntry.sRandCode
        AddShortString(account.Questions2, 20);
        AddShortString(account.Answers2, 12);
        AddShortString(account.BirthDay, 10);
        AddShortString(account.MobilePhone, 13);
        AddShortString(account.Memo, 20);
        AddShortString(account.L2Password, 20);
        return record.ToArray();

        void AddShortString(string value, int maximumLength)
        {
            byte[] bytes = _encoding.GetBytes(value ?? string.Empty);
            int length = Math.Min(bytes.Length, maximumLength);
            record.Add((byte)length);
            record.AddRange(bytes.AsSpan(0, length).ToArray());
            if (length < maximumLength) record.AddRange(new byte[maximumLength - length]);
        }
    }

    private async Task SendCommandAsync(LoginUser user, ushort identifier, long recognition, ushort param = 0,
        ushort tag = 0, ushort series = 0, byte[]? data = null, CancellationToken token = default)
    {
        byte[] command = LoginGateEDcode.EncodeMessage(new LoginGateEDcode.DefaultMessage(recognition, identifier, param, tag, series));
        byte[] combined = data is null ? command : [.. command, .. data];
        string commandText = Encoding.ASCII.GetString(combined);
        await SendRawAsync(user.Gate, $"%{user.SocketId}/#{commandText}!$", token).ConfigureAwait(false);
    }

    private static async Task SendRawAsync(GatewayConnection gate, string text, CancellationToken token)
    {
        byte[] data = Encoding.ASCII.GetBytes(text);
        await gate.SendLock.WaitAsync(token).ConfigureAwait(false);
        try { await gate.Client.GetStream().WriteAsync(data, token).ConfigureAwait(false); }
        finally { gate.SendLock.Release(); }
    }

    private string MapPublicGateAddress(string address)
    {
        foreach (LoginSrvRoute route in _routes)
            if (string.Equals(route.RemoteAddress, address, StringComparison.Ordinal)) return route.PublicAddress;
        return address;
    }

    private void RemoveUserLocked(LoginUser user)
    {
        user.Gate.Users.Remove(user.SocketId);
        if (!user.SelectedServer) _sessions.Remove(user);
    }

    private static string DecodeLegacyString(ReadOnlySpan<byte> data)
    {
        byte[] decoded = LoginGateEDcode.DecodeString(data);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback).GetString(decoded);
    }

    private static string RemoveNullTail(string text)
    {
        int nullIndex = text.IndexOf('\0');
        return nullIndex < 0 ? text : text[..nullIndex];
    }

    private static (string Token, string Remainder) TakeToken(string text, char delimiter)
    {
        int at = text.IndexOf(delimiter);
        return at < 0 ? (text, string.Empty) : (text[..at], text[(at + 1)..]);
    }

    private static IEnumerable<string> DrainFrames(StringBuilder pending, char prefix, char suffix)
    {
        var frames = new List<string>();
        while (true)
        {
            string text = pending.ToString();
            int start = text.IndexOf(prefix);
            if (start < 0) { if (pending.Length > 4096) pending.Clear(); break; }
            int end = text.IndexOf(suffix, start + 1);
            if (end < 0)
            {
                if (start > 0) pending.Remove(0, start);
                break;
            }
            if (end > start + 1) frames.Add(text[(start + 1)..end]);
            pending.Remove(0, end + 1);
        }
        return frames;
    }

    private static uint Tick32() => unchecked((uint)Environment.TickCount64);
    private static int Ipv4ToNetworkOrder(string address)
    {
        if (!IPAddress.TryParse(address, out IPAddress? ip) || ip.AddressFamily != AddressFamily.InterNetwork) return 0;
        byte[] bytes = ip.GetAddressBytes();
        return unchecked((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes));
    }

    private sealed class GatewayConnection(TcpClient client, string connectionId, string remoteAddress)
    {
        public TcpClient Client { get; } = client;
        public string ConnectionId { get; } = connectionId;
        public string RemoteAddress { get; } = remoteAddress;
        public string GateAddress { get; set; } = remoteAddress;
        public StringBuilder OuterPending { get; } = new();
        public SemaphoreSlim SendLock { get; } = new(1, 1);
        public Dictionary<string, LoginUser> Users { get; } = new(StringComparer.Ordinal);
        public uint KeepAliveTick { get; set; }
    }

    private sealed class LoginUser(GatewayConnection gate, string socketId, string userAddress, string gateAddress)
    {
        public GatewayConnection Gate { get; } = gate;
        public string SocketId { get; } = socketId;
        public string UserAddress { get; } = userAddress;
        public string GateAddress { get; } = gateAddress;
        public StringBuilder Pending { get; } = new();
        public string AccountName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string LoginMac { get; set; } = string.Empty;
        public int SessionId { get; set; }
        public int IdDay { get; set; }
        public int IdHour { get; set; }
        public int IpDay { get; set; }
        public int IpHour { get; set; }
        public bool PayCost { get; set; }
        public bool SelectedServer { get; set; }
        public bool Kicked { get; set; }
        public bool ProtocolCertified { get; set; }
        public string ServerName { get; set; } = string.Empty;
        public uint LoginTick { get; set; }
    }
}
