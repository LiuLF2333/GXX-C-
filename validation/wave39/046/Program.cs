using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException(
            $"{message}: expected {Convert.ToHexString(expected)}, actual {Convert.ToHexString(actual)}");
}

static byte[] Header(int length, uint code = RunGateWireProtocol.RunGateCode, int socket = 0)
{
    return new RunGateMessageHeader(code, socket, 0, 0, 0, length).Encode();
}

static byte[] WireFrame(int socket, int payloadLength = 0, ushort identifier = 1)
{
    return RunGateWireProtocol.CreateOutgoingFrame(
        identifier, socket, 0, 0, null, new byte[payloadLength]);
}

CheckDelphiSourceAnchors();
CheckWireProtocol();
CheckFrameDecoder();
CheckSendQueue();
CheckConnectionLifecycle();
CheckConnectionWritableAndCleanup();
CheckHostCallbackIsolation();
CheckConcurrency();

Console.WriteLine("Wave 39 / 046 RunSock lifecycle and frame parity checks passed.");

static void CheckDelphiSourceAnchors()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RunSock.pas"));

    int sendStart = source.IndexOf("procedure TSocketThread.SendBuffer;", StringComparison.Ordinal);
    int addStart = source.IndexOf("procedure TSocketThread.Add(", StringComparison.Ordinal);
    int runStart = source.IndexOf("procedure TSocketThread.Run;", StringComparison.Ordinal);
    int closeStart = source.IndexOf("procedure TRunSocket.CloseGate(", StringComparison.Ordinal);
    int buffersStart = source.IndexOf("procedure TRunSocket.ExecGateBuffers(", StringComparison.Ordinal);
    int readStart = source.IndexOf("procedure TRunSocket.SocketRead(", StringComparison.Ordinal);
    int writeStart = source.IndexOf("procedure TRunSocket.SocketWrite(", StringComparison.Ordinal);
    Assert(sendStart >= 0 && addStart > sendStart && runStart > addStart && closeStart > runStart &&
           buffersStart > closeStart &&
           readStart > buffersStart && writeStart > readStart, "Delphi RunSock source procedures are present");

    string send = source[sendStart..addStart];
    string add = source[addStart..runStart];
    string close = source[closeStart..buffersStart];
    string buffers = source[buffersStart..readStart];
    string read = source[readStart..writeStart];
    string write = source[writeStart..];

    Assert(add.Contains("if m_Gate.boStop then", StringComparison.Ordinal) &&
           add.Contains("MsgHeader.nLength := SizeOf(TDefaultMessage) + BufferLen", StringComparison.Ordinal) &&
           add.Contains("MsgHeader.nLength := -BufferLen", StringComparison.Ordinal),
        "Delphi Add is a stopped-gate no-op and encodes positive/negative frame lengths");
    Assert(send.Contains("MyGetTickCount - m_Gate.dwCanSendTick > 100", StringComparison.Ordinal) &&
           send.Contains("(nSendLen > 0) and (nSendLen < nSendBlock)", StringComparison.Ordinal) &&
           send.Contains("WSAEWOULDBLOCK", StringComparison.Ordinal) &&
           send.Contains("m_TempSendStream.Length := m_TempSendStream.Length + nSendLen", StringComparison.Ordinal),
        "Delphi SendBuffer has strict >100ms retry, partial-send blocking, and accepted-byte advancement");
    Assert(close.Contains("if Gate.Socket = Socket then", StringComparison.Ordinal) &&
           close.Contains("FreeAndNiL(Gate.Buffer)", StringComparison.Ordinal) &&
           close.Contains("Gate.SocketThread.WaitFor", StringComparison.Ordinal),
        "Delphi CloseGate checks socket identity, waits for the worker, and frees receive state");
    Assert(buffers.Contains("nCheckMsgLen := abs(MsgHeader.nLength) + SizeOf(TM2MsgHeader)", StringComparison.Ordinal) &&
           buffers.Contains("(nCheckMsgLen < $8000)", StringComparison.Ordinal) &&
           buffers.Contains("if nLen < nCheckMsgLen then", StringComparison.Ordinal),
        "Delphi ExecGateBuffers uses the absolute bounded frame extent and retains incomplete frames");
    Assert(read.Contains("if Gate.Socket = Socket then", StringComparison.Ordinal) &&
           read.Contains("Socket.ReceiveBuf", StringComparison.Ordinal),
        "Delphi SocketRead checks socket identity while draining received chunks");
    Assert(write.Contains("if (Gate.Socket = Socket)", StringComparison.Ordinal) &&
           write.Contains("Gate.boCanSend := True", StringComparison.Ordinal),
        "Delphi SocketWrite ignores stale sockets and immediately re-enables sends");
}

