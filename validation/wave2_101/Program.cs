using System.Collections.Concurrent;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

var runtime = new Runtime();
using var client = new TIocpTcpClient(runtime);
var context = client.Add();
var start = new ManualResetEventSlim(false);
var failures = new ConcurrentQueue<Exception>();
var activators = Enumerable.Range(0, 1000).Select(_ => Task.Run(() =>
{
    start.Wait();
    try { context.Active = true; }
    catch (Exception ex) { failures.Enqueue(ex); }
})).ToArray();
var closers = Enumerable.Range(0, 1000).Select(_ => Task.Run(() =>
{
    start.Wait();
    try { context.Close(); }
    catch (Exception ex) { failures.Enqueue(ex); }
})).ToArray();
start.Set();
await Task.WhenAll(activators.Concat(closers)).WaitAsync(TimeSpan.FromSeconds(10));
context.Close();
if (!failures.IsEmpty)
    throw new InvalidOperationException("Concurrent activation/close surfaced an exception.", failures.First());
Console.WriteLine($"Activation/close race check passed ({runtime.Created} sockets created, no caller exceptions).");

sealed class Runtime : IIocpTcpClientRuntime
{
    public int Created;
    public IIocpClientSocket CreateTcpSocket() { Interlocked.Increment(ref Created); return new FakeSocket(); }
    public void BindAnyEphemeral(IIocpClientSocket socket) { }
    public bool AssociateWithCompletionPort(IIocpClientSocket socket, TIocpTcpClientCore core, TIocpRemoteContext context) => true;
}

sealed class FakeSocket : IIocpClientSocket
{
    private readonly TaskCompletionSource _connect = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _closed = new();
    private int _disposed;
    public bool IsOpen => Volatile.Read(ref _disposed) == 0;
    public Task ConnectAsync(string address, ushort port, CancellationToken cancellationToken) => _connect.Task.WaitAsync(cancellationToken);
    public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closed.Token);
        await Task.Delay(Timeout.Infinite, linked.Token);
        return 0;
    }
    public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(buffer.Length);
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) _closed.Cancel();
    }
}
