namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

using GameOfGeeM2.CSharp.SelGate;

/// <summary>Callback used by the host for a decoded client packet.</summary>
public delegate void SelGateClientPacketHandler(ReadOnlySpan<byte> packet, ref bool succeed);

/// <summary>Callback used by the host for a packet received from a game server.</summary>
public delegate void SelGateServerPacketHandler(ISelGateGameServerConnection server, ReadOnlySpan<byte> packet);

/// <summary>
/// Managed session shell corresponding to SelGate's <c>TSessionObj</c>.
///
/// SelGate's protocol/session policy is application-specific and is therefore
/// supplied through callbacks. This adapter owns the lifetime fields and the
/// exact ReCreate reset semantics, while keeping packet processing explicit at
/// the host boundary instead of silently dropping packets.
/// </summary>
public sealed class SelGateSessionAdapter : ISelGateSession, IPacketRuleSession, ISelGateMiscSession
{
    private readonly Func<uint> _tick;
    private bool _attached;

    public SelGateSessionAdapter(
        Func<uint>? tickProvider = null,
        SelGateClientPacketHandler? clientPacketHandler = null,
        SelGateServerPacketHandler? serverPacketHandler = null)
    {
        _tick = tickProvider ?? (() => unchecked((uint)Environment.TickCount));
        ClientPacketHandler = clientPacketHandler;
        ServerPacketHandler = serverPacketHandler;
        Recreate();
    }

    public SelGateSessionRecreateState State { get; } = new();
    public SelGateClientPacketHandler? ClientPacketHandler { get; set; }
    public SelGateServerPacketHandler? ServerPacketHandler { get; set; }
    public TUserObj? User { get; private set; }
    public TIOCPWriter? Writer { get; private set; }
    public int SessionId => unchecked((int)State.SessionId);
    public ISelGateGameServerConnection? LastGameServer { get; set; }
    public string IpAddress => User?.IPAddress.ToString() ?? string.Empty;
    public string? CharacterName => null;
    public bool GameServerActive => LastGameServer?.Active == true;
    public int NativeIpAddress => User?.IPAddressValue ?? 0;
    public int LoginHandleState => State.HandleLogin;
    public int ServerObjectId => State.ServerObject;
    public bool KickPending { get => State.KickFlag; set => State.KickFlag = value; }
    bool ISelGateMiscSession.HasGameServer => LastGameServer is not null;
    bool ISelGateMiscSession.GameServerActive => GameServerActive;
    int ISelGateMiscSession.LoginHandleState => LoginHandleState;
    int ISelGateMiscSession.ServerObjectId => ServerObjectId;
    bool ISelGateMiscSession.KickPending { get => KickPending; set => KickPending = value; }

    public void Attach(TUserObj user, TIOCPWriter? writer, uint sessionId)
    {
        User = user ?? throw new ArgumentNullException(nameof(user));
        Writer = writer;
        State.SessionId = sessionId;
        // Delphi's UserEnterEvent assigns m_tLastGameSvr from UserOBJ.GameServ
        // on every attach.  ReCreate itself deliberately leaves that field
        // untouched, so the assignment belongs here rather than in Recreate.
        LastGameServer = user.GameServ as ISelGateGameServerConnection;
        _attached = true;
    }

    public void Recreate()
    {
        Wave9_057_SelGateSessionRecreatePolicy.ReCreate(State, _tick);
    }

    // Delphi's UserEnter/UserLeave are lifecycle hooks. Hosts can subscribe to
    // these events to perform registration and cleanup around this shell.
    public event Action<SelGateSessionAdapter>? Entered;
    public event Action<SelGateSessionAdapter>? Left;

    public void UserEnter()
    {
        if (!_attached) throw new InvalidOperationException("Attach must be called before UserEnter.");
        Entered?.Invoke(this);
    }

    public void UserLeave() => Left?.Invoke(this);

    public void CloseClientSocket()
    {
        TUserObj? user = User;
        if (user is not null) user.Writer?.DeleteSocket(user);
    }

    public void SendOutOfConnection() => SendOutOfConnection(State.ServerObject);

    public void SendOutOfConnection(int serverObjectId)
    {
        TUserObj? user = User;
        TIOCPWriter? writer = Writer;
        if (user is null || writer is null || LastGameServer?.Active != true) return;

        // Keep the field assignments from TSessionObj.SendDefMessage in source
        // order, including its legacy Param overwrite by nSeries.
        Span<byte> message = stackalloc byte[16];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(message, serverObjectId);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(message[8..], RecoveredSlices.Wave9_015_OutOfConnectionMessagePolicy.SM_OUTOFCONNECTION);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(message[10..], 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(message[12..], 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(message[14..], 0);
        byte[] encoded = GameOfGeeM2.CSharp.Common.EDcode.EncodeBuffer(message);
        byte[] packet = new byte[encoded.Length + 2];
        packet[0] = (byte)'#';
        encoded.CopyTo(packet, 1);
        packet[^1] = (byte)'!';
        writer.SendData(user, packet);
    }

    void ISelGateMiscSession.CloseClientSocket() => CloseClientSocket();

    public void ProcessServerData(ISelGateGameServerConnection server, ReadOnlySpan<byte> data)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (ServerPacketHandler is null)
            throw new InvalidOperationException("No SelGate server-packet handler is configured.");
        ServerPacketHandler(server, data);
    }

    public void ProcessClientData(ReadOnlySpan<byte> data, ref bool succeed)
    {
        if (ClientPacketHandler is null)
            throw new InvalidOperationException("No SelGate client-packet handler is configured.");
        ClientPacketHandler(data, ref succeed);
    }
}