static void CheckWireProtocol()
{
    var header = new RunGateMessageHeader(
        RunGateWireProtocol.RunGateCode, 0x12345678, 0x2345, 0x3456, 0x789ABCDE, -3);
    byte[] encodedHeader = header.Encode();
    Assert(encodedHeader.Length == 20, "TM2MsgHeader is 20 bytes");
    AssertBytes(
        Convert.FromHexString("55AA55AA7856341245235634DEBC9A78FDFFFFFF"), encodedHeader,
        "TM2MsgHeader little-endian layout");
    Assert(RunGateMessageHeader.Decode(encodedHeader) == header, "header round-trips");

    var message = new RunGateDefaultMessage(
        0x0102030405060708, 0x1122, 0x3344, 0x5566, 0x7788);
    AssertBytes(
        Convert.FromHexString("08070605040302012211443366558877"), message.Encode(),
        "TDefaultMessage little-endian layout");
    Assert(RunGateDefaultMessage.Decode(message.Encode()) == message, "default message round-trips");

    byte[] positive = RunGateWireProtocol.CreateOutgoingFrame(6, 91, 7, 3, message, [1, 2, 3, 4]);
    RunGateInboundFrame positiveFrame = new RunGateFrameDecoder().Feed(positive).Single();
    Assert(BinaryPrimitives.ReadInt32LittleEndian(positive.AsSpan(16)) == 20,
        "positive frame length includes the 16-byte default message");
    Assert(positive.Length == 40 && positiveFrame.DefaultMessage == message &&
           positiveFrame.Payload.Span.SequenceEqual(new byte[] { 1, 2, 3, 4 }),
        "positive frame preserves default message and later payload");

    byte[] raw = RunGateWireProtocol.CreateOutgoingFrame(6, 92, 7, 0, null, [9, 8, 7]);
    Assert(BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(16)) == -3,
        "raw outgoing payload uses a negative length");
    RunGateInboundFrame rawFrame = new RunGateFrameDecoder().Feed(raw).Single();
    Assert(rawFrame.DefaultMessage is null && rawFrame.Payload.Span.SequenceEqual(new byte[] { 9, 8, 7 }),
        "negative frame body is raw payload");

    byte[] messageOnly = RunGateWireProtocol.CreateOutgoingFrame(6, 93, 7, 0, message, []);
    byte[] empty = RunGateWireProtocol.CreateOutgoingFrame(6, 94, 7, 0, null, []);
    Assert(BinaryPrimitives.ReadInt32LittleEndian(messageOnly.AsSpan(16)) == 16 &&
           BinaryPrimitives.ReadInt32LittleEndian(empty.AsSpan(16)) == 0 &&
           empty.Length == 20,
        "default-only and empty outgoing frames match TSocketThread.Add lengths");

    byte[] compressed = RunGateWireProtocol.CreateCompressedFrame(
        [1, 2, 3, 4, 5], _ => 0xCAFEBABE, _ => [0x78, 0x01]);
    RunGateMessageHeader compressedHeader = RunGateMessageHeader.Decode(compressed);
    RunGateInboundFrame compressedFrame = new RunGateFrameDecoder().Feed(compressed).Single();
    Assert(compressedHeader.Socket == unchecked((int)RunGateWireProtocol.RunGateCodeX) &&
           compressedHeader.Identifier == RunGateWireProtocol.CompressedMessageIdentifier &&
           compressedHeader.UserListIndex == 0xCAFEBABE && compressedHeader.Length == 2,
        "compressed frame carries marker, identifier, CRC, and compressed length");
    Assert(compressedFrame.IsCompressed && compressedFrame.DefaultMessage is null &&
           compressedFrame.Payload.Span.SequenceEqual(new byte[] { 0x78, 0x01 }),
        "compressed frame bypasses default-message decoding");
    AssertBytes([1, 2],
        RunGateWireProtocol.CreateCompressedFrame([1, 2], _ => 1, _ => [1, 2]),
        "compression result is discarded unless strictly smaller");
}

