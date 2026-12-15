using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

var host = new FakeHost();
var loader = new DxGuiExLoader(host, ansiEncoding: Encoding.Latin1, knownControlNames: ["Child"]);
var bytes = BuildFixture();
using var stream = new MemoryStream(bytes, writable: false);
var result = loader.LoadControlFromStream(stream, background: null, "fixture.ui");

Assert(result == 1, "Declared top-level count is returned.");
Assert(loader.GuiVersion == 20160409 && loader.ClientVersion == 3, "GUI file header metadata.");
Assert(loader.Groups.SequenceEqual(["GroupA"]), "Versioned group-name framing.");
Assert(loader.Records.Count == 2 && loader.Records[0].Name == "Root" && loader.Records[1].Name == "Child",
    "Record index skips a valid-looking false header in the root payload and prefers a registered control name.");
Assert(host.Controls.Count == 2, "Root and child controls were created.");
var root = host.Controls[0];
var child = host.Controls[1];
Assert(root.Name == "Root" && !root.Visible && root.Width == 640 && root.Height == 480, "Root base header fields and hide behavior.");
Assert(child.Name == "Child" && child.Visible && child.Left == 13 && child.Top == 17, "Child base header fields and visibility.");
Assert(root.ShowName == "Root" && root.Hint.Length == 0,
    "Header extension display name is read; pre-20180619 hint is not assigned.");
Assert(root.Children.Count == 1 && ReferenceEquals(root.Children[0], child), "Preorder child ownership.");
Assert(host.Payloads.Count == 2, "Both component bodies reach the UI payload adapter.");
Assert(host.Payloads[0].Length == loader.Records[0].BodyLength && host.Payloads[0].Bytes.Length == host.Payloads[0].Length,
    "Root payload is bounded to exactly the next real record.");
Assert(host.Payloads[0].Bytes.Contains((byte)0xA5), "Payload adapter receives the original variable/control bytes.");
Assert(host.Payloads[1].Bytes.Skip(48).SequenceEqual(new byte[] { 0xD1, 0xD2, 0xD3 }),
    "Child component payload follows the 48-byte extension region.");

using (var boundBase = new MemoryStream([1, 2, 3, 4, 5]))
using (var bounded = new BoundedGuiStream(boundBase, 1, 2))
{
    Assert(bounded.ReadByte() == 2 && bounded.ReadByte() == 3 && bounded.ReadByte() == -1, "Bounded stream limits reads.");
    Assert(bounded.Seek(10, SeekOrigin.Begin) == 2 && bounded.Seek(-10, SeekOrigin.Begin) == 0,
        "Bounded stream clamps out-of-range seek.");
}

var truncated = new MemoryStream(bytes[..20]);
try { new DxGuiExLoader(new FakeHost(), ansiEncoding: Encoding.Latin1).LoadControlFromStream(truncated, null); throw new Exception("Expected truncation rejection."); }
catch (EndOfStreamException) { }

var compressedBytes = Compress(Encoding.ASCII.GetBytes("decompressed-ui"));
var resourceHost = new FakeHost { ResourceBytes = compressedBytes };
using var decompressed = DxGuiExLoader.LoadCompressedUiData(resourceHost, "fixture", "UI");
Assert(decompressed is not null && Encoding.ASCII.GetString(decompressed.ToArray()) == "decompressed-ui",
    "Compressed UI resources inflate and rewind.");

Assert(DxGuiExLoader.ReadGuiText(new MemoryStream([0x41, 0x42]), 3, Encoding.ASCII) == "AB\0",
    "Short GUI text reads zero-fill the unavailable tail.");
Assert(DxGuiExLoader.ReadGuiText(new MemoryStream([0x41]), DxGuiExLoader.MaxGuiTextLength + 1, Encoding.ASCII) == string.Empty,
    "Oversized GUI text is rejected.");

Console.WriteLine("Wave3_010 LoadDxControlEx stream and payload checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] BuildFixture()
{
    using var stream = new MemoryStream();
    var fileHeader = new byte[56];
    fileHeader[36] = 3;
    BinaryPrimitives.WriteUInt16LittleEndian(fileHeader.AsSpan(38), 1);
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(40), 20160409);
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(44), 1);
    stream.Write(fileHeader);
    WriteInt32(stream, 6);
    stream.Write(Encoding.ASCII.GetBytes("GroupA"));

    WriteControlHeader(stream, GuiType.Form, "Root", 640, 480, childCount: 1, visible: true);
    var ext = new byte[48];
    BinaryPrimitives.WriteInt32LittleEndian(ext.AsSpan(0), 4);
    ext[4] = 2;
    ext[5] = 1;
    ext[6] = 1;
    BinaryPrimitives.WriteUInt16LittleEndian(ext.AsSpan(8), 4);
    stream.Write(ext);
    stream.Write(Encoding.ASCII.GetBytes("RootHint"));
    stream.Write(new byte[] { 0xA5, 0xA6 });
    WriteControlHeader(stream, GuiType.Label, "FakeControl", 1, 1, childCount: 0, visible: true);
    stream.Write(new byte[] { 0x00, 0x01, 0x02 });

    WriteControlHeader(stream, GuiType.Edit, "Child", 13, 17, childCount: 0, visible: true);
    stream.Write(new byte[48]);
    stream.Write(new byte[] { 0xD1, 0xD2, 0xD3 });
    return stream.ToArray();
}

static void WriteControlHeader(Stream stream, GuiType type, string name, int left, int top, int childCount, bool visible)
{
    var header = new byte[40];
    header[0] = (byte)type;
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(1), left);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(5), top);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(9), type == GuiType.Form ? 640 : 100);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(13), type == GuiType.Form ? 480 : 20);
    header[17] = 1;
    header[18] = visible ? (byte)1 : (byte)0;
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(28), Encoding.ASCII.GetByteCount(name));
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(36), childCount);
    stream.Write(header);
    stream.Write(Encoding.ASCII.GetBytes(name));
}

static void WriteInt32(Stream stream, int value)
{
    Span<byte> bytes = stackalloc byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    stream.Write(bytes);
}

static byte[] Compress(byte[] input)
{
    using var output = new MemoryStream();
    using (var zlib = new ZLibStream(output, CompressionMode.Compress, leaveOpen: true)) zlib.Write(input);
    return output.ToArray();
}

sealed class FakeHost : IDxGuiExHost
{
    public List<DxGuiControl> Controls { get; } = [];
    public List<(long Length, byte[] Bytes)> Payloads { get; } = [];
    public byte[] ResourceBytes { get; set; } = [];
    public List<string> Logs { get; } = [];

    public DxGuiControl? CreateControl(GuiType type, DxGuiControl? parent)
    {
        var control = new DxGuiControl();
        Controls.Add(control);
        return control;
    }

    public void ApplyComponentPayload(DxGuiControl control, GuiType type, int guiVersion, Stream boundedBody)
    {
        var length = boundedBody.Length;
        using var copy = new MemoryStream();
        boundedBody.CopyTo(copy);
        Check.Assert(copy.Length == length, "Adapter could read precisely the bounded body.");
        Check.Assert(boundedBody.ReadByte() == -1, "Adapter cannot read beyond current record.");
        Payloads.Add((length, copy.ToArray()));
    }

    public bool IsKnownControlName(string name) => name == "Child";
    public Stream? OpenResource(string resourceName, string resourceType) => new MemoryStream(ResourceBytes, writable: false);
    public void Log(string message) => Logs.Add(message);
}

static class Check
{
    public static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
