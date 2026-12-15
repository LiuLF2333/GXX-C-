using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>State for one account connection multiplexed over a select-gate socket.</summary>
public sealed class UserInfo
{
    public int Index { get; internal set; } = -1;
    public string Account { get; set; } = string.Empty;
    public string UserIpAddress { get; set; } = string.Empty;
    public string GateIpAddress { get; set; } = string.Empty;
    public string ConnectionId { get; set; } = string.Empty;
    public int SessionId { get; set; }
    public object? Socket { get; set; }
    public string ReceiveText { get; set; } = string.Empty;
    public bool CharacterSelected { get; set; }
    public bool CharacterQueried { get; set; }
    public uint LastActivityTick { get; set; }
    public uint CharacterTick { get; set; }
    public sbyte SelectGateId { get; set; }
}

/// <summary>Fixed-capacity user slots and the online/deferred-reuse lists from TSelectChar.</summary>
public sealed class SelectCharList
{
    public const int Capacity = 1000;
    private readonly UserInfo[] _items = new UserInfo[Capacity];
    private readonly List<int> _online = [];
    private readonly List<int> _deleted = [];

    public SelectCharList()
    {
        for (int i = 0; i < _items.Length; i++) _items[i] = new UserInfo();
        Initialize();
    }

    public int Count => _items.Length;
    public int OnlineCount => _online.Count;
    public UserInfo? this[int index] => (uint)index < (uint)_items.Length ? _items[index] : null;
    public UserInfo? OnlineItem(int index) => (uint)index < (uint)_online.Count ? this[_online[index]] : null;
    public IReadOnlyList<UserInfo> OnlineUsers => _online.Select(i => _items[i]).ToArray();

    public int Add()
    {
        if (_deleted.Count > 0)
        {
            int index = _deleted[0];
            _online.Add(index);
            _deleted.RemoveAt(0);
            return index;
        }
        for (int i = 0; i < _items.Length; i++)
        {
            if (_items[i].Socket is null)
            {
                _online.Add(i);
                return i;
            }
        }
        return -1;
    }

    public void Initialize()
    {
        _online.Clear();
        _deleted.Clear();
        foreach (UserInfo user in _items) Reset(user);
    }

    public void Initialize(int index)
    {
        if (this[index] is { } user) Reset(user);
    }

    public void Finalize(int index)
    {
        if (this[index] is not { } user) return;
        _online.Remove(index);
        _deleted.Add(index);
        user.Index = -1;
        user.Socket = null;
        user.Account = user.UserIpAddress = user.GateIpAddress = string.Empty;
        user.ConnectionId = user.ReceiveText = string.Empty;
    }

    public void FinalizeAll()
    {
        foreach (UserInfo user in _items)
        {
            user.Index = -1;
            user.Socket = null;
            user.Account = user.UserIpAddress = user.GateIpAddress = string.Empty;
            user.ConnectionId = user.ReceiveText = string.Empty;
        }
    }

    private static void Reset(UserInfo user)
    {
        user.Index = -1;
        user.Account = user.UserIpAddress = user.GateIpAddress = string.Empty;
        user.ConnectionId = user.ReceiveText = string.Empty;
        user.SessionId = 0;
        user.Socket = null;
        uint now = unchecked((uint)Environment.TickCount64);
        user.LastActivityTick = user.CharacterTick = now;
        user.CharacterSelected = user.CharacterQueried = false;
        user.SelectGateId = 0;
    }
}

public sealed record CharacterInfo(string Name, int Level, byte Job, byte Sex, byte Hair, bool IsSelected);
public sealed record DeletedCharacterInfo(string Name, int Level, byte Job, byte Sex);

/// <summary>Database operations used by the select-client protocol.</summary>
public interface ISelectRoleDatabase
{
    IReadOnlyList<CharacterInfo> QueryCharacters(string account);
    IReadOnlyList<DeletedCharacterInfo> QueryDeletedCharacters(string account);
    int GetCharacterCount(string account);
    bool AddCharacter(string account, string name, bool firstCharacter, int sex, int job, int hair);
    bool SelectCharacter(string account, string name);
    bool DeleteCharacter(string account, string name);
    bool GetCharacterBaseInfo(string name, out int sex, out int job, out int level, out int lastLogin);
    bool RestoreDeletedCharacter(string account, string name);
    long GetCharacterId(string name);
}