static void CheckFrameDecoder()
{
    byte[] first = WireFrame(1, 3);
    byte[] second = WireFrame(2, 5, identifier: 9);
    byte[] zero = Header(0);
    byte[] stream = [0x11, 0x22, 0x33, .. first, .. second, .. zero];

    var bytewise = new RunGateFrameDecoder();
    var bytewiseFrames = new List<RunGateInboundFrame>();
    foreach (byte value in stream)
        bytewiseFrames.AddRange(bytewise.Feed([value]));
    Assert(bytewiseFrames.Count == 3 && bytewiseFrames[0].Header.Socket == 1 &&
           bytewiseFrames[1].Header.Socket == 2 && bytewiseFrames[1].Header.Identifier == 9 &&
           bytewiseFrames[2].Header.Length == 0 && bytewise.BufferedByteCount == 0,
        "byte-at-a-time input resynchronizes past noise and emits concatenated frames once");

    const int largestBody = 0x7FFF - RunGateMessageHeader.Size;
    byte[] largest = WireFrame(7, largestBody);
    byte[] following = WireFrame(8, 2);
    byte[] largeStream = [.. largest, .. following];
    var largeDecoder = new RunGateFrameDecoder();
    var largeFrames = new List<RunGateInboundFrame>();
    for (int offset = 0; offset < largeStream.Length; offset += 0x4000)
    {
        int length = Math.Min(0x4000, largeStream.Length - offset);
        largeFrames.AddRange(largeDecoder.Feed(largeStream.AsSpan(offset, length)));
    }
    Assert(largeFrames.Count == 2 && largeFrames[0].Body.Length == largestBody &&
           largeFrames[1].Header.Socket == 8 && largeDecoder.BufferedByteCount == 0,
        "0x7FFF total frame is accepted and a following frame remains aligned");

    const int tooLargeBody = 0x8000 - RunGateMessageHeader.Size;
    byte[] tooLarge = WireFrame(9, tooLargeBody);
    byte[] afterTooLarge = WireFrame(10, 1);
    var boundaryDecoder = new RunGateFrameDecoder();
    var acceptedAfterBadLength = boundaryDecoder.Feed([.. tooLarge, .. afterTooLarge]);
    Assert(tooLarge.Length == 0x8000 && acceptedAfterBadLength.Count == 1 &&
           acceptedAfterBadLength[0].Header.Socket == 10 && boundaryDecoder.BufferedByteCount == 0,
        "0x8000 total frame is rejected and bytewise scanning recovers the next frame");

    var minValueDecoder = new RunGateFrameDecoder();
    Assert(minValueDecoder.Feed(Header(int.MinValue)).Count == 0 &&
           minValueDecoder.BufferedByteCount == RunGateMessageHeader.Size - 1,
        "Int32.MinValue length is rejected without overflow and leaves only the scan tail");
    var recoveredMin = minValueDecoder.Feed(following);
    Assert(recoveredMin.Count == 1 && recoveredMin[0].Header.Socket == 8,
        "decoder resynchronizes after Int32.MinValue corrupt header");

    var fragmentDecoder = new RunGateFrameDecoder();
    byte[] fragmented = RunGateWireProtocol.CreateOutgoingFrame(
        4, 12, 2, 3, new RunGateDefaultMessage(10, 20, 30, 40, 50), [77, 88, 99]);
    Assert(fragmentDecoder.Feed(fragmented.AsSpan(0, 19)).Count == 0 &&
           fragmentDecoder.BufferedByteCount == 19,
        "sub-header fragment is retained");
    Assert(fragmentDecoder.Feed(fragmented.AsSpan(19, 7)).Count == 0 &&
           fragmentDecoder.BufferedByteCount == 26,
        "valid incomplete header and body prefix are retained");
    RunGateInboundFrame completed = fragmentDecoder.Feed(fragmented.AsSpan(26)).Single();
    Assert(completed.Payload.Span.SequenceEqual(new byte[] { 77, 88, 99 }) &&
           fragmentDecoder.BufferedByteCount == 0,
        "completed fragmented frame emits once and clears its retain buffer");

    var negativeDecoder = new RunGateFrameDecoder();
    byte[] negative = WireFrame(13, 3);
    Assert(negativeDecoder.Feed(negative.AsSpan(0, 22)).Count == 0 &&
           negativeDecoder.Feed(negative.AsSpan(22)).Single().Body.Length == 3,
        "negative-length fragmented frame uses the absolute body extent");
}

