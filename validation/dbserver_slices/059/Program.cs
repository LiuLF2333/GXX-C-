using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.DBServer;

const uint runGateCode = 0x7A31_C2D4;
var dispatcher = new RecordingDispatcher();
var log = new RecordingLog();
var receiveSockets = await ConnectedSocketPair.CreateAsync();
using (var client = new ServerClient(receiveSockets.Server, runGateCode, dispatcher, log, TestCrc))
{
    var first = BuildFrame(runGateCode, new DefaultMessage(0x1020304050607080, 101, 2, 3, 4), [1, 2, 3, 4, 5]);
    var second = BuildFrame(runGateCode, new DefaultMessage(unchecked((long)0x8877665544332211), 102, 0, 0, 0), []);
    // M2 emits header-only control frames using a negative declared length.
    var sentinel = BuildFrame(runGateCode, new DefaultMessage(99, 103, 0, 0, 0), [], declaredLength: -7);

    // Garbage is scanned past; then one framed packet is delivered across three
    // independent receive callbacks, followed by two coalesced complete frames.
    client.ProcessServerPacket([0x00, 0xFF, 0x31, .. first.AsSpan(0, 10).ToArray()]);
    Check(dispatcher.Packets.Count == 0, "A short header must remain buffered without dispatch.");
    client.ProcessServerPacket(first.AsSpan(10, 14));
    Check(dispatcher.Packets.Count == 0, "A complete header with an incomplete payload must remain buffered.");
    byte[] tail = [.. first.AsSpan(24).ToArray(), .. second, .. sentinel];
    client.ProcessServerPacket(tail);

    Check(dispatcher.Packets.Count == 3, "All complete packets are dispatched after the final fragment.");
    Check(dispatcher.Packets[0].Message.Ident == 101 && dispatcher.Packets[0].Payload.SequenceEqual(new byte[] { 1, 2, 3, 4, 5 }),
        "Fragmented positive-length packet preserves header and payload.");
    Check(dispatcher.Packets[1].Message.Ident == 102 && dispatcher.Packets[1].Payload.Length == 0,
        "Zero-length packet dispatches an empty body.");
    Check(dispatcher.Packets[2].Message.Ident == 103 && dispatcher.Packets[2].Payload.Length == 0,
        "Negative-length control sentinel is consumed as header-only.");
    Check(dispatcher.Packets.Select(packet => packet.Message.Ident).SequenceEqual(new ushort[] { 101, 102, 103 }),
        "Coalesced packets dispatch in wire order.");

    // Differential oracle for the negative-length edge in Delphi's body:
    // ready gate uses Header + abs(nLength), but cursor arithmetic consumes
    // Header + nLength. The C# port deliberately normalizes it to header-only.
    const int negativeLength = -7;
    int delphiReadyBytes = ServerClient.HeaderSize + Math.Abs(negativeLength);
    int delphiConsumedBytes = ServerClient.HeaderSize + negativeLength;
    Check(delphiReadyBytes == 35 && delphiConsumedBytes == 21,
        "Delphi negative-length oracle: require header+abs(length), then advance header+signed length.");
    var negativeEdge = BuildFrame(runGateCode, new DefaultMessage(0, 104, 0, 0, 0), [], negativeLength);
    client.ProcessServerPacket(negativeEdge.AsSpan(0, ServerClient.HeaderSize - 1));
    Check(dispatcher.Packets.Count == 3, "A negative sentinel still waits for a complete header.");
    client.ProcessServerPacket(negativeEdge.AsSpan(ServerClient.HeaderSize - 1));
    Check(dispatcher.Packets.Count == 4 && dispatcher.Packets[^1].Message.Ident == 104,
        "C# consumes a full header-only sentinel; Delphi's abs gate would still wait for 7 more bytes.");

    await Task.Delay(15);
    long idleAge = client.KeepAliveElapsedMilliseconds;
    client.SendKeepAlivePacket();
    Check(client.KeepAliveElapsedMilliseconds <= idleAge,
        "SendKeepAlivePacket refreshes the keepalive activity tick.");

    await Task.Delay(15);
    client.ProcessServerPacket([0xAA]);
    Check(client.KeepAliveElapsedMilliseconds < 15,
        "Even an incomplete incoming fragment refreshes the keepalive tick.");
}
receiveSockets.Client.Dispose();

