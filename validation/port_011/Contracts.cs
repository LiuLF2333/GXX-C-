namespace GameOfGeeM2.CSharp.SelGate;

public static class AcceptExConstants
{
    public const int MAX_GAME_USER = 1000, MAX_LOGIN_USER = 1048, MAX_SERVER_COUNT = 32, MAX_WORK_THREAD = 32;
}

public interface IGameServerConnection { bool Active { get; } }
public delegate void TOnCompPortEvent(object sender, IntPtr port);
public delegate void TOnClientEvent(object sender);

public sealed class TUserManager : IDisposable
{
    public TUserManager(int max) { }
    public void Dispose() { }
}
public sealed class TIOCPWriter : IDisposable
{
    public TIOCPWriter(int max, TUserManager users) { }
    public void Dispose() { }
}
public sealed class TIOCPReader : IDisposable
{
    public TIOCPReader(int max, TIOCPWriter writer, TUserManager users) { }
    public void Dispose() { }
}
public sealed class TAcceptExWorkedThread
{
    public TAcceptExWorkedThread(TIOCPWriter writer, TIOCPReader reader, TIOCPAccepter accepter, IntPtr completionPort) { }
}
public sealed class TIOCPAccepter : IAsyncDisposable
{
    private readonly List<(int port, IGameServerConnection client)> _servers = new();
    private bool _active;
    public TIOCPAccepter(int max, TUserManager users, IpAddrFilter? addressFilter = null) { AddressFilter = addressFilter; }
    public IpAddrFilter? AddressFilter { get; }
    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            if (value) OnInitCompPortFinished?.Invoke(this, IntPtr.Zero);
            else OnCleanupComPortEnd?.Invoke(this, IntPtr.Zero);
        }
    }
    public int ThreadCount { get; set; }
    public TIOCPWriter? SendSocket { get; set; }
    public TIOCPReader? RecvSocket { get; set; }
    public event TOnCompPortEvent? OnInitCompPortFinished;
    public event TOnCompPortEvent? OnCleanupComPortEnd;
    public void InitServer(int port, IGameServerConnection client) => _servers.Add((port, client));
    public ValueTask DisposeAsync() { _active = false; return ValueTask.CompletedTask; }
}
public sealed class TClientThread : IGameServerConnection, IDisposable
{
    public bool Active { get; set; }
    public bool DisconnectReConnect { get; set; } = true;
    public TOnClientEvent? OnCloseEvent { get; set; }
    public string ServerIP { get; set; } = string.Empty;
    public int ServerPort { get; set; }
    public bool IsDisposed { get; private set; }
    public void Dispose() => IsDisposed = true;
}
