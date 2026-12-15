using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.Common;
using static GameOfGeeM2.CSharp.ClientHge.UpdateEngineProtocol;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] MakeActualServerFrame(ushort ident, uint requestId, byte[] payload, ushort param = 1, uint? crcOverride = null)
{
    var header = new ServerHeader(UpdateSocketFlag, requestId, ident, param,
        crcOverride ?? CheckUnit.Crc32(payload), payload.Length);
    byte[] frame = new byte[ServerHeaderSize + payload.Length];
    header.ToBytes().CopyTo(frame, 0);
    payload.CopyTo(frame, ServerHeaderSize);
    return frame;
}

// Fixed bytes lock down packed record layout and signed DataLen representation.
var client = new ClientHeader(UpdateSocketFlag, 0x12345678, CmUpdateBuffer,
    UpdateDataType.ImageWzl, 0xA5, -2, 3);
byte[] clientBytes = client.ToBytes();
Check(clientBytes.Length == 20, "client header packed size");
Check(Convert.ToHexString(clientBytes) == "11EEDDBB78563412EA0304A5FEFFFFFF03000000", "client header little-endian vector");
Check(ClientHeader.FromBytes(clientBytes) == client, "client header roundtrip");

var server = new ServerHeader(UpdateSocketFlag, 0x01020304, WmCompData, 0x1122, 0x89ABCDEF, -7);
byte[] serverBytes = server.ToBytes();
Check(serverBytes.Length == 20, "server header packed size");
Check(Convert.ToHexString(serverBytes) == "11EEDDBB040302018C132211EFCDAB89F9FFFFFF", "server header little-endian vector");
Check(ServerHeader.FromBytes(serverBytes) == server, "server header roundtrip");

Check(CheckUnit.Crc32("123456789"u8) == 0xD7C97410, "custom-seed CRC vector");
ComputeCheckCodeHashes(0x12345678, 0x90ABCDEF, out uint hash1, out uint hash2);
Check(hash1 == 1401539522 && hash2 == 104587513, "WM_CHECK_CODE hash vectors");
byte[] response = BuildCheckCodeResponse(0x12345678, 0x90ABCDEF);
Check(ClientHeader.FromBytes(response) == new ClientHeader(UpdateSocketFlag, hash1, CmCheckCodeRecv,
    UpdateDataType.FileWav, 0, unchecked((int)hash2), 0), "challenge response header");

byte[] connect = BuildConnectFrame("密码", Encoding.UTF8);
var connectHeader = ClientHeader.FromBytes(connect);
Check(connectHeader.Ident == CmSocketConnect && connectHeader.DataLength == 6, "connect password bytes length");
Check(connect.AsSpan(ClientHeaderSize).SequenceEqual(Encoding.UTF8.GetBytes("密码")), "connect carries encoded AnsiString bytes");

byte[] request = BuildUpdateRequestFrame(55, UpdateDataType.FileOther, 7, "ab.map", Encoding.ASCII);
var requestHeader = ClientHeader.FromBytes(request);
Check(requestHeader.MsgFlag == UpdateSocketFlag && requestHeader.RequestId == 55 &&
      requestHeader.Ident == CmUpdateBuffer && requestHeader.DataType == UpdateDataType.FileOther &&
      requestHeader.Index == 7 && requestHeader.DataLength == 6, "update request header");
Check(Encoding.ASCII.GetString(request.AsSpan(ClientHeaderSize)) == "ab.map", "request file name body");
byte[] longName = BuildUpdateRequestFrame(55, UpdateDataType.FileOther, 7, new string('x', 300), Encoding.ASCII);
Check(ClientHeader.FromBytes(longName).DataLength == 255, "short-string filename truncation");
Check(BuildControlFrame(CmHeartbeat).Length == 20 && BuildControlFrame(CmClearMsg).Length == 20,
    "heartbeat and clear control frames");

// Fragmented TCP input, frame concatenation, bad CRC consumption, and special check-code bypass.
byte[] body = "frame body payload"u8.ToArray();
byte[] good = MakeActualServerFrame(WmData, 1, body);
byte[] bad = MakeActualServerFrame(WmData, 2, body, crcOverride: 0xDEADBEEF);
byte[] checkCodeWithBody = MakeActualServerFrame(WmCheckCode, 3, [0xFA, 0xCE], crcOverride: 0xDEADBEEF);
var parser = new UpdateFrameAccumulator();
parser.Append(good.AsSpan(0, 7));
Check(parser.TryRead(out _) == FrameReadStatus.NeedMoreData, "partial header retained");
parser.Append(good.AsSpan(7));
parser.Append(bad);
parser.Append(checkCodeWithBody);
Check(parser.TryRead(out var parsedGood) == FrameReadStatus.Frame && parsedGood.Header.RequestId == 1 &&
      parsedGood.Payload.SequenceEqual(body), "fragmented data frame parse");
Check(parser.TryRead(out _) == FrameReadStatus.RejectedChecksum, "bad checksum frame consumed and rejected");
Check(parser.TryRead(out var parsedCheck) == FrameReadStatus.Frame && parsedCheck.Header.Ident == WmCheckCode &&
      parsedCheck.Payload.SequenceEqual(new byte[] { 0xFA, 0xCE }), "check code skips CRC validation");
Check(parser.TryRead(out _) == FrameReadStatus.NeedMoreData, "all concatenated frames consumed");

var badFlagParser = new UpdateFrameAccumulator();
byte[] wrongFlagFrame = MakeActualServerFrame(WmData, 4, body);
wrongFlagFrame[0] ^= 1;
badFlagParser.Append(wrongFlagFrame);
Check(badFlagParser.TryRead(out _) == FrameReadStatus.RejectedBadFlag, "wrong marker clears buffered frame");

