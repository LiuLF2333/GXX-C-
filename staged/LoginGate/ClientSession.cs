using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Game-server channel corresponding to the Delphi TClientThread.</summary>
public interface ILoginGateSessionServer
{
    bool Active { get; }
    void SendBuffer(ReadOnlyMemory<byte> buffer);
}

/// <summary>
/// Services owned by the LoginGate application and other Delphi units. The body
/// cipher and legacy address/session accounting remain host responsibilities so
/// they can be wired to their actual implementations rather than approximated.
/// </summary>
public interface ILoginGateSessionHost
{
    int MaxClientPacketSize { get; }
    bool DefenceAgainstHttpPackets { get; }
    bool DenyAllClients { get; }
    bool CheckClientVersion { get; }
    string ClientSoftVersion { get; }
    uint ProtocolKey1 { get; }
    uint ProtocolKey2 { get; }
    uint ProtocolKey3 { get; }
    bool IsVersionOneBuild { get; }
    ILoginGateLogger Logger { get; }
    void KickUser(int address);
    void DeleteConnectOfIP(int address);
    byte[] DecryptClientBody(ReadOnlySpan<byte> ciphertext, string password);
    void AddSession(TSessionObj session);
    void DeleteSession(TSessionObj session);
    void ClearPendingSends(TSessionObj session);
    void DelayClose(TSessionObj session, uint delayMilliseconds);
}

/// <summary>
/// Managed port of LoginGate's per-client session state and packet relay from
/// ClientSession.pas. Wire payloads are bytes, matching the source AnsiString
/// and packed-record representation. The original Delphi unit stays untouched.
/// </summary>
public sealed class TSessionObj
{
    public const int USER_ARRAY_COUNT = 1000 + 48;
    private static readonly uint StartTick = unchecked((uint)Environment.TickCount);
    public static uint lastqueryTick = StartTick;
    public static uint starttick = StartTick;
    public static int enterCount;
    public static IntPtr mainhwnd;
    public static bool gDeny;

    public TUserObj? m_pUserOBJ;
    public TIOCPWriter? m_tIOCPSender;
    public ILoginGateSessionServer? m_tLastGameSvr;
    public ILoginGateSessionHost Host { get; }

    public bool m_fKickFlag;
    public byte m_fHandleLogin;
    public uint m_dwSessionID;
    public int m_nSvrListIdx;
    public int m_nSvrObject;
    public ushort m_wRandKey;
    public uint m_dwClientTimeOutTick;
    public uint m_dwProtocolPassword;
    public bool m_IsCanSetL2Password;
    public bool m_IsCanCheckL2Password;
    public bool m_IsDelayClose;
    public uint m_dwDelayCloseTick;

    public TSessionObj(ILoginGateSessionHost host, TUserObj? user = null, TIOCPWriter? sender = null)
    {
        Host = host ?? throw new ArgumentNullException(nameof(host));
        m_pUserOBJ = user;
        m_tIOCPSender = sender;
        ReCreate();
        m_nSvrListIdx = 0;
        m_wRandKey = 0;
        m_dwClientTimeOutTick = TickCount;
        m_dwDelayCloseTick = TickCount;
    }

    private static uint TickCount => unchecked((uint)Environment.TickCount);

    public void ReCreate()
    {
        m_fKickFlag = false;
        m_nSvrObject = 0;
        m_fHandleLogin = 0;
        m_dwClientTimeOutTick = TickCount;
        m_dwProtocolPassword = 0;
        m_IsCanSetL2Password = false;
        m_IsCanCheckL2Password = false;
        m_IsDelayClose = false;
        m_dwDelayCloseTick = TickCount;
    }

    /// <summary>
    /// Sends a server-command packet to the game server. The Delphi source
    /// assigns Param twice and leaves Series uninitialized; the managed version
    /// uses the apparent intended Param/Series mapping for deterministic output.
    /// </summary>
    public void SendDefMessage(ushort ident, long recog, ushort param, ushort tag, ushort series, ReadOnlySpan<byte> message)
    {
        var server = m_tLastGameSvr;
        if (server is null || !server.Active) return;

        var command = new EDcode.DefaultMessage(recog, ident, param, tag, series);
        var clearPacket = new byte[16 + message.Length];
        WriteCommand(clearPacket, command);
        message.CopyTo(clearPacket.AsSpan(16));
        var encodedPayload = EDcode.EncodeBuffer(clearPacket);
        var frame = new byte[encodedPayload.Length + 2];
        frame[0] = (byte)'#';
        encodedPayload.CopyTo(frame.AsSpan(1));
        frame[^1] = (byte)'!';

        if (m_tIOCPSender is null || m_pUserOBJ is null || !m_tIOCPSender.SendData(m_pUserOBJ, frame))
            Host.KickUser(m_pUserOBJ?.nIPAddr ?? 0);
    }