/// <summary>
/// External services needed by this port. Adapters should delegate to the existing session,
/// database, message-codec, routing, and name-policy implementations until those units are ported.
/// </summary>
public interface ISelectClientHost
{
    uint TickCount { get; }
    ISelectRoleDatabase Humans { get; }
    ISelectRoleDatabase Heroes { get; }
    bool CanCreateCharacters { get; }
    bool CanDeleteCharacters { get; }
    bool CanRestoreDeletedCharacters { get; }
    bool UseActiveRunGate { get; }
    bool DynamicIpMode { get; }
    bool DenyCharacterNames { get; }
    bool ForbidNumberNames { get; }
    bool ForbidLetterNames { get; }
    bool ShowCharacterQueryLog { get; }
    int CreateCharacterLimit { get; }
    int DeleteCharacterLowLevel { get; }
    int CreateCharacterCount { get; set; }
    long NoCharacterId { get; }
    Encoding AnsiEncoding { get; }
    string[] FirstNames { get; }
    string[] LastNames { get; }
    bool CheckSession(string account, string userIp, int sessionId);
    bool GetGlobalSessionStatus(int sessionId);
    void SetGlobalSessionNoPlay(int sessionId);
    void SetGlobalSessionPlay(int sessionId);
    void SendSessionMessage(ushort ident, string message);
    void CloseSession(string account, int sessionId);
    void Log(string message);
    string GetGateRouteIp(string gateIp, out int port);
    string GetActiveGateRouteIp(string gateIp, out int port);
    bool CheckActiveRunGate(string gateIp, int port);
    bool IsAllowedCharacterName(string name);
    bool CheckSpecialCharacters(string name);
    bool IsDeniedCharacterName(string name);
    bool IsFilteredNewCharacterName(string name);
    bool IsNumberName(string name);
    bool IsLetterName(string name);
    DefaultMessage DecodeMessage(string encodedMessage);
    string EncodeMessage(DefaultMessage message);
    string EncodeString(string value);
    string DecodeString(string value);
    string EncodeBuffer(ReadOnlySpan<byte> value);
    string RemoteAddress { get; }
    void SendText(string text);
    void SetModuleBuffer(string value);
}

/// <summary>
/// Port of Delphi TSelectClient. Wire framing and command decisions live here; database,
/// session and legacy message transforms are supplied through <see cref="ISelectClientHost"/>.
/// </summary>
public sealed class SelectClient : IDisposable
{
    public const int DefinitionBlockSize = 22;
    public const int MinCharacterNameLength = 4;
    public const int MaxCharacterNameLength = 14;
    public const ushort SoftOutSessionMessage = 1020;
    private const long NoIdFallback = -1;
    private readonly ISelectClientHost _host;
    private readonly object _socketIdentity;
    private string _receiveText = string.Empty;
    private uint _lastKeepAliveTick;
    private uint _checkServerTimeMin;
    private uint _checkServerTimeMax;
    private uint _checkReceiveTick;
    private bool _disposed;

    // Message identifiers from Common/Grobal2.pas.
    private const ushort CmQueryCharacter = 100, CmNewCharacter = 101, CmDeleteCharacter = 102,
        CmSelectCharacter = 103, CmQueryDeletedCharacter = 105, CmRandomName = 106,
        CmRestoreDeletedCharacter = 3006;
    private const ushort SmQueryCharacter = 520, SmNewCharacterSuccess = 521, SmNewCharacterFail = 522,
        SmDeleteCharacterSuccess = 523, SmDeleteCharacterFail = 524, SmStartPlay = 525,
        SmStartFail = 526, SmQueryCharacterFail = 527, SmOutOfConnection = 528,
        SmQueryDeletedCharacter = 534, SmRandomName = 535, SmRestoreCharacterSuccess = 1021,
        SmRestoreCharacterFail = 1022, SmCheckIsMyServer = 8889;

    public SelectCharList SelectCharacters { get; } = new();
    public string GateAddress { get; private set; } = string.Empty;
    public int GateId { get; set; }
    public object? Module { get; set; }
    public uint LastKeepAliveTick => _lastKeepAliveTick;
    public uint CheckServerTimeMin => _checkServerTimeMin;
    public uint CheckServerTimeMax => _checkServerTimeMax;
    public string PendingGateData => _receiveText;