static void CheckSendQueue()
{
    var partialWriter = new ScriptedWriter(
        new RunGateSendResult(2, WouldBlock: true),
        new RunGateSendResult(4));
    var partialQueue = new RunGateSendQueue(maxSendBlock: 4);
    partialQueue.Add([10, 11, 12, 13, 14, 15]);
    Assert(partialQueue.SendPending(partialWriter, 100) == 2,
        "partial send advances by accepted bytes");
    Assert(partialQueue.PendingByteCount == 4 && !partialQueue.CanSend &&
           partialWriter.RequestedLengths.SequenceEqual(new[] { 4 }),
        "partial would-block send retains the exact unsent suffix and blocks");
    Assert(partialQueue.SendPending(partialWriter, 200) == 0 &&
           partialWriter.RequestedLengths.Count == 1,
        "send retry stays blocked at the exact 100ms boundary");
    Assert(partialQueue.SendPending(partialWriter, 201) == 4 &&
           partialQueue.PendingByteCount == 0 && partialQueue.CanSend,
        "send retry resumes only after more than 100ms");
    AssertBytes([10, 11, 12, 13, 14, 15], partialWriter.Accepted.ToArray(),
        "partial sends preserve byte order");

    var fullWouldBlockWriter = new ScriptedWriter(new RunGateSendResult(4, WouldBlock: true));
    var fullWouldBlockQueue = new RunGateSendQueue(maxSendBlock: 4);
    fullWouldBlockQueue.Add([1, 2, 3, 4]);
    Assert(fullWouldBlockQueue.SendPending(fullWouldBlockWriter, 50) == 4 &&
           fullWouldBlockQueue.PendingByteCount == 0 && fullWouldBlockQueue.CanSend,
        "WouldBlock on a complete block does not disable sending");

    var zeroWriter = new ScriptedWriter(new RunGateSendResult(0, WouldBlock: true));
    var zeroQueue = new RunGateSendQueue(maxSendBlock: 3);
    zeroQueue.Add([1, 2, 3]);
    Assert(zeroQueue.SendPending(zeroWriter, 50) == 0 && zeroQueue.PendingByteCount == 3 &&
           !zeroQueue.CanSend && zeroWriter.RequestedLengths.Count == 1,
        "zero-byte would-block send breaks without spinning and preserves bytes");
    zeroQueue.MarkWritable();
    Assert(zeroQueue.SendPending(zeroWriter, 50) == 3 && zeroQueue.PendingByteCount == 0,
        "SocketWrite notification immediately clears the blocked state");

    var errorWriter = new ScriptedWriter(
        new RunGateSendResult(2, WouldBlock: false, ErrorCode: 10053),
        new RunGateSendResult(2));
    var errorQueue = new RunGateSendQueue(maxSendBlock: 4);
    errorQueue.Add([20, 21, 22, 23]);
    var logs = new List<string>();
    Assert(errorQueue.SendPending(errorWriter, 10, logs.Add) == 2 &&
           errorQueue.PendingByteCount == 2 && errorQueue.CanSend && logs.Count == 1,
        "non-would-block partial send logs the error and keeps the unsent suffix");
    Assert(errorQueue.SendPending(errorWriter, 10) == 2 && errorQueue.PendingByteCount == 0,
        "non-would-block partial send can be retried on the next pump");

    var clearWriter = new ScriptedWriter(new RunGateSendResult(2, WouldBlock: true));
    var clearQueue = new RunGateSendQueue(maxSendBlock: 4);
    clearQueue.Add([1, 2, 3, 4, 5, 6]);
    Assert(clearQueue.SendPending(clearWriter, 100) == 2 && !clearQueue.CanSend,
        "queue enters blocked state before clear");
    clearQueue.Clear();
    Assert(clearQueue.PendingByteCount == 0 && clearQueue.CanSend,
        "Clear discards pending output and resets send state");

    var disconnectedWriter = new ScriptedWriter { Connected = false };
    var disconnectedQueue = new RunGateSendQueue(maxSendBlock: 4);
    disconnectedQueue.Add([1, 2, 3]);
    Assert(disconnectedQueue.SendPending(disconnectedWriter, 0) == 0 &&
           disconnectedQueue.PendingByteCount == 3,
        "direct queue preserves bytes while its socket is disconnected");
    disconnectedWriter.Connected = true;
    Assert(disconnectedQueue.SendPending(disconnectedWriter, 0) == 3 &&
           disconnectedQueue.PendingByteCount == 0,
        "direct queue resumes once its socket is connected");

    var reentrantQueue = new RunGateSendQueue(maxSendBlock: 8);
    var reentrantWriter = new ScriptedWriter(new RunGateSendResult(2));
    reentrantWriter.OnSend = _ =>
    {
        reentrantWriter.OnSend = null;
        reentrantQueue.Clear();
        reentrantQueue.Add([0x90, 0x91]);
    };
    reentrantQueue.Add([1, 2, 3, 4]);
    Assert(reentrantQueue.SendPending(reentrantWriter, 0) == 2 &&
           reentrantQueue.PendingByteCount == 2 && reentrantQueue.CanSend,
        "reentrant Clear during Send replaces stale unsent data without suffix corruption");
    Assert(reentrantQueue.SendPending(reentrantWriter, 0) == 2 &&
           reentrantQueue.PendingByteCount == 0 &&
           reentrantWriter.Accepted.Skip(2).SequenceEqual(new byte[] { 0x90, 0x91 }),
        "queue remains usable after reentrant clear and re-add");
}

