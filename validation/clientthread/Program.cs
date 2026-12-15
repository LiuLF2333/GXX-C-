using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;

sealed class Host : ILoginGateClientThreadHost
{
    public Encoding LegacyEncoding => Encoding.Latin1;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(TClientThread client, bool connected) { }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) { }
}

static class Program
{
    static async Task Main()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var acceptedTask = listener.AcceptSocketAsync();
        var client = new TClientThread(new Host()) { ServerIP = "127.0.0.1", ServerPort = port, DisconnectReConnect = true };
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondRead = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        int callbackIndex = 0;
        int connectCount = 0;
        int closeCount = 0;
        client.OnConnectEvent = (_, state) =>
        {
            if (!state) return;
            if (Interlocked.Increment(ref connectCount) == 1) connected.TrySetResult();
            else reconnected.TrySetResult();
        };
        client.OnCloseEvent = _ =>
        {
            if (Interlocked.Increment(ref closeCount) == 2) secondClosed.TrySetResult();
        };
        client.OnReadEvent = (sender, memory, _) =>
        {
            callbackIndex++;
            string text = Encoding.ASCII.GetString(memory.Span);
            if (callbackIndex == 1)
            {
                sender.ReaderDone(1);
                firstRead.TrySetResult();
            }
            else
            {
                sender.ReaderDone((uint)memory.Length);
                secondRead.TrySetResult(text);
            }
        };

        client.Active = true;
        await connected.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using Socket server = await acceptedTask.WaitAsync(TimeSpan.FromSeconds(5));
        await server.SendAsync(Encoding.ASCII.GetBytes("abc"));
        await firstRead.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await server.SendAsync(Encoding.ASCII.GetBytes("de"));
        string accumulated = await secondRead.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (accumulated != "bcde") throw new Exception($"receive compaction failed: {accumulated}");

        client.SendBuffer(Encoding.ASCII.GetBytes("hi"));
        byte[] received = new byte[2];
        int count = await server.ReceiveAsync(received);
        if (count != 2 || Encoding.ASCII.GetString(received) != "hi") throw new Exception("send path failed");

        // Clearing Active interrupts this connected socket event loop. With
        // auto-reconnect enabled, normal cleanup reconnects after its four-second wait.
        var nextAcceptedTask = listener.AcceptSocketAsync();
        client.Active = false;
        server.Dispose();
        using Socket reconnectedServer = await nextAcceptedTask.WaitAsync(TimeSpan.FromSeconds(8));
        await reconnected.Task.WaitAsync(TimeSpan.FromSeconds(2));
        if (connectCount != 2) throw new Exception($"Active=false reconnect count was {connectCount}");

        // The deliberate shutdown sequence disables reconnect before Active=false.
        client.DisconnectReConnect = false;
        client.Active = false;
        await secondClosed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var acceptCancellation = new CancellationTokenSource();
        var unexpectedThirdConnection = listener.AcceptSocketAsync(acceptCancellation.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(4200));
        if (connectCount != 2 || unexpectedThirdConnection.IsCompleted)
            throw new Exception("Disabling DisconnectReConnect did not keep the client closed");
        acceptCancellation.Cancel();
        try { await unexpectedThirdConnection; }
        catch (OperationCanceledException) { }
        await client.DisposeAsync();
        listener.Stop();
        Console.WriteLine("loopback connect, receive/partial-consume, send, Active=false reconnect, and deliberate close passed");
    }
}