var malicious = new UpdateFrameAccumulator(maxPayloadBytes: 64);
byte[] tooLargeHeader = new ServerHeader(UpdateSocketFlag, 0, WmData, 0, 0, 65).ToBytes();
malicious.Append(tooLargeHeader);
try
{
    malicious.TryRead(out _);
    throw new InvalidOperationException("Expected oversized frame rejection.");
}
catch (InvalidDataException) { }

// One-byte-at-a-time stream reads prove the stream/network adapter tolerates short reads.
using (var oneByteStream = new OneByteReadStream(MakeActualServerFrame(WmData, 99, body)))
{
    var reader = new UpdateNetworkFrameReader(oneByteStream);
    var fromStream = await reader.ReadNextAsync();
    Check(fromStream is not null && fromStream.Value.Header.RequestId == 99 &&
          fromStream.Value.Payload.SequenceEqual(body), "short-reading network stream");
    Check(await reader.ReadNextAsync() is null, "clean EOF returns null");
}

byte[] source = Encoding.UTF8.GetBytes("map payload 内容");
using var compressedBuffer = new MemoryStream();
using (var zlib = new ZLibStream(compressedBuffer, CompressionLevel.Optimal, leaveOpen: true))
    zlib.Write(source);
byte[] compressedFrameBytes = MakeActualServerFrame(WmCompData, 17, compressedBuffer.ToArray());
var compressedHeader = ServerHeader.FromBytes(compressedFrameBytes);
var compressedFrame = new ServerFrame(compressedHeader, compressedFrameBytes[ServerHeaderSize..]);
Check(UpdatePayloadExtractor.DecodePayload(compressedFrame).SequenceEqual(source), "zlib file payload expansion");

var sink = new RecordingSink();
UpdatePayloadExtractor.ExtractFile(compressedFrame, UpdateDataType.FileOther, "data/test.bin", 4, sink);
Check(sink.OtherPath == "data/test.bin" && sink.OtherBytes.SequenceEqual(source), "ordinary file extraction");
UpdatePayloadExtractor.ExtractFile(new ServerFrame(new ServerHeader(UpdateSocketFlag, 1, WmData, 0, 0, source.Length), source),
    UpdateDataType.FileMap, "map/0.map", 23, sink);
Check(sink.MapPath == "map/0.map" && sink.MapIndex == 23 && sink.MapBytes.SequenceEqual(source), "map extraction callback/index");
UpdatePayloadExtractor.ExtractFile(new ServerFrame(new ServerHeader(UpdateSocketFlag, 1, WmData, 0, 0, source.Length), source),
    UpdateDataType.FileWav, "wav/0.wav", 9, sink);
Check(sink.WavPath == "wav/0.wav" && sink.WavIndex == 9 && sink.WavBytes.SequenceEqual(source), "sound extraction adapter/index");

string root = Path.Combine(Path.GetTempPath(), "updateengine-wave3-028-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    int delegatedWavIndex = -1;
    byte[] delegatedWav = [];
    var fileSink = new FileSystemUpdatePayloadSink(root, (_, index, stream) =>
    {
        delegatedWavIndex = index;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        delegatedWav = copy.ToArray();
    });
    UpdatePayloadExtractor.ExtractFile(compressedFrame, UpdateDataType.FileOther, "nested/file.bin", 0, fileSink);
    Check(File.ReadAllBytes(Path.Combine(root, "nested", "file.bin")).SequenceEqual(source), "root-confined file extraction");
    UpdatePayloadExtractor.ExtractFile(compressedFrame, UpdateDataType.FileWav, "sound/0.wav", 31, fileSink);
    Check(delegatedWavIndex == 31 && delegatedWav.SequenceEqual(source), "filesystem adapter delegates WAV storage");
    try
    {
        UpdatePayloadExtractor.ExtractFile(compressedFrame, UpdateDataType.FileOther, "../outside.bin", 0, fileSink);
        throw new InvalidOperationException("Expected path traversal rejection.");
    }
    catch (InvalidDataException) { }
}
finally
{
    Directory.Delete(root, recursive: true);
}

try
{
    UpdatePayloadExtractor.ExtractFile(compressedFrame, UpdateDataType.ImagePak, "images.pak", 2, sink);
    throw new InvalidOperationException("Expected archive-engine integration boundary.");
}
catch (NotSupportedException) { }

Console.WriteLine("UpdateEngine wire, checksum, and extraction checks passed.");

sealed class RecordingSink : IUpdatePayloadSink
{
    public string? OtherPath { get; private set; }
    public byte[] OtherBytes { get; private set; } = [];
    public string? MapPath { get; private set; }
    public int MapIndex { get; private set; }
    public byte[] MapBytes { get; private set; } = [];
    public string? WavPath { get; private set; }
    public int WavIndex { get; private set; }
    public byte[] WavBytes { get; private set; } = [];

    public void SaveOther(string fileName, Stream data)
    {
        OtherPath = fileName;
        OtherBytes = Read(data);
    }

    public void SaveWav(string fileName, int index, Stream data)
    {
        WavPath = fileName;
        WavIndex = index;
        WavBytes = Read(data);
    }

    public void SaveMap(string fileName, int mapPosition, Stream data)
    {
        MapPath = fileName;
        MapIndex = mapPosition;
        MapBytes = Read(data);
    }

    private static byte[] Read(Stream data)
    {
        using var copy = new MemoryStream();
        data.CopyTo(copy);
        return copy.ToArray();
    }
}

sealed class OneByteReadStream(byte[] data) : MemoryStream(data, writable: false)
{
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
}