static void CheckConnectionLifecycle()
{
    byte[] trigger = WireFrame(33);
    var oldWriter = new ScriptedWriter();
    var newWriter = new ScriptedWriter();
    var host = new RecordingHost();
    var connection = new RunGateConnection(7, oldWriter, host, maxSendBlock: 32);

    Assert(connection.IsConnected && connection.ConnectionGeneration == 1,
        "new connection preserves the active generation-1 direct-use contract");
    long oldGeneration = connection.OnConnected(oldWriter);
    Assert(oldGeneration == 2 && connection.IsConnected, "OnConnected advances generation");

    Assert(connection.OnReceived(oldGeneration, trigger.AsSpan(0, 10)) &&
           connection.BufferedReceiveBytes == 10,
        "current generation receive retains a partial frame");
    connection.QueueMessage(1, 1, 2, 3, null, new byte[12]);
    Assert(connection.PendingSendBytes == 32, "current connection queues encoded output");

    long currentGeneration = connection.OnConnected(newWriter);
    Assert(currentGeneration == oldGeneration + 1 && connection.PendingSendBytes == 0 &&
           connection.BufferedReceiveBytes == 0,
        "reconnect starts with fresh receive and send buffers");
    Assert(!connection.OnReceived(oldGeneration, trigger) &&
           connection.BufferedReceiveBytes == 0 && host.Frames.Count == 0,
        "stale socket receive is ignored after reconnect");
    Assert(connection.OnWritable(oldGeneration, 0) == 0 &&
           newWriter.RequestedLengths.Count == 0,
        "stale socket writable event cannot send on the replacement socket");
    Assert(!connection.OnDisconnected(oldGeneration) && connection.IsConnected,
        "stale socket close cannot tear down the replacement connection");

    Assert(connection.OnReceived(currentGeneration, trigger) && host.Frames.Count == 1,
        "current generation receive is dispatched");
    connection.QueueMessage(2, 1, 2, 3, null, new byte[12]);
    Assert(connection.OnWritable(currentGeneration, 0) == 32 &&
           connection.PendingSendBytes == 0 && newWriter.Accepted.Count == 32,
        "replacement socket sends queued output");

    Assert(connection.OnDisconnected(currentGeneration) && !connection.IsConnected &&
           connection.PendingSendBytes == 0 && connection.BufferedReceiveBytes == 0,
        "disconnect clears connection state");
    Assert(!connection.OnDisconnected(currentGeneration),
        "duplicate disconnect is idempotent");
    Assert(!connection.OnReceived(currentGeneration, trigger) && host.Frames.Count == 1,
        "receive after disconnect is ignored");
    connection.QueueMessage(3, 1, 2, 3, null, []);
    Assert(connection.PendingSendBytes == 0 && connection.SendPending(0) == 0,
        "queueing and pumping after disconnect are harmless no-ops");

    long reconnected = connection.OnConnected();
    Assert(reconnected == currentGeneration + 1 && connection.IsConnected,
        "disconnected slot can reconnect with its current writer");
    Assert(connection.OnDisconnected() && !connection.IsConnected,
        "parameterless disconnect closes the current generation");
}

