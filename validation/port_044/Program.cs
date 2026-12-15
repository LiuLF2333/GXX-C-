using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected {Convert.ToHexString(expected)}, actual {Convert.ToHexString(actual)}");
}

var raw = new RunGateMessageHeader(RunGateWireProtocol.RunGateCode, 0x12345678, 0x2345, 0x3456, 0x789ABCDE, -3);
var rawBytes = raw.Encode();
Assert(rawBytes.Length == 20, "TM2MsgHeader must be 20 bytes");
AssertBytes(Convert.FromHexString("55AA55AA7856341245235634DEBC9A78FDFFFFFF"), rawBytes, "header little-endian layout");
Assert(RunGateMessageHeader.Decode(rawBytes) == raw, "header round trip");

var msg = new RunGateDefaultMessage(0x0102030405060708, 0x1122, 0x3344, 0x5566, 0x7788);
AssertBytes(Convert.FromHexString("08070605040302012211443366558877"), msg.Encode(), "default message layout");
Assert(RunGateDefaultMessage.Decode(msg.Encode()) == msg, "default message round trip");

var frame = RunGateWireProtocol.CreateOutgoingFrame(5, 91, 7, 3, msg, [1, 2, 3, 4]);
Assert(BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16)) == 20, "positive length includes default message");
Assert(frame.Length == 40, "frame length");
var rawFrame = RunGateWireProtocol.CreateOutgoingFrame(5, 92, 7, 0, null, [9, 8, 7]);
Assert(BinaryPrimitives.ReadInt32LittleEndian(rawFrame.AsSpan(16)) == -3, "raw payload uses negative length");

var decoder = new RunGateFrameDecoder();
var noiseAndFirstHalf = new byte[] { 0x11, 0x22, 0x33 }.Concat(frame[..26]).ToArray();
Assert(decoder.Feed(noiseAndFirstHalf).Count == 0, "fragment held pending completion");
Assert(decoder.BufferedByteCount == 26, "scanner discards junk but retains incomplete frame");
var decoded = decoder.Feed(frame[26..]);
Assert(decoded.Count == 1, "fragmented frame emitted exactly once");
Assert(decoded[0].Header == RunGateMessageHeader.Decode(frame), "decoded header matches");
Assert(decoded[0].DefaultMessage == msg, "positive frame contains default message");
AssertBytes([1, 2, 3, 4], decoded[0].Payload.Span, "payload after default message");
Assert(decoder.BufferedByteCount == 0, "consumed frame is removed");

var rawDecoded = new RunGateFrameDecoder().Feed(rawFrame).Single();
Assert(rawDecoded.DefaultMessage is null, "negative length does not decode default message");
AssertBytes([9, 8, 7], rawDecoded.Payload.Span, "negative raw payload preserved");

var compressed = RunGateWireProtocol.CreateCompressedFrame([1, 2, 3, 4, 5], _ => 0xCAFEBABE, _ => [0x78, 0x01]);
var compressedHeader = RunGateMessageHeader.Decode(compressed);
Assert(compressedHeader.Socket == unchecked((int)0xAA9AAA9A), "compressed packet uses second magic socket value");
Assert(compressedHeader.Identifier == RunGateWireProtocol.CompressedMessageIdentifier && compressedHeader.UserListIndex == 0xCAFEBABE, "compressed packet carries identifier and CRC");
Assert(compressedHeader.Length == 2, "compressed length");
var compressedDecoded = new RunGateFrameDecoder().Feed(compressed).Single();
Assert(compressedDecoded.IsCompressed && compressedDecoded.DefaultMessage is null, "compressed frame is not decoded as a default-message frame");
AssertBytes([0x78, 0x01], compressedDecoded.Payload.Span, "compressed bytes");
var noGain = RunGateWireProtocol.CreateCompressedFrame([1, 2], _ => 1, _ => [1, 2]);
AssertBytes([1, 2], noGain, "compression not used unless it shrinks");

var writer = new FakeWriter([2, 4]);
var queue = new RunGateSendQueue(maxSendBlock: 4);
queue.Add([10, 11, 12, 13, 14, 15]);
Assert(queue.SendPending(writer, 100) == 2, "partial send advances accepted bytes");
Assert(queue.PendingByteCount == 4 && !queue.CanSend, "partial send blocks with exact remainder");
Assert(queue.SendPending(writer, 150) == 0, "blocked queue waits inside 100ms backoff");
Assert(queue.SendPending(writer, 201) == 4, "queue retries after backoff");
Assert(queue.PendingByteCount == 0, "remainder drained");
AssertBytes([10, 11, 12, 13, 14, 15], writer.Accepted.ToArray(), "send order preserved");

var server = new FakeServerHost();
var connection = new RunGateConnection(4, new FakeWriter([]), server, 64);
connection.OnReceived(rawFrame);
Assert(server.Frames.Count == 1 && server.Frames[0].GateIndex == 4, "connection routes decoded frames to host");
connection.QueueMessage(5, 1, 2, 3, msg, []);
Assert(connection.PendingSendBytes == 36, "connection queues encoded socket output");
Assert(connection.OnWritable(0) == 36 && connection.PendingSendBytes == 0, "writable event drains queued output");

Console.WriteLine("RunSock protocol and send-queue checks passed.");

sealed class FakeWriter(IEnumerable<int> results) : IRunGateSocketWriter
{
    private readonly Queue<RunGateSendResult> _results = new(results.Select(x => new RunGateSendResult(x, x == 2)));
    public bool Connected => true;
    public List<byte> Accepted { get; } = [];
    public RunGateSendResult Send(ReadOnlyMemory<byte> buffer)
    {
        var result = _results.Count > 0 ? _results.Dequeue() : new RunGateSendResult(buffer.Length);
        if (result.BytesAccepted > 0) Accepted.AddRange(buffer.Span[..Math.Min(result.BytesAccepted, buffer.Length)].ToArray());
        return result;
    }
}

sealed class FakeServerHost : IRunGateServerHost
{
    public List<(int GateIndex, RunGateInboundFrame Frame)> Frames { get; } = [];
    public List<(int GateIndex, string Reason)> Errors { get; } = [];
    public void OnRunGateFrame(int gateIndex, RunGateInboundFrame frame) => Frames.Add((gateIndex, frame));
    public void OnRunGateProtocolError(int gateIndex, string reason) => Errors.Add((gateIndex, reason));
}
