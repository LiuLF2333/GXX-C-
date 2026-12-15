using System.Collections.Concurrent;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

var runtime = new FakeRuntime();
using var client = new TIocpTcpClient(runtime);
AssertEx.Check(client.IocpCore.RecvDataDefaultSize == 512, "Delphi default receive size");
client.IocpCore.RecvDataDefaultSize = 4;
var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var received = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
var sent = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
int disconnectCount = 0;
int sendCallbacks = 0;

client.OnContextConnect = (_, context) =>
{
    AssertEx.Check(context.Active, "active state set before connect callback");
    connected.TrySetResult();
};
client.OnContextDisconnect = (_, _, socket) =>
{
    Interlocked.Increment(ref disconnectCount);
    AssertEx.Check(socket is not null, "disconnect carries the old socket");
    disconnected.TrySetResult();
};
client.OnRecvDataBuffer = (_, _, data, length, workerId) =>
{
    AssertEx.Check(length == (uint)data.Length, "receive callback length");
    AssertEx.Check(workerId == unchecked((uint)Environment.CurrentManagedThreadId), "receive callback reports its managed completion thread ID");
    AssertEx.Check(workerId != 0, "receive callback worker ID is not hard-coded zero");
    received.TrySetResult(data);
};
var sendParts = new ConcurrentQueue<byte>();
client.OnSendDataBuffer = (_, _, data, length, workerId) =>
{
    AssertEx.Check(workerId == unchecked((uint)Environment.CurrentManagedThreadId), "send callback reports its managed completion thread ID");
    AssertEx.Check(workerId != 0, "send callback worker ID is not hard-coded zero");
    Interlocked.Increment(ref sendCallbacks);
    AssertEx.Check(length == (uint)data.Length, "send callback length");
    foreach (byte value in data) sendParts.Enqueue(value);
    if (sendParts.Count >= 5) sent.TrySetResult(sendParts.ToArray());
};
client.OnError = (_, message, _, _) => throw new InvalidOperationException("unexpected socket error callback: " + message);

var context = client.Add();
context.Address = "127.0.0.1";
context.Port = 7000;
context.Active = true;
AssertEx.Check(client.Count == 1 && ReferenceEquals(client[0], context), "context collection and indexing");
AssertEx.Check(runtime.Created == 1 && runtime.Bound == 1 && runtime.Associated == 1, "socket setup sequence");
AssertEx.Check(context.IsConnecting && !context.Active, "active becomes true after async connect completes");

runtime.LastSocket!.CompleteConnect();
await connected.Task.WaitAsync(TimeSpan.FromSeconds(2));
AssertEx.Check(context.Active && !context.IsConnecting, "connected context state");

context.PostSendBuffer(new byte[] { 1, 2, 3, 4, 5, 6 }, 5);
var sentBytes = await sent.Task.WaitAsync(TimeSpan.FromSeconds(2));
AssertEx.Check(sentBytes.SequenceEqual(new byte[] { 1, 2, 3, 4, 5 }), "partial send completion and input snapshot");
AssertEx.Check(sendCallbacks >= 3, "each partial send is reported");

runtime.LastSocket.PushReceive(new byte[] { 8, 9, 10 });
var recvBytes = await received.Task.WaitAsync(TimeSpan.FromSeconds(2));
AssertEx.Check(recvBytes.SequenceEqual(new byte[] { 8, 9, 10 }), "receive callback delivers bytes");

context.Active = false;
await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(2));
AssertEx.Check(!context.Active && runtime.LastSocket.IsDisposed, "deactivate closes socket and resets state");
AssertEx.Check(disconnectCount == 1, "single disconnect callback");
context.Active = false;
await Task.Delay(50);
AssertEx.Check(disconnectCount == 1, "deactivate is idempotent");

client.ClearContexts();
AssertEx.Check(client.Count == 0 && context.Socket is null, "clear closes and removes contexts");
AssertEx.Check(client[-1] is null && client[0] is null, "out of range lookup returns null");

var failingRuntime = new FakeRuntime { FailConnect = true };
using var failedClient = new TIocpTcpClient(failingRuntime);
var failedDisconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
int publicErrorCount = 0;
failedClient.OnError = (_, _, _, _) => publicErrorCount++;
failedClient.OnContextDisconnect = (_, _, _) => failedDisconnected.TrySetResult();
var failed = failedClient.Add();
failed.Address = "127.0.0.1";
failed.Port = 1234;
failed.Active = true;
failingRuntime.LastSocket!.CompleteConnectFailure();
await failedDisconnected.Task.WaitAsync(TimeSpan.FromSeconds(2));
AssertEx.Check(!failed.Active && !failed.IsConnecting && failed.Socket is null, "failed connect resets the remote context");
AssertEx.Check(publicErrorCount == 0, "ConnectEx failure closes through disconnect path without public error event");

Console.WriteLine("IocpTcpClient compatibility checks passed.");

sealed class FakeRuntime : IIocpTcpClientRuntime
{
    public int Created { get; private set; }
    public int Bound { get; private set; }
    public int Associated { get; private set; }
    public bool FailConnect { get; init; }
    public FakeSocket? LastSocket { get; private set; }
    public IIocpClientSocket CreateTcpSocket() { Created++; return LastSocket = new FakeSocket(FailConnect); }
    public void BindAnyEphemeral(IIocpClientSocket socket) { Bound++; AssertEx.Check(socket is FakeSocket, "runtime owns socket"); }
    public bool AssociateWithCompletionPort(IIocpClientSocket socket, TIocpTcpClientCore core, TIocpRemoteContext context)
    {
        Associated++;
        AssertEx.Check(socket is FakeSocket && core.Owner is not null && context.Owner is not null, "completion association context");
        return true;
    }
}

sealed class FakeSocket(bool failConnect) : IIocpClientSocket
{
    private readonly TaskCompletionSource _connect = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _disposed = new();
    private readonly ConcurrentQueue<byte[]> _received = new();
    private readonly SemaphoreSlim _receiveReady = new(0);
    private readonly ConcurrentQueue<byte> _sent = new();
    private int _isDisposed;
    public bool IsOpen => Volatile.Read(ref _isDisposed) == 0;
    public bool IsDisposed => !IsOpen;
    public Task ConnectAsync(string address, ushort port, CancellationToken cancellationToken)
    {
        AssertEx.Check(address == "127.0.0.1" && port is 7000 or 1234, "destination address and port");
        return _connect.Task.WaitAsync(cancellationToken);
    }
    public void CompleteConnect()
    {
        if (failConnect) throw new InvalidOperationException("this fake is configured to fail");
        _connect.TrySetResult();
    }
    public void CompleteConnectFailure() => _connect.TrySetException(new SocketException((int)SocketError.ConnectionRefused));
    public void PushReceive(byte[] data) { _received.Enqueue(data); _receiveReady.Release(); }
    public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposed.Token);
        await _receiveReady.WaitAsync(linked.Token);
        if (!_received.TryDequeue(out var data)) return 0;
        int count = Math.Min(data.Length, buffer.Length);
        data.AsSpan(0, count).CopyTo(buffer.Span);
        if (count < data.Length) PushReceive(data[count..]);
        return count;
    }
    public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int count = Math.Min(2, buffer.Length);
        foreach (byte value in buffer.Span[..count]) _sent.Enqueue(value);
        return ValueTask.FromResult(count);
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 0) _disposed.Cancel();
    }
}

static class AssertEx
{
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