static void CheckConnectionWritableAndCleanup()
{
    var writer = new ScriptedWriter(
        new RunGateSendResult(2, WouldBlock: true));
    var host = new RecordingHost();
    var connection = new RunGateConnection(1, writer, host, maxSendBlock: 4);
    long generation = connection.OnConnected(writer);
    connection.QueueMessage(5, 1, 2, 3, null, new byte[10]);
    int total = connection.PendingSendBytes;

    Assert(connection.OnWritable(generation, 100) == 2 &&
           connection.PendingSendBytes == total - 2,
        "writable send advances and blocks after a partial would-block result");
    Assert(connection.SendPending(generation, 200) == 0 &&
           connection.PendingSendBytes == total - 2,
        "periodic send pump respects the 100ms boundary");
    int sentOnWritable = connection.OnWritable(generation, 200);
    Assert(sentOnWritable == total - 2 && connection.PendingSendBytes == 0,
        "SocketWrite clears backoff immediately and drains through the chunk limit");

    var deadWriter = new ScriptedWriter { Connected = false };
    var cleanupConnection = new RunGateConnection(2, deadWriter, host, maxSendBlock: 4);
    long cleanupGeneration = cleanupConnection.OnConnected(deadWriter);
    deadWriter.Connected = true;
    cleanupConnection.QueueMessage(1, 1, 2, 3, null, new byte[4]);
    deadWriter.Connected = false;
    Assert(cleanupConnection.OnWritable(cleanupGeneration, 0) == 0 &&
           cleanupConnection.PendingSendBytes == 0 && !cleanupConnection.IsConnected,
        "writable callback observing a closed writer clears queued state");

    var queueDeadWriter = new ScriptedWriter();
    var queueCleanup = new RunGateConnection(4, queueDeadWriter, host, maxSendBlock: 4);
    long queueGeneration = queueCleanup.OnConnected(queueDeadWriter);
    queueCleanup.QueueMessage(1, 1, 2, 3, null, new byte[4]);
    queueDeadWriter.Connected = false;
    queueCleanup.QueueMessage(2, 1, 2, 3, null, new byte[4]);
    Assert(queueCleanup.PendingSendBytes == 0 && !queueCleanup.IsConnected &&
           queueCleanup.OnWritable(queueGeneration, 0) == 0,
        "queueing on a closed writer discards pending output and closes the slot");

    var receiveDeadWriter = new ScriptedWriter { Connected = false };
    var receiveCleanup = new RunGateConnection(3, receiveDeadWriter, host, maxSendBlock: 4);
    long receiveGeneration = receiveCleanup.OnConnected(receiveDeadWriter);
    Assert(!receiveCleanup.OnReceived(receiveGeneration, WireFrame(1)) &&
           !receiveCleanup.IsConnected && receiveCleanup.BufferedReceiveBytes == 0,
        "receive callback observing a closed writer rejects bytes and cleans state");
}