    public SelectClient(ISelectClientHost host, object socketIdentity)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _socketIdentity = socketIdentity ?? throw new ArgumentNullException(nameof(socketIdentity));
        _lastKeepAliveTick = _checkServerTimeMin = _checkReceiveTick = host.TickCount;
    }

    public void Dispose()
    {
        if (_disposed) return;
        SelectCharacters.FinalizeAll();
        _disposed = true;
    }

    public void SendKeepAlivePacket()
    {
        _host.SendText("%++$");
        uint now = _host.TickCount;
        _lastKeepAliveTick = now;
        _checkServerTimeMin = unchecked(now - _checkReceiveTick);
        if (_checkServerTimeMin > _checkServerTimeMax) _checkServerTimeMax = _checkServerTimeMin;
        _checkReceiveTick = now;
        if (Module is not null) _host.SetModuleBuffer($"{_checkServerTimeMin}/{_checkServerTimeMax}");
    }

    public void SendKickUser(string socketHandle, int kickType)
    {
        string? code = kickType switch { 0 => "-", 1 => "T", 2 => "B", _ => null };
        if (code is not null) _host.SendText($"%+{code}{socketHandle}$");
    }

    public void SendUserSocket(string sessionId, string message) => _host.SendText($"%{sessionId}/#{message}!$");

    public void OutOfConnect(string sessionId) =>
        SendUserSocket(sessionId, _host.EncodeMessage(Msg(SmOutOfConnection)));

    public void ExecGateBuffers(byte[] buffer, int length)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if ((uint)length > (uint)buffer.Length) throw new ArgumentOutOfRangeException(nameof(length));
        ExecGateBuffers(_host.AnsiEncoding.GetString(buffer, 0, length));
    }

    public void ExecGateBuffers(ReadOnlySpan<byte> buffer) => ExecGateBuffers(_host.AnsiEncoding.GetString(buffer));

    public void ExecGateBuffers(string buffer)
    {
        _receiveText += buffer;
        int unknownCommands = 0;
        while (_receiveText.Contains('$'))
        {
            if (!ExtractFrame(ref _receiveText, '%', '$', out string frame) || frame.Length == 0)
            {
                // The Delphi overflow guard tolerates one empty/malformed
                // payload, then clears the buffer on the next occurrence.
                if (unknownCommands++ >= 1) _receiveText = string.Empty;
                continue;
            }
            char command = frame[0];
            string payload = frame[1..];
            switch (command)
            {
                case '-': SendKeepAlivePacket(); break;
                case 'A':
                    payload = SplitFirst(payload, '/', out string connectionId);
                    UserInfo? user = SelectCharacters.OnlineUsers.FirstOrDefault(x => x.ConnectionId == connectionId);
                    if (user is not null)
                    {
                        user.ReceiveText += payload;
                        if (payload.Contains('!')) ProcessUserMessages(user);
                    }
                    break;
                case 'O':
                    payload = SplitFirst(payload, '/', out string openConnectionId);
                    OpenUser(openConnectionId, payload);
                    break;
                case 'X': CloseUser(payload); break;
                case 'S':
                    if (payload.StartsWith("127.0.0.", StringComparison.Ordinal))
                    {
                        GateAddress = payload;
                        _host.Log(GateAddress + " 角色网关连接");
                    }
                    else GateAddress = _host.RemoteAddress;
                    break;
                default:
                    if (unknownCommands++ >= 1) { _receiveText = string.Empty; return; }
                    break;
            }
        }
    }

    public void OpenUser(string connectionId, string ipPayload)
    {
        // Delphi assigns GetValidStr3's returned remainder directly to the
        // select-gate IP; the input contract contains user IP / gate IP.
        string gateIp = SplitFirst(ipPayload, '/', out string userIp);
        if (SelectCharacters.OnlineUsers.Any(x => x.ConnectionId == connectionId)) return;
        int index = SelectCharacters.Add();
        if (index < 0) return;
        SelectCharacters.Initialize(index);
        UserInfo user = SelectCharacters[index]!;
        user.Index = index;
        user.UserIpAddress = userIp;
        user.GateIpAddress = gateIp;
        user.ConnectionId = connectionId;
        user.Socket = _socketIdentity;
        user.SelectGateId = unchecked((sbyte)GateId);
    }

    public void CloseUser(string connectionId)
    {
        UserInfo? user = SelectCharacters.OnlineUsers.FirstOrDefault(x => x.ConnectionId == connectionId);
        if (user is null) return;
        if (!_host.GetGlobalSessionStatus(user.SessionId))
        {
            _host.SendSessionMessage(SoftOutSessionMessage, $"{user.Account}/{user.SessionId}");
            _host.CloseSession(user.Account, user.SessionId);
        }
        SelectCharacters.Finalize(user.Index);
    }

    private void ProcessUserMessages(UserInfo user)
    {
        int malformed = 0;
        while (user.ReceiveText.Contains('!'))
        {
            string receiveText = user.ReceiveText;
            if (!ExtractFrame(ref receiveText, '#', '!', out string data) || data.Length == 0)
            {
                user.ReceiveText = receiveText;
                if (malformed++ >= 1) user.ReceiveText = string.Empty;
                continue;
            }
            user.ReceiveText = receiveText;
            if (data.Length >= DefinitionBlockSize) DecodeUserMessage(data, user);
        }
    }

    private void DecodeUserMessage(string data, UserInfo user)
    {
        DefaultMessage message = _host.DecodeMessage(data[..DefinitionBlockSize]);
        string body = data[DefinitionBlockSize..];
        switch (message.Ident)
        {
            case CmQueryCharacter:
                if (!user.CharacterQueried || Elapsed(_host.TickCount, user.CharacterTick) > 200)
                {
                    user.CharacterTick = _host.TickCount;
                    if (QueryCharacters(body, user)) user.CharacterQueried = true;
                }
                else _host.Log("[Hacker Attack] _QUERYCHR " + user.UserIpAddress);
                break;
            case CmRandomName:
                if (user.Account.Length > 0 && _host.CheckSession(user.Account, user.UserIpAddress, user.SessionId)) RandomName(user);
                else { OutOfConnect(user.ConnectionId); _host.Log($"[ERROR] _NEWCHR {user.Account}/{user.UserIpAddress}"); }
                break;
            case CmNewCharacter:
                if (Elapsed(_host.TickCount, user.CharacterTick) > 1000)
                {
                    user.CharacterTick = _host.TickCount;
                    if (HasValidSession(user)) { NewCharacter(body, user); user.CharacterQueried = false; }
                    else InvalidSession(user, "_NEWCHR");
                }
                else _host.Log($"[Hacker Attack] _NEWCHR {user.Account}/{user.UserIpAddress}");
                break;
            case CmDeleteCharacter:
                if (Elapsed(_host.TickCount, user.CharacterTick) > 1000)
                {
                    user.CharacterTick = _host.TickCount;
                    if (HasValidSession(user)) { DeleteCharacter(body, user); user.CharacterQueried = false; }
                    else InvalidSession(user, "_DELCHR");
                }
                else _host.Log($"[Hacker Attack] _DELCHR {user.Account}/{user.UserIpAddress}");
                break;
            case CmSelectCharacter:
                if (!user.CharacterQueried)
                {
                    if (HasValidSession(user)) user.CharacterSelected = SelectCharacter(body, user);
                    else InvalidSession(user, "_SELCHR");
                }
                else _host.Log($"Double send _SELCHR {user.Account}/{user.UserIpAddress}");
                break;
            case CmQueryDeletedCharacter:
                if (Elapsed(_host.TickCount, user.CharacterTick) > 200)
                {
                    user.CharacterTick = _host.TickCount;
                    QueryDeletedCharacters(body, user);
                }
                else _host.Log("[Hacker Attack] _QUERYDELCHR " + user.UserIpAddress);
                break;
            case CmRestoreDeletedCharacter:
                if (Elapsed(_host.TickCount, user.CharacterTick) > 200)
                {
                    user.CharacterTick = _host.TickCount;
                    RestoreDeletedCharacter(body, user);
                }
                else _host.Log("[Hacker Attack] _GETBACKDELCHR " + user.UserIpAddress);
                break;
            default: SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmCheckIsMyServer))); break;
        }
    }

    private bool HasValidSession(UserInfo user) => user.Account.Length > 0 && _host.CheckSession(user.Account, user.UserIpAddress, user.SessionId);
    private void InvalidSession(UserInfo user, string command)
    {
        OutOfConnect(user.ConnectionId);
        _host.Log($"[ERROR] {command} {user.Account}/{user.UserIpAddress}");
    }

    private bool QueryCharacters(string data, UserInfo user)
    {
        string decoded = _host.DecodeString(data);
        string rest = SplitFirst(decoded, '/', out string account);
        int sessionId = int.TryParse(rest, out int parsed) ? parsed : -2;
        user.SessionId = sessionId;
        var encodedCharacters = new StringBuilder();
        int count = 0;
        if (_host.CheckSession(account, user.UserIpAddress, sessionId))
        {
            _host.SetGlobalSessionNoPlay(sessionId);
            user.Account = account;
            if (_host.ShowCharacterQueryLog) _host.Log("查询帐户角色信息:" + account);
            IReadOnlyList<CharacterInfo> characters = _host.Humans.QueryCharacters(account);
            count = Math.Min(characters.Count, _host.CreateCharacterLimit);
            for (int i = 0; i < count; i++)
            {
                CharacterInfo character = characters[i];
                if (character.IsSelected) encodedCharacters.Append('*');
                encodedCharacters.Append(character.Name).Append('/').Append(character.Job).Append('/').Append(character.Hair)
                    .Append('/').Append(character.Level).Append('/').Append(character.Sex).Append('/');
            }
            SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmQueryCharacter, count, 0, 1)) + _host.EncodeString(encodedCharacters.ToString()));
            return true;
        }
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmQueryCharacterFail, count, 0, 1)));
        CloseUser(user.ConnectionId);
        return false;
    }

    private void RandomName(UserInfo user)
    {
        string[] first = _host.FirstNames, last = _host.LastNames;
        if (first.Length == 0 || last.Length == 0) return;
        // Delphi Random(Count - 1) excludes the final entry; retain that legacy range.
        string name = first[Random.Shared.Next(Math.Max(1, first.Length - 1))] + last[Random.Shared.Next(Math.Max(1, last.Length - 1))];
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmRandomName)) + _host.EncodeString(name));
    }

    private void NewCharacter(string data, UserInfo user)
    {
        if (!_host.CanCreateCharacters)
        {
            SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmNewCharacterFail, 5)));
            return;
        }
        string rest = _host.DecodeString(data);
        rest = SplitFirst(rest, '/', out string account);
        rest = SplitFirst(rest, '/', out string name);
        rest = SplitFirst(rest, '/', out string hairText);
        rest = SplitFirst(rest, '/', out string jobText);
        rest = SplitFirst(rest, '/', out string sexText);
        name = name.Trim();
        int code = -1;
        if (!string.IsNullOrWhiteSpace(rest)) code = 0;
        if (name.Length < MinCharacterNameLength) code = 0;
        if (!_host.IsDeniedCharacterName(name)) code = 2;
        if (!_host.IsAllowedCharacterName(name)) code = 0;
        name = new string(name.Where(c => c >= 32 && c <= 255).ToArray());
        if (_host.IsFilteredNewCharacterName(name)) code = 8;
        if (!_host.DenyCharacterNames && code == -1 && !_host.CheckSpecialCharacters(name)) code = 0;
        if (code == -1 && _host.ForbidNumberNames && _host.IsNumberName(name)) code = 6;
        if (code == -1 && _host.ForbidLetterNames && _host.IsLetterName(name)) code = 7;
        if (code == -1 && name.Length > MaxCharacterNameLength) code = 0;
        if (code == -1)
        {
            if (_host.Humans.GetCharacterId(name) != _host.NoCharacterId || _host.Heroes.GetCharacterId(name) != _host.NoCharacterId) code = 2;
            else
            {
                int count = _host.Humans.GetCharacterCount(account);
                if (count < _host.CreateCharacterLimit)
                {
                    if (_host.Humans.AddCharacter(account, name, count == 0, ParseInt(sexText), ParseInt(jobText), ParseInt(hairText)))
                    {
                        code = 1;
                        _host.CreateCharacterCount++;
                    }
                    else code = 2;
                }
                else code = 3;
            }
        }
        ushort ident = code == 1 ? SmNewCharacterSuccess : SmNewCharacterFail;
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(ident, code == 1 ? 0 : code, code == 1 ? 0 : _host.CreateCharacterLimit)));
    }

    private void QueryDeletedCharacters(string data, UserInfo user)
    {
        string account = _host.DecodeString(data);
        var result = new StringBuilder();
        int count = 0;
        if (data.Length > 0)
        {
            foreach (DeletedCharacterInfo character in _host.Humans.QueryDeletedCharacters(account).Take(10))
            {
                result.Append(_host.EncodeBuffer(EncodeDeletedHuman(character, _host.AnsiEncoding))).Append('/');
                count++;
            }
        }
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmQueryDeletedCharacter, count)) + result);
    }

    // TDeleteHumanInfo is a Delphi aligned record: ShortString[14], Integer, Byte, Byte.
    private static byte[] EncodeDeletedHuman(DeletedCharacterInfo value, Encoding ansiEncoding)
    {
        byte[] data = new byte[24];
        byte[] name = ansiEncoding.GetBytes(value.Name);
        int length = Math.Min(name.Length, 14);
        data[0] = (byte)length;
        name.AsSpan(0, length).CopyTo(data.AsSpan(1));
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(16, 4), value.Level);
        data[20] = value.Job;
        data[21] = value.Sex;
        return data;
    }

    private void RestoreDeletedCharacter(string data, UserInfo user)
    {
        int code;
        if (_host.CanRestoreDeletedCharacters)
        {
            string rest = _host.DecodeString(data);
            rest = SplitFirst(rest, '/', out string account);
            SplitFirst(rest, '/', out string characterName);
            code = 0;
            if (account.Length > 0 && characterName.Length > 0)
            {
                if (_host.Humans.GetCharacterCount(account) >= _host.CreateCharacterLimit) code = -1;
                else code = _host.Humans.RestoreDeletedCharacter(account, characterName) ? 1 : -2;
            }
        }
        else code = -5;
        ushort ident = code == 1 ? SmRestoreCharacterSuccess : SmRestoreCharacterFail;
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(ident, code, 0, 0, code == 1 ? (ushort)0 : unchecked((ushort)_host.CreateCharacterLimit))));
    }

    private void DeleteCharacter(string data, UserInfo user)
    {
        int code = 0;
        if (_host.CanDeleteCharacters)
        {
            string name = _host.DecodeString(data);
            if (_host.Humans.GetCharacterBaseInfo(name, out _, out _, out int level, out _))
            {
                if (level > _host.DeleteCharacterLowLevel) code = -3;
                else if (_host.Humans.DeleteCharacter(user.Account, name)) code = 1;
            }
        }
        else code = -2;
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(code == 1 ? Msg(SmDeleteCharacterSuccess) : Msg(SmDeleteCharacterFail, code)));
    }

    private bool SelectCharacter(string data, UserInfo user)
    {
        string rest = _host.DecodeString(data);
        rest = SplitFirst(rest, '/', out string account);
        string characterName = rest;
        if (!_host.Humans.SelectCharacter(account, characterName))
        {
            SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmStartFail)));
            return false;
        }
        string ip;
        int port;
        if (!_host.UseActiveRunGate)
        {
            ip = _host.GetGateRouteIp(GateAddress, out port);
            if (_host.DynamicIpMode) ip = user.GateIpAddress;
        }
        else
        {
            ip = _host.GetActiveGateRouteIp(GateAddress, out port);
            if (_host.DynamicIpMode)
            {
                ip = user.GateIpAddress;
                if (!_host.CheckActiveRunGate(ip, port)) ip = string.Empty;
            }
            if (ip.Length == 0)
            {
                SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmStartFail)));
                return false;
            }
        }
        SendUserSocket(user.ConnectionId, _host.EncodeMessage(Msg(SmStartPlay)) + _host.EncodeString($"{ip}/{port}"));
        _host.SetGlobalSessionPlay(user.SessionId);
        return true;
    }

    private static DefaultMessage Msg(ushort ident, int recog = 0, int param = 0, int tag = 0, int series = 0) =>
        new(recog, ident, unchecked((ushort)param), unchecked((ushort)tag), unchecked((ushort)series));

    private static int ParseInt(string value) => int.TryParse(value, out int result) ? result : 0;
    private static uint Elapsed(uint now, uint then) => unchecked(now - then);

    // Exact behavior of HUtil32.GetValidStr3 for a single-character delimiter:
    // empty fields at the start are skipped; a missing delimiter returns an empty remainder.
    private static string SplitFirst(string input, char separator, out string first)
    {
        first = input;
        if (input.Length == 0) return string.Empty;
        bool hasStarted = false;
        int start = 0;
        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] == separator)
            {
                if (!hasStarted) continue;
                first = input[start..i];
                return input[(i + 1)..];
            }
            if (!hasStarted) { hasStarted = true; start = i; }
        }
        if (start > 0) first = input[start..];
        return string.Empty;
    }

    private static bool ExtractFrame(ref string source, char start, char end, out string frame)
    {
        int startIndex = source.IndexOf(start);
        if (startIndex < 0) { frame = string.Empty; return false; }
        int endIndex = source.IndexOf(end, startIndex + 1);
        if (endIndex < 0) { frame = string.Empty; return false; }
        frame = source[(startIndex + 1)..endIndex];
        source = source[(endIndex + 1)..];
        return true;
    }
}