    public void SendDefMessage(ushort ident, long recog, ushort param, ushort tag, ushort series, string message)
        => SendDefMessage(ident, recog, param, tag, series, Encoding.Latin1.GetBytes(message ?? string.Empty));

    /// <summary>Processes one client command packet (already framed by IOCP).</summary>
    public void ProcessCltData(ReadOnlySpan<byte> packet, ref bool succeed, bool cdPacket = false)
    {
        _ = cdPacket; // retained Delphi argument; active implementation does not branch on it.
        var user = m_pUserOBJ;
        if (user is null) { succeed = false; return; }

        if (m_fKickFlag)
        {
            m_fKickFlag = false;
            succeed = false;
            return;
        }

        if (packet.Length > Host.MaxClientPacketSize)
        {
            Log(4, $"数据包超长: {packet.Length}");
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        if (packet.Length >= 5 && Host.DefenceAgainstHttpPackets && Contains(packet, "HTTP/"u8))
        {
            Log(6, $"CC Attack, Kick: {user.pszIPAddr}");
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        if (packet.Length >= 1 && packet.Contains((byte)'$'))
        {
            Log(6, $"$ Attack, Kick: {user.pszIPAddr}");
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        if (gDeny || Host.DenyAllClients)
        {
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        const int commandFrameLength = 22; // DEF_BLOCK_SIZE: 16-byte record encoded as 6-bit bytes.
        if (packet.Length < commandFrameLength)
        {
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        EDcode.DefaultMessage clientCommand;
        byte[] receivedBody;
        try
        {
            clientCommand = EDcode.DecodeMessage(packet[..commandFrameLength]);
            receivedBody = packet[commandFrameLength..].ToArray();
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException)
        {
            Log(4, $"无效命令头: {ex.Message}");
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        var packError = false;
        if (receivedBody.Length > 0)
        {
            var check = ComputeClientBodyCheck(receivedBody, m_dwProtocolPassword,
                Host.ProtocolKey1, Host.ProtocolKey2, Host.IsVersionOneBuild);
            if (check != unchecked((uint)clientCommand.Recog))
            {
                packError = true;
                receivedBody = Array.Empty<byte>();
            }
            else
            {
                try
                {
                    var decoded = EDcode.DecodeString(receivedBody);
                    var password = Host.IsVersionOneBuild
                        ? unchecked(m_dwProtocolPassword | (m_dwProtocolPassword ^ Host.ProtocolKey3)).ToString(CultureInfo.InvariantCulture)
                        : m_dwProtocolPassword.ToString(CultureInfo.InvariantCulture);
                    receivedBody = Host.DecryptClientBody(decoded, password);
                }
                catch (Exception ex) when (ex is ArgumentException or CryptographicException or InvalidOperationException)
                {
                    Log(4, $"客户端数据解码失败: {ex.Message}");
                    Host.KickUser(user.nIPAddr);
                    succeed = false;
                    return;
                }
            }
        }

        if (packError)
        {
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }

        // The original code sets this to 2 before dispatching every post-handshake packet.
        m_fHandleLogin = 2;
        switch (clientCommand.Ident)
        {
            case CM_PROTOCOL:
            case CM_SELECTSERVER:
            case CM_CHANGEPASSWORD:
            case CM_UPDATEUSER:
            case CM_GETVERIFICATIONCODE:
            case CM_PHONELOGIN:
            case CM_REALNAME:
            case CM_GETPASSWORDBACK_PHONE:
            case CM_GETPASSWORDBACK:
            case CM_CHANGEPHONE:
            case CM_CHANGEPASSWORD_NEW:
            case CM_CREATEACCOUNT:
            case CM_BINDPHONE:
            case CM_QUICKLOGIN:
            case CM_MACHINEID:
            case CM_IDPASSWORD:
            case CM_ADDNEWUSER:
            case CM_CHANGERANDOMCODE:
            case CM_CHECKRANDOMCODE:
            case CM_SETL2PASSWORD:
            case CM_GETBACKPASSWORD:
            case CM_CHECKL2PASSWORD:
                break;
            default:
                Log(4, $"错误的数据包索引: {clientCommand.Ident}");
                Host.KickUser(user.nIPAddr);
                succeed = false;
                return;
        }

        if (clientCommand.Ident == CM_SETL2PASSWORD)
        {
            if (!m_IsCanSetL2Password)
            {
                Log(1, $"非法设置二级密码: {user.pszIPAddr}");
                Host.KickUser(user.nIPAddr);
                succeed = false;
                return;
            }
            m_IsCanSetL2Password = false;
        }
        else if (clientCommand.Ident == CM_CHECKL2PASSWORD)
        {
            if (!m_IsCanCheckL2Password)
            {
                Log(1, $"非法检测二级密码:  {user.pszIPAddr}");
                Host.KickUser(user.nIPAddr);
                succeed = false;
                return;
            }
            m_IsCanCheckL2Password = false;
        }
        else if (clientCommand.Ident == CM_MACHINEID)
        {
            try
            {
                var machineText = Encoding.Latin1.GetString(EDcode.DecodeString(receivedBody));
                var slash = machineText.IndexOf('/');
                var softVersion = slash < 0 ? machineText : machineText[..slash];
                if (Host.CheckClientVersion && !string.Equals(Host.ClientSoftVersion, softVersion, StringComparison.OrdinalIgnoreCase))
                {
                    var failure = new EDcode.DefaultMessage(0, SM_CHECKCLIENTVERSION_FAIL, 0, 0, 0);
                    var frame = new byte[24];
                    frame[0] = (byte)'#';
                    EDcode.EncodeMessage(failure, frame.AsSpan(1, 22));
                    frame[^1] = (byte)'!';
                    if (m_tIOCPSender is null || !m_tIOCPSender.SendData(user, frame))
                        Host.KickUser(user.nIPAddr);
                    DelayClose(1000);
                }
            }
            catch (ArgumentException ex)
            {
                Log(4, $"机器码解析失败: {ex.Message}");
                Host.KickUser(user.nIPAddr);
                succeed = false;
            }
            return;
        }

        var commandBytes = EDcode.EncodeMessage(clientCommand);
        var forwarded = new byte[commandBytes.Length + receivedBody.Length];
        commandBytes.CopyTo(forwarded, 0);
        receivedBody.CopyTo(forwarded, commandBytes.Length);
        var header = Encoding.ASCII.GetBytes($"%A{user.Socket.Handle.ToInt64()}/#1");
        var frameToServer = new byte[header.Length + forwarded.Length + 2];
        header.CopyTo(frameToServer, 0);
        forwarded.CopyTo(frameToServer, header.Length);
        frameToServer[^2] = (byte)'!';
        frameToServer[^1] = (byte)'$';
        var server = m_tLastGameSvr;
        if (server is null || !server.Active)
        {
            Host.KickUser(user.nIPAddr);
            succeed = false;
            return;
        }
        server.SendBuffer(frameToServer);
    }

    public void ProcessSvrData(ILoginGateSessionServer gameServer, ReadOnlySpan<byte> data)
    {
        ArgumentNullException.ThrowIfNull(gameServer);
        var user = m_pUserOBJ;
        if (m_fKickFlag)
        {
            m_fKickFlag = false;
            Host.KickUser(user?.nIPAddr ?? 0);
            if (user is not null) m_tIOCPSender?.DeleteSocket(user);
            return;
        }
        if (user is null || m_tIOCPSender is null || !m_tIOCPSender.SendData(user, data))
            Host.KickUser(user?.nIPAddr ?? 0);
    }

    public void UserEnter()
    {
        var user = m_pUserOBJ ?? throw new InvalidOperationException("Session has no user.");
        var sender = m_tIOCPSender ?? throw new InvalidOperationException("Session has no IOCP writer.");
        var server = m_tLastGameSvr ?? throw new InvalidOperationException("Session has no game server.");
        enterCount++;
        m_fHandleLogin = 0;
        Host.AddSession(this);
        m_dwProtocolPassword = (uint)RandomNumberGenerator.GetInt32(1, int.MaxValue - 1);
        m_IsCanSetL2Password = false;
        m_IsCanCheckL2Password = false;

        var notice = Encoding.Latin1.GetBytes($"%O{user.Socket.Handle.ToInt64()}/{user.pszIPAddr}/{user.pszLocalIPAddr}$");
        server.SendBuffer(notice);

        Span<byte> seed = stackalloc byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(seed, (uint)RandomNumberGenerator.GetInt32(int.MaxValue - 1));
        BinaryPrimitives.WriteUInt32LittleEndian(seed[4..], (uint)RandomNumberGenerator.GetInt32(int.MaxValue - 1));
        BinaryPrimitives.WriteUInt32LittleEndian(seed[8..], (uint)RandomNumberGenerator.GetInt32(int.MaxValue - 1));
        var passwordMask = BinaryPrimitives.ReadUInt32LittleEndian(seed) ^
                           BinaryPrimitives.ReadUInt32LittleEndian(seed[4..]) ^
                           BinaryPrimitives.ReadUInt32LittleEndian(seed[8..]);
        BinaryPrimitives.WriteUInt32LittleEndian(seed[12..], m_dwProtocolPassword ^ passwordMask);
        var encoded = EDcode.EncodeBuffer(seed);
        if (!sender.SendData(user, encoded)) Host.KickUser(user.nIPAddr);
    }

    public void UserLeave()
    {
        var user = m_pUserOBJ;
        try
        {
            m_fHandleLogin = 0;
            if (user is not null && m_tLastGameSvr is { Active: true })
                m_tLastGameSvr.SendBuffer(Encoding.ASCII.GetBytes($"%X{user.Socket.Handle.ToInt64()}$"));
            if (user is not null) Host.DeleteConnectOfIP(user.nIPAddr);
            Host.ClearPendingSends(this);
            Host.DeleteSession(this);
        }
        catch (Exception ex)
        {
            Host.Logger.Add($"TSessionObj.UserLeave: {ex.Message}");
        }
    }

    public void DelayClose(uint delayTick)
    {
        m_dwDelayCloseTick = unchecked(TickCount + delayTick);
        m_IsDelayClose = true;
        Host.DelayClose(this, delayTick);
    }

    private void Log(int level, string message)
    {
        if (Host.Logger.CheckLevel(level)) Host.Logger.Add(message);
    }

    private static bool Contains(ReadOnlySpan<byte> source, ReadOnlySpan<byte> value)
        => source.IndexOf(value) >= 0;

    private static void WriteCommand(Span<byte> destination, EDcode.DefaultMessage command)
    {
        BinaryPrimitives.WriteInt64LittleEndian(destination, command.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[8..], command.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[10..], command.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[12..], command.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[14..], command.Series);
    }

    /// <summary>Reproduces the rolling 3-word checksum used by the source unit.</summary>
    public static uint ComputeClientBodyCheck(ReadOnlySpan<byte> body, uint protocolPassword,
        uint key1 = 0x801B0D01, uint key2 = 0x5DAE409F, bool versionOneBuild = false)
    {
        byte[] shifts =
        [
            (byte)(protocolPassword & 0x0f), (byte)(protocolPassword & 0xf0),
            (byte)(protocolPassword & 0x00000f00), (byte)(protocolPassword & 0x0000f000),
            (byte)(protocolPassword & 0x000f0000), (byte)(protocolPassword & 0x00f00000),
            (byte)(protocolPassword & 0x0f000000), (byte)(protocolPassword & 0xf0000000)
        ];
        uint a = versionOneBuild ? key1 : 0x801B0D01;
        uint b = versionOneBuild ? key2 : 0x5DAE409F;
        uint c = protocolPassword;
        var offset = 0;
        var remaining = body.Length;
        unchecked
        {
            while (remaining >= 12)
            {
                a += BinaryPrimitives.ReadUInt32LittleEndian(body[offset..]);
                b += BinaryPrimitives.ReadUInt32LittleEndian(body[(offset + 4)..]);
                c += BinaryPrimitives.ReadUInt32LittleEndian(body[(offset + 8)..]);
                Mix(ref a, ref b, ref c, shifts);
                offset += 12;
                remaining -= 12;
            }
            c += (uint)body.Length;
            if (remaining >= 11) c += (uint)body[offset + 10] << 24;
            if (remaining >= 10) c += (uint)body[offset + 9] << 16;
            if (remaining >= 9) c += (uint)body[offset + 8] << 8;
            if (remaining >= 8) b += (uint)body[offset + 7] << 24;
            if (remaining >= 7) b += (uint)body[offset + 6] << 16;
            if (remaining >= 6) b += (uint)body[offset + 5] << 8;
            if (remaining >= 5) b += body[offset + 4];
            if (remaining >= 4) a += (uint)body[offset + 3] << 24;
            if (remaining >= 3) a += (uint)body[offset + 2] << 16;
            if (remaining >= 2) a += (uint)body[offset + 1] << 8;
            if (remaining >= 1) a += body[offset];
            MixFinal(ref a, ref b, ref c, shifts);
        }
        return c;
    }

    private static void Mix(ref uint a, ref uint b, ref uint c, ReadOnlySpan<byte> s)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> s[5];
            b -= c; b -= a; b ^= a << s[7];
            c -= a; c -= b; c ^= b >> s[2];
            a -= b; a -= c; a ^= c >> s[4];
            b -= c; b -= a; b ^= a << s[3];
            c -= a; c -= b; c ^= b >> s[0];
            a -= b; a -= c; a ^= c >> s[6];
            b -= c; b -= a; b ^= a << s[1];
            c -= a; c -= b; c ^= b >> 3;
        }
    }

    private static void MixFinal(ref uint a, ref uint b, ref uint c, ReadOnlySpan<byte> s)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> s[5];
            b -= c; b -= a; b ^= a << s[7];
            c -= a; c -= b; c ^= b >> s[2];
            a -= b; a -= c; a ^= c >> s[4];
            b -= c; b -= a; b ^= a << s[3];
            c -= a; c -= b; c ^= b << s[0]; // source final tail uses shl here (unlike its comment)
            a -= b; a -= c; a ^= c >> s[6];
            b -= c; b -= a; b ^= a << s[1];
            c -= a; c -= b; c ^= b >> 3;
        }
    }

    private const ushort CM_PROTOCOL = 2000;
    private const ushort CM_SELECTSERVER = 104;
    private const ushort CM_GETBACKPASSWORD = 2010;
    private const ushort CM_IDPASSWORD = 2001;
    private const ushort CM_ADDNEWUSER = 2002;
    private const ushort CM_CHANGEPASSWORD = 2003;
    private const ushort CM_UPDATEUSER = 2004;
    private const ushort CM_CHECKRANDOMCODE = 2006;
    private const ushort CM_CHANGERANDOMCODE = 3014;
    private const ushort CM_SETL2PASSWORD = 2007;
    private const ushort CM_CHECKL2PASSWORD = 2008;
    private const ushort CM_GETVERIFICATIONCODE = 2009;
    private const ushort CM_PHONELOGIN = 2011;
    private const ushort CM_REALNAME = 2012;
    private const ushort CM_GETPASSWORDBACK_PHONE = 2013;
    private const ushort CM_GETPASSWORDBACK = 2014;
    private const ushort CM_CHANGEPHONE = 2015;
    private const ushort CM_CHANGEPASSWORD_NEW = 2016;
    private const ushort CM_CREATEACCOUNT = 2017;
    private const ushort CM_BINDPHONE = 2018;
    private const ushort CM_QUICKLOGIN = 2019;
    private const ushort CM_MACHINEID = 5001;
    private const ushort SM_CHECKCLIENTVERSION_FAIL = 8929;
}

/// <summary>
/// Mirrors the Delphi startup filler object used to initialize the fixed session
/// array. Real session allocation remains owned by the connection manager.
/// </summary>
public sealed class TSessionRegistry : IDisposable
{
    public TSessionObj FillUserObj { get; }
    public TSessionObj[] UserList { get; }

    public TSessionRegistry(ILoginGateSessionHost host)
    {
        FillUserObj = new TSessionObj(host);
        FillUserObj.m_tLastGameSvr = null;
        UserList = new TSessionObj[TSessionObj.USER_ARRAY_COUNT];
        Array.Fill(UserList, FillUserObj);
        TSessionObj.gDeny = false;
        TSessionObj.starttick = unchecked((uint)Environment.TickCount);
        TSessionObj.lastqueryTick = TSessionObj.starttick;
        TSessionObj.enterCount = 0;
    }

    public void Dispose()
    {
        Array.Clear(UserList);
    }
}