static void CheckHostCallbackIsolation()
{
    byte[] first = WireFrame(1);
    byte[] second = WireFrame(2);
    byte[] third = WireFrame(3);
    var host = new RecordingHost
    {
        OnFrame = (_, frame) =>
        {
            if (frame.Header.Socket == 1) throw new InvalidOperationException("expected handler failure");
        }
    };
    var connection = new RunGateConnection(9, new ScriptedWriter(), host, maxSendBlock: 32);

    byte[] combined = [.. first, .. second, .. third.AsSpan(0, 11)];
    Assert(connection.OnReceived(1, combined) && host.Frames.Count == 2 &&
           host.Frames[0].Frame.Header.Socket == 1 && host.Frames[1].Frame.Header.Socket == 2 &&
           host.Errors.Count == 1 &&
           host.Errors[0].Reason.Contains("frame handler failed", StringComparison.Ordinal) &&
           connection.BufferedReceiveBytes == 11,
        "host callback failure is reported without treating valid framing as a decoder failure");
    Assert(connection.OnReceived(1, third.AsSpan(11)) && host.Frames.Count == 3 &&
           host.Frames[2].Frame.Header.Socket == 3 && connection.BufferedReceiveBytes == 0,
        "frame retained across a host exception completes normally");

    var reentrantWriter = new ScriptedWriter();
    var reentrantHost = new RecordingHost();
    RunGateConnection? reentrantConnection = null;
    long generation = 0;
    reentrantHost.OnFrame = (_, _) =>
    {
        reentrantConnection!.QueueMessage(6, 0, 0, 0, null, []);
        reentrantHost.ReentrantSent = reentrantConnection.OnWritable(generation, 0);
    };
    reentrantConnection = new RunGateConnection(10, reentrantWriter, reentrantHost, maxSendBlock: 64);
    generation = reentrantConnection.OnConnected(reentrantWriter);
    Assert(reentrantConnection.OnReceived(generation, WireFrame(44)) &&
           reentrantHost.ReentrantSent == 20 && reentrantConnection.PendingSendBytes == 0 &&
           reentrantWriter.Accepted.Count == 20,
        "host callback can reentrantly queue and drain on the same connection");

    var disconnectWriter = new ScriptedWriter();
    var disconnectHost = new RecordingHost();
    var disconnectConnection = new RunGateConnection(11, disconnectWriter, disconnectHost, maxSendBlock: 16);
    long disconnectGeneration = disconnectConnection.OnConnected(disconnectWriter);
    disconnectWriter.OnSend = _ => disconnectConnection.OnDisconnected(disconnectGeneration);
    disconnectConnection.QueueMessage(7, 1, 2, 3, null, new byte[4]);
    Assert(disconnectConnection.OnWritable(disconnectGeneration, 0) == 16 &&
           !disconnectConnection.IsConnected && disconnectConnection.PendingSendBytes == 0,
        "reentrant disconnect during Send clears pending output without corrupting the queue");
}

