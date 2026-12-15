using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] Header(byte type, string name, int childCount, int left = 0)
{
    var bytes = new byte[40];
    bytes[0] = type;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), left);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 12);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 30);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 40);
    bytes[20] = 1;
    bytes[21] = 1;
    bytes[22] = 1;
    bytes[23] = 1;
    bytes[24] = 1;
    bytes[26] = 0xA5;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), Encoding.ASCII.GetByteCount(name));
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(32), 4);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(36), childCount);
    return bytes;
}

static byte[] Record(byte type, string name, int childCount, byte[] payload, int left = 0)
{
    using var stream = new MemoryStream();
    stream.Write(Header(type, name, childCount, left));
    stream.Write(Encoding.ASCII.GetBytes(name));
    stream.Write(payload);
    return stream.ToArray();
}

var registry = new GuiRuntimeControlRegistry();
foreach (var type in GuiRuntimeControlRegistry.SupportedTypes)
    registry.Register(type, _ => new TestControl(type));
var payloadReader = new TestPayloadReader(new Dictionary<GuiControlRecordType, int>
{
    [GuiControlRecordType.Form] = 2,
    [GuiControlRecordType.Button] = 1,
    [GuiControlRecordType.TabSheet] = 0
});
var loader = new DxGuiManageLoader(registry, payloadReader, Encoding.ASCII);
var background = new TestControl(GuiControlRecordType.None) { ImageProvider = (Action)(() => { }) };

// Outer headers are handled by the caller; top-level controls begin at current stream position.
var bytes = Record((byte)GuiControlRecordType.Form, "main", 1, [10, 11], left: 7)
    .Concat(Record((byte)GuiControlRecordType.Button, "ok", 0, [12], left: 9))
    .ToArray();
using var input = new MemoryStream(bytes);
var roots = loader.LoadFromStream(input, background, guiVersion: 2022);
Check(roots.Count == 1 && roots[0].Name == "main", "top-level parse");
var root = (TestControl)roots[0];
Check(background.Children.Count == 1 && ReferenceEquals(background.Children[0], root), "root is attached exactly once");
Check(roots[0].Left == 7 && roots[0].Top == 12 && roots[0].Width == 30 && roots[0].Height == 40, "common bounds");
Check(roots[0].Enabled && roots[0].Visible && roots[0].Transparent && roots[0].EnableFocus && roots[0].Floating, "common flags");
Check(roots[0].Tag == (int)GuiControlRecordType.Form, "tag");
Check(ReferenceEquals(roots[0].ImageProvider, background.ImageProvider), "owner image callback inheritance");
Check(root.Payload.SequenceEqual(new byte[] { 10, 11 }), "parent payload consumed before child");
Check(root.Children.Count == 1 && root.Children[0].Name == "ok", "recursive child");
Check(((TestControl)root.Children[0]).Payload.SequenceEqual(new byte[] { 12 }), "child payload");
Check(input.Position == input.Length, "stream consumed exactly");
Check(payloadReader.ReadTypes.SequenceEqual(new[] { GuiControlRecordType.Form, GuiControlRecordType.Button }), "payload dispatch order");

var pageRegistry = new GuiRuntimeControlRegistry();
pageRegistry.Register(GuiControlRecordType.PageControl, _ => new TestPageControl());
pageRegistry.Register(GuiControlRecordType.TabSheet, _ => new TestControl(GuiControlRecordType.TabSheet));
var pageLoader = new DxGuiManageLoader(pageRegistry, new TestPayloadReader(new Dictionary<GuiControlRecordType, int>
{
    [GuiControlRecordType.PageControl] = 0,
    [GuiControlRecordType.TabSheet] = 0
}), Encoding.ASCII);
using var pageStream = new MemoryStream(Record((byte)GuiControlRecordType.PageControl, "pages", 1, [])
    .Concat(Record((byte)GuiControlRecordType.TabSheet, "first", 0, [])).ToArray());
var pageRoot = (TestPageControl)pageLoader.LoadFromStream(pageStream, new TestControl(GuiControlRecordType.None)).Single();
Check(pageRoot.ActivePageIndex == 0 && ((TestControl)pageRoot).Children.Single().Name == "first", "tabsheet activates page zero");

try
{
    registry.Register(GuiControlRecordType.Button, _ => new TestControl(GuiControlRecordType.Button));
    throw new InvalidOperationException("duplicate registration accepted");
}
catch (InvalidOperationException)
{
}

try
{
    registry.Register(GuiControlRecordType.Line, _ => new TestControl(GuiControlRecordType.Line));
    throw new InvalidOperationException("unsupported Delphi NewDxControl tag accepted");
}
catch (ArgumentOutOfRangeException)
{
}

using var truncated = new MemoryStream(new byte[] { 1, 2, 3 });
try
{
    loader.LoadFromStream(truncated, new TestControl(GuiControlRecordType.None));
    throw new InvalidOperationException("truncated header accepted");
}
catch (EndOfStreamException)
{
}

var missingFactoryRegistry = new GuiRuntimeControlRegistry();
var missingFactoryLoader = new DxGuiManageLoader(missingFactoryRegistry, payloadReader, Encoding.ASCII);
using var unsupportedTag = new MemoryStream(Record((byte)GuiControlRecordType.SwitchButton, "sw", 0, []));
try
{
    missingFactoryLoader.LoadFromStream(unsupportedTag, new TestControl(GuiControlRecordType.None));
    throw new InvalidOperationException("unregistered tag was silently skipped");
}
catch (NotSupportedException)
{
}
Check(unsupportedTag.Position == 40, "unregistered tag fails before consuming variable record data");

Console.WriteLine("GuiManage stream and factory checks passed.");

class TestControl(GuiControlRecordType type) : IGuiRuntimeControl
{
    private readonly List<IGuiRuntimeControl> _children = new();
    public GuiControlRecordType ControlType { get; } = type;
    public string Name { get; set; } = string.Empty;
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Enabled { get; set; }
    public bool Visible { get; set; }
    public bool Transparent { get; set; }
    public bool EnableFocus { get; set; }
    public bool Floating { get; set; }
    public int Tag { get; set; }
    public Delegate? ImageProvider { get; set; }
    public IReadOnlyList<IGuiRuntimeControl> Children => _children;
    public byte[] Payload { get; private set; } = [];
    public int PayloadVersion { get; private set; }
    public void AddChild(IGuiRuntimeControl child) => _children.Add(child);
    public void ApplySerializedPayload(ReadOnlyMemory<byte> payload, int guiVersion)
    {
        Payload = payload.ToArray();
        PayloadVersion = guiVersion;
    }
}

sealed class TestPageControl() : TestControl(GuiControlRecordType.PageControl), IGuiRuntimePageControl
{
    public int ActivePageIndex { get; set; } = -1;
}

sealed class TestPayloadReader(IReadOnlyDictionary<GuiControlRecordType, int> lengths) : IGuiRuntimePayloadReader
{
    public List<GuiControlRecordType> ReadTypes { get; } = [];
    public ReadOnlyMemory<byte> ReadPayload(Stream stream, GuiControlRecordType type, int guiVersion)
    {
        ReadTypes.Add(type);
        var count = lengths[type];
        var payload = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = stream.Read(payload, offset, count - offset);
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }
        return payload;
    }
}
