using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;

var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
try
{
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    Task<Socket> accepted = listener.AcceptSocketAsync();
    await using var client = new TClientThread(new TestHost())
    {
        ServerIP = "127.0.0.1",
        ServerPort = port,
        DisconnectReConnect = false
    };

    var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var stagedInitial = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var stagedNext = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
    int initialLength = 100 * 1024;
    byte[]? first = null;
    int nextReadExpected = 0;
    client.OnConnectEvent = (_, state) => { if (state) connected.TrySetResult(); };
    client.OnReadEvent = (_, memory, length) =>
    {
        if (length == initialLength)
        {
            first = memory.ToArray();
            stagedInitial.TrySetResult();
        }
        else if (Volatile.Read(ref nextReadExpected) != 0)
        {
            stagedNext.TrySetResult(memory.ToArray());
        }
    };

    client.Active = true;
    await connected.Task.WaitAsync(TimeSpan.FromSeconds(5));
    using Socket server = await accepted.WaitAsync(TimeSpan.FromSeconds(5));

    byte[] initial = Enumerable.Range(0, initialLength).Select(i => (byte)(i * 31 + 7)).ToArray();
    await SendAllAsync(server, initial);
    await stagedInitial.Task.WaitAsync(TimeSpan.FromSeconds(5));
    if (first is null || !first.AsSpan().SequenceEqual(initial))
        throw new InvalidOperationException("Initial unread bytes were not retained in order.");

    byte[] continuation = Enumerable.Range(0, 32 * 1024).Select(i => (byte)(i * 17 + 3)).ToArray();
    Volatile.Write(ref nextReadExpected, 1);
    await SendAllAsync(server, continuation);
    byte[] combined = await stagedNext.Task.WaitAsync(TimeSpan.FromSeconds(5));
    byte[] expected = [.. initial, .. continuation.AsSpan(0, TClientThread.ReadBufferLength - initial.Length)];
    if (combined.Length != TClientThread.ReadBufferLength || !combined.AsSpan().SequenceEqual(expected))
        throw new InvalidOperationException($"Expected the first {expected.Length} unread bytes, got {combined.Length}.");

    Console.WriteLine("LoginGate receive buffer respects remaining Delphi buffer capacity.");
}
finally
{
    listener.Stop();
}

static async Task SendAllAsync(Socket socket, byte[] bytes)
{
    int sent = 0;
    while (sent < bytes.Length)
    {
        int count = await socket.SendAsync(bytes.AsMemory(sent), SocketFlags.None);
        if (count <= 0) throw new IOException("The loopback peer closed while sending test bytes.");
        sent += count;
    }
}

sealed class TestHost : ILoginGateClientThreadHost
{
    public Encoding LegacyEncoding => Encoding.Latin1;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(TClientThread client, bool connected) { }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) { }
}
