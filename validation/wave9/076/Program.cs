using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LoginGateSendQueue.pas"));
int getBuffer = delphi.IndexOf("function TSendQueue.GetBuffer", StringComparison.Ordinal);
int resultDefault = delphi.IndexOf("Result := False;", getBuffer, StringComparison.Ordinal);
int activeGate = delphi.IndexOf("if InSend then", resultDefault, StringComparison.Ordinal);
Check(getBuffer >= 0 && resultDefault > getBuffer && activeGate > resultDefault,
    "LoginGate Delphi GetBuffer defaults false and enters its state machine only while InSend");

// This recovered policy describes the idle-completion result, but exercise the
// LoginGate production method below so the validator covers the integrated port.
Check(!Wave9_076_SendQueueCompletionPolicy.Complete(
    inSend: false, remainingBufferedBytes: 0, hasLeftBuffer: false, hasDynamicPacket: false,
    postNextBufferSend: () => throw new Exception("idle completion unexpectedly posted"),
    moveAndPostDynamicPacket: () => throw new Exception("idle completion unexpectedly moved a packet")),
    "recovered policy records Delphi's idle result");

var transport = new RecordingTransport();
using var queueOwner = new TSendQueue(1, transport);
SendQueueNode node = queueOwner.GetSendQueue() ?? throw new Exception("queue allocation");
Check(!node.IsSending, "fresh queue has no outstanding send");
Check(!queueOwner.GetBuffer(node), "production LoginGate GetBuffer returns false for an idle queue");
Check(!node.IsSending && transport.PostCount == 0, "idle completion leaves state unchanged and posts nothing");

byte[] fixedPayload = Enumerable.Range(0, TSendQueue.SEND_BLOCK_LEN + 100)
    .Select(index => (byte)(index % 251)).ToArray();
Check(queueOwner.AddBuffer(node, fixedPayload) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK,
    "fixed-buffer packet is accepted");
Check(transport.PostCount == 1 && transport.Posts[^1].Length == TSendQueue.SEND_BLOCK_LEN,
    "the first fixed-buffer chunk is submitted");
Check(queueOwner.GetBuffer(node), "completion posts the remaining fixed-buffer bytes");
Check(transport.Posts[^1].Length == 100, "continuation is limited to remaining fixed-buffer bytes");
Check(queueOwner.GetBuffer(node) && !node.IsSending,
    "completion succeeds once the fixed buffer drains");
Check(transport.Posts.TakeLast(2).SelectMany(bytes => bytes).SequenceEqual(fixedPayload),
    "fixed-buffer sends preserve packet contents and order");

byte[] fullBufferPayload = Enumerable.Range(0, TSendQueue.SEND_BUFFER_LEN)
    .Select(index => (byte)(index % 239)).ToArray();
byte[] queuedPayload = Enumerable.Range(0, 200)
    .Select(index => (byte)(index % 127)).ToArray();
int dynamicStart = transport.PostCount;
Check(queueOwner.AddBuffer(node, fullBufferPayload) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK,
    "full fixed-buffer packet is accepted");
Check(queueOwner.AddBuffer(node, queuedPayload) == TSendQueue.ADD_BUFFER_TO_QUEUE_OK,
    "packet that cannot fit is queued dynamically");
Check(node.DynamicPacketCount == 1, "overflow packet waits in the dynamic queue");
int completionCount = 0;
while (node.IsSending && completionCount++ < 100)
    Check(queueOwner.GetBuffer(node), "fixed/dynamic completion callback succeeds");
Check(!node.IsSending && node.DynamicPacketCount == 0,
    "completion drains fixed data and then transfers the dynamic packet");
Check(transport.Posts.Skip(dynamicStart).SelectMany(bytes => bytes)
        .SequenceEqual(fullBufferPayload.Concat(queuedPayload)),
    "dynamic packet transfer preserves FIFO order after fixed-buffer data");

int sendsBeforeFree = transport.PostCount;
Check(queueOwner.FreeSendQueue(node), "queue can be freed");
Check(queueOwner.GetBuffer(node), "production LoginGate GetBuffer preserves freed-queue success short-circuit");
Check(transport.PostCount == sendsBeforeFree, "freed completion posts nothing");

Console.WriteLine("Wave9/076 LoginGate SendQueue completion checks passed.");

sealed class RecordingTransport : ILoginGateSendQueueTransport
{
    public List<byte[]> Posts { get; } = [];
    public int PostCount => Posts.Count;
    public bool PostSend(SendQueueNode queue, ReadOnlyMemory<byte> bytes, out int errorCode)
    {
        Posts.Add(bytes.ToArray());
        errorCode = 0;
        return true;
    }
    public void FreeSocket(object? socket) { }
}