// Exercise the actual Socket.Send loop with a constrained send buffer and a
// concurrently draining peer. The exact wire image verifies frame length,
// CRC, message order, and continuation after partial writes.
const int largePayloadLength = 2 * 1024 * 1024;
byte[] largePayload = Enumerable.Range(0, largePayloadLength).Select(index => (byte)(index * 17)).ToArray();
byte[] smallPayload = [0xD1, 0xE2, 0xF3];
var outbound1 = new DefaultMessage(12, 201, 2, 3, 4);
var outbound2 = new DefaultMessage(13, 202, 0, 0, 0);
var outbound3 = new DefaultMessage(14, 203, 0, 0, 0);
byte[] expected1 = BuildFrame(runGateCode, outbound1, largePayload);
byte[] expected2 = BuildFrame(runGateCode, outbound2, [], declaredLength: -3);
byte[] expected3 = BuildFrame(runGateCode, outbound3, smallPayload);
int expectedLength = expected1.Length + expected2.Length + expected3.Length;

var sendSockets = await ConnectedSocketPair.CreateAsync();
sendSockets.Server.SendBufferSize = 1024;
using (var sender = new ServerClient(sendSockets.Server, runGateCode, new RecordingDispatcher(), log, TestCrc))
{
    Task<byte[]> readTask = ReadExactlyAsync(sendSockets.Client, expectedLength, TimeSpan.FromSeconds(15));
    sender.SendSocket(outbound1, largePayload);
    sender.SendSocket(outbound2, declaredLength: -3);
    sender.SendSocket(outbound3, smallPayload);
    byte[] actual = await readTask;
    byte[] expected = [.. expected1, .. expected2, .. expected3];
    Check(actual.SequenceEqual(expected),
        "SendSocket resumes partial sends and preserves the exact packet sequence and negative control header.");
}
sendSockets.Client.Dispose();

Check(log.Messages.Count == 0, "Valid frames and successful socket writes produce no error diagnostics.");
Console.WriteLine("DBServer ServerClient slice 059 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static uint TestCrc(ReadOnlyMemory<byte> memory)
{
    uint value = 0xA51B_934Du;
    foreach (byte b in memory.Span) value = unchecked((value << 5) | (value >> 27)) ^ b;
    return value;
}

static byte[] BuildFrame(uint code, DefaultMessage message, byte[] payload, int? declaredLength = null)
{
    int length = declaredLength ?? payload.Length;
    byte[] frame = new byte[ServerClient.HeaderSize + payload.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(frame, code);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), payload.Length == 0 ? 0 : TestCrc(payload));
    BinaryPrimitives.WriteInt64LittleEndian(frame.AsSpan(8), message.Recog);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(16), message.Ident);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(18), message.Param);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(20), message.Tag);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(22), message.Series);
    BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(24), length);
    payload.CopyTo(frame.AsSpan(ServerClient.HeaderSize));
    return frame;
}

static async Task<byte[]> ReadExactlyAsync(Socket socket, int length, TimeSpan timeout)
{
    using var cancel = new CancellationTokenSource(timeout);
    byte[] result = new byte[length];
    int offset = 0;
    while (offset < result.Length)
    {
        int read = await socket.ReceiveAsync(result.AsMemory(offset), SocketFlags.None, cancel.Token);
        if (read == 0) throw new EndOfStreamException($"Peer closed after {offset} of {length} bytes.");
        offset += read;
    }
    return result;
}

sealed class RecordingDispatcher : IServerMessageDispatcher
{
    public List<ServerPacket> Packets { get; } = new();
    public void ProcessServerMessage(DefaultMessage message, ReadOnlyMemory<byte> payload) =>
        Packets.Add(new ServerPacket(message, payload.ToArray(), 0));
}

sealed class RecordingLog : IServerClientLog
{
    public List<string> Messages { get; } = new();
    public void Write(string message) => Messages.Add(message);
}

sealed class ConnectedSocketPair
{
    public Socket Server { get; }
    public Socket Client { get; }
    private ConnectedSocketPair(Socket server, Socket client) => (Server, Client) = (server, client);

    public static async Task<ConnectedSocketPair> CreateAsync()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            Task<Socket> accept = listener.AcceptSocketAsync();
            var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            await client.ConnectAsync(endpoint.Address, endpoint.Port);
            var server = await accept;
            client.NoDelay = server.NoDelay = true;
            return new ConnectedSocketPair(server, client);
        }
        finally
        {
            listener.Stop();
        }
    }
}
