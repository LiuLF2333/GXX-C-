using System;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Adapter that exposes the concrete Delphi-shaped <see cref="TSessionObj"/>
/// as the host-facing <see cref="ILoginGateSession"/> contract.  LoginGate's
/// application loop uses the contract while the packet implementation keeps
/// its original fields and pointer-like ownership rules.  Keeping this bridge
/// explicit avoids a second, subtly different session state machine.
/// </summary>
public sealed class LoginGateSessionAdapter : ILoginGateSession, ILoginGateUser
{
    private TUserObj _user;
    private IGameServerConnection? _gameServer;
    private ILoginGateSessionServer? _serverAdapter;

    public LoginGateSessionAdapter(TSessionObj session, TUserObj user)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        Session.m_pUserOBJ = user;
    }

    public TSessionObj Session { get; }
    public TUserObj User => _user;
    ILoginGateSession? ILoginGateUser.Session => this;
    public string IpAddress => _user.pszIPAddr;

    public IGameServerConnection? GameServer
    {
        get => _gameServer;
        set
        {
            _gameServer = value;
            _serverAdapter = value is null ? null :
                value as ILoginGateSessionServer ?? new LoginGateServerAdapter(value);
            Session.m_tLastGameSvr = _serverAdapter;
        }
    }

    public bool CanSetSecondPassword
    {
        get => Session.m_IsCanSetL2Password;
        set => Session.m_IsCanSetL2Password = value;
    }

    public bool CanCheckSecondPassword
    {
        get => Session.m_IsCanCheckL2Password;
        set => Session.m_IsCanCheckL2Password = value;
    }

    public void ProcessServerData(IGameServerConnection source, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_gameServer is null || !ReferenceEquals(source, _gameServer))
            GameServer = source;
        Session.ProcessSvrData(Session.m_tLastGameSvr!, data.Span);
    }

    public bool ProcessClientData(ReadOnlySpan<byte> data, ref bool cdPacket)
    {
        var succeed = true;
        Session.ProcessCltData(data, ref succeed, cdPacket);
        return succeed;
    }

    public void DelayClose(int milliseconds)
    {
        Session.DelayClose(unchecked((uint)Math.Max(0, milliseconds)));
    }

    public void DeletePendingSendSocket()
    {
        Session.m_tIOCPSender?.DeleteSocket(_user);
    }

    public void Recreate()
    {
        Session.ReCreate();
        Session.m_pUserOBJ = _user;
    }

    public void Bind(ILoginGateUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user is not LoginGateSessionAdapter other)
            throw new ArgumentException("LoginGate sessions must be bound to a concrete user adapter.", nameof(user));
        _user = other.User;
        Session.m_pUserOBJ = _user;
    }

    public void UserEnter() => Session.UserEnter();
    public void UserLeave() => Session.UserLeave();

    /// <summary>Bridges the host's server connection to the packet relay contract.</summary>
    public sealed class LoginGateServerAdapter : ILoginGateSessionServer, IGameServerConnection
    {
        private readonly IGameServerConnection _connection;
        private readonly Action<ReadOnlyMemory<byte>> _send;

        public LoginGateServerAdapter(IGameServerConnection connection,
            Action<ReadOnlyMemory<byte>>? send = null)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            // IGameServerConnection intentionally exposes read/status state only;
            // production hosts must provide the send callback.  Failing loudly
            // here preserves Delphi's required SendBuffer side effect instead of
            // silently dropping login/leave notifications.
            _send = send ?? (buffer => throw new InvalidOperationException(
                "A server SendBuffer callback is required for LoginGate session relay."));
        }

        public bool Active => _connection.Active;
        public string ServerIp => _connection.ServerIp;
        public int ServerPort => _connection.ServerPort;
        public uint KeepAliveTick { get => _connection.KeepAliveTick; set => _connection.KeepAliveTick = value; }
        public void SendBuffer(ReadOnlyMemory<byte> buffer) => _send(buffer);
    }
}
