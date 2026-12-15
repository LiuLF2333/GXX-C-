using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiSendQueue.pas"));
int initialResult = delphi.IndexOf("Result := False;", StringComparison.Ordinal);
int activeGate = delphi.IndexOf("if InSend then", initialResult, StringComparison.Ordinal);
Check(initialResult >= 0 && activeGate > initialResult,
    "Delphi initializes GetBuffer result false before checking InSend");
Check(Wave9_077_SendQueueIdleCompletionPolicy.CompleteWithoutActiveSend() == false,
    "recovered idle GetBuffer result is false");

var transport = new RecordingTransport();
using var queueOwner = new TSendQueue(1, transport);
SendQueueNode node = queueOwner.GetSendQueue() ?? throw new Exception("queue allocation");
Check(!node.IsSending, "new queue has no outstanding send");
bool managedResult = queueOwner.GetBuffer(node);
Check(!managedResult,
    "current C# GetBuffer returns Delphi's false result while idle");
Check(transport.PostCount == 0, "idle completion does not post a send");

// A released node has a distinct short-circuit: FreeSendQueue marks it freed
// and clears all state, then a late completion reports success without touching
// the transport. This mirrors the native owner racing an outstanding IOCP
// completion with socket teardown.
Check(queueOwner.AddBuffer(node, new byte[] { 1, 2, 3 }) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK,
    "seed a send before releasing the queue");
int postsBeforeRelease = transport.PostCount;
Check(postsBeforeRelease == 1 && node.IsSending,
    "seed packet posts one outstanding send");
Check(queueOwner.FreeSendQueue(node), "queue release succeeds");
Check(!node.IsSending && node.DynamicPacketCount == 0 && node.CurrentSendBuffer.IsEmpty,
    "released queue clears pending send state");
Check(queueOwner.GetBuffer(node),
    "released GetBuffer takes its success short-circuit");
Check(transport.PostCount == postsBeforeRelease,
    "released completion does not post another send");

Console.WriteLine("Wave9/077 SendQueue idle and released completion checks passed.");

sealed class RecordingTransport : ILoginGateSendQueueTransport
{
    public int PostCount { get; private set; }
    public bool PostSend(SendQueueNode queue, ReadOnlyMemory<byte> bytes, out int errorCode)
    {
        PostCount++;
        errorCode = 0;
        return true;
    }
    public void FreeSocket(object? socket) { }
}