static void CheckConcurrency()
{
    var host = new RecordingHost();
    var connection = new RunGateConnection(4, new ScriptedWriter(), host, maxSendBlock: 32);
    byte[][] frames = Enumerable.Range(0, 400).Select(i => WireFrame(i + 1)).ToArray();
    Parallel.For(0, frames.Length, i => connection.OnReceived(1, frames[i]));

    Assert(host.Frames.Count == frames.Length &&
           host.Frames.Select(item => item.Frame.Header.Socket).Distinct().Count() == frames.Length,
        "concurrent receives are serialized and every frame is dispatched exactly once");

    var sendWriter = new ScriptedWriter();
    var sendConnection = new RunGateConnection(5, sendWriter, new RecordingHost(), maxSendBlock: 32);
    Task producer = Task.Run(() =>
    {
        Parallel.For(0, 200, i =>
            sendConnection.QueueMessage(1, i, 0, 0, null, []));
    });
    Task pump = Task.Run(() =>
    {
        for (int i = 0; i < 400; i++) sendConnection.SendPending(0);
    });
    Task.WaitAll(producer, pump);
    sendConnection.SendPending(0);

    RunGateInboundFrame[] sentFrames = new RunGateFrameDecoder()
        .Feed(sendWriter.Accepted.ToArray())
        .ToArray();
    Assert(sendConnection.PendingSendBytes == 0 && sentFrames.Length == 200 &&
           sentFrames.Select(item => item.Header.Socket).Distinct().Count() == 200,
        "concurrent QueueMessage and send pump preserve all frames without interleaving corruption");
}

sealed class ScriptedWriter : IRunGateSocketWriter
{
    private readonly Queue<RunGateSendResult> _results;

    public ScriptedWriter(params RunGateSendResult[] results)
    {
        _results = new Queue<RunGateSendResult>(results);
    }

    public bool Connected { get; set; } = true;
    public List<byte> Accepted { get; } = [];
    public List<int> RequestedLengths { get; } = [];
    public Action<ReadOnlyMemory<byte>>? OnSend { get; set; }

    public RunGateSendResult Send(ReadOnlyMemory<byte> buffer)
    {
        RequestedLengths.Add(buffer.Length);
        RunGateSendResult result = _results.Count > 0
            ? _results.Dequeue()
            : new RunGateSendResult(buffer.Length);
        if (result.BytesAccepted >= 0 && result.BytesAccepted <= buffer.Length)
            Accepted.AddRange(buffer.Span[..result.BytesAccepted].ToArray());
        OnSend?.Invoke(buffer);
        return result;
    }
}

sealed class RecordingHost : IRunGateServerHost
{
    public List<(int GateIndex, RunGateInboundFrame Frame)> Frames { get; } = [];
    public List<(int GateIndex, string Reason)> Errors { get; } = [];
    public Action<int, RunGateInboundFrame>? OnFrame { get; set; }
    public int ReentrantSent { get; set; }

    public void OnRunGateFrame(int gateIndex, RunGateInboundFrame frame)
    {
        Frames.Add((gateIndex, frame));
        OnFrame?.Invoke(gateIndex, frame);
    }

    public void OnRunGateProtocolError(int gateIndex, string reason) => Errors.Add((gateIndex, reason));
}
