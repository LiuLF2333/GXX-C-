using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Left)).ToInt32() == 4 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Top)).ToInt32() == 8 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Width)).ToInt32() == 12 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Height)).ToInt32() == 16 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Enabled)).ToInt32() == 20 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.OwnerMove)).ToInt32() == 25 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.MouseEvents)).ToInt32() == 26 &&
      Marshal.SizeOf<GuiControlHeaderLayout>() == 40,
    "GuiControlHeaderLayout offsets must match Delphi's TGuiHeader record");
Check(Marshal.SizeOf<GuiControlHeaderLayout>() == 40, "TGuiHeader Delphi record size");

static byte[] Header(byte type, string name, int children, int left, int background)
{
    byte[] bytes = new byte[40];
    bytes[0] = type;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), left);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), -12);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 300);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 100);
    bytes[20] = 1;
    bytes[21] = 0;
    bytes[22] = 1;
    bytes[23] = 0;
    bytes[24] = 1;
    bytes.AsSpan(28, 4).Clear();
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), Encoding.ASCII.GetByteCount(name));
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(32), background);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(36), children);
    return bytes;
}

static byte[] Record(byte type, string name, int children, byte[] payload, int left, int background)
{
    using var stream = new MemoryStream();
    stream.Write(Header(type, name, children, left, background));
    stream.Write(Encoding.ASCII.GetBytes(name));
    stream.Write(payload);
    return stream.ToArray();
}

var registry = new GuiRuntimeControlRegistry();
registry.Register(GuiControlRecordType.Form, _ => new Control(GuiControlRecordType.Form));
registry.Register(GuiControlRecordType.Button, _ => new Control(GuiControlRecordType.Button));
var reader = new PayloadReader(new Dictionary<GuiControlRecordType, int>
{
    [GuiControlRecordType.Form] = 2,
    [GuiControlRecordType.Button] = 1
});
var loader = new DxGuiManageLoader(registry, reader, Encoding.ASCII);
var host = new Control(GuiControlRecordType.None) { ImageProvider = (Action)(() => { }) };
byte[] bytes = Record((byte)GuiControlRecordType.Form, "root", 1, [7, 8], 0x12345678, 4)
    .Concat(Record((byte)GuiControlRecordType.Button, "child", 0, [9], -29, 4)).ToArray();
using var input = new MemoryStream(bytes);
var roots = loader.LoadFromStream(input, host);
Check(roots.Count == 1, "root count");
Control root = (Control)roots[0];
Check(root.Left == 0x12345678 && root.Top == -12 && root.Width == 300 && root.Height == 100,
    "Delphi default-aligned TGuiHeader coordinates use offsets 4,8,12,16");
Check(root.Enabled && !root.Visible && root.Transparent && !root.EnableFocus && root.Floating,
    "Delphi boolean header offsets 20..24");
Check(root.Name == "root" && root.Tag == (int)GuiControlRecordType.Form, "name/tag mapping");
Check(root.Children.Count == 1, "nested child count");
Control child = (Control)root.Children[0];
Check(child.Left == -29 && child.Top == -12 && child.Width == 300 && child.Height == 100,
    "negative child coordinates survive little-endian decoding");
Check(child.Enabled && !child.Visible && child.Transparent && !child.EnableFocus && child.Floating,
    "child flags");
Check(reader.Types.SequenceEqual([GuiControlRecordType.Form, GuiControlRecordType.Button]), "parent payload consumed before child");
Check(root.Payload.SequenceEqual(new byte[] { 7, 8 }) && child.Payload.SequenceEqual(new byte[] { 9 }), "type payload boundaries");
Check(input.Position == input.Length && host.Children.Count == 1, "stream and owner state");

// This 40-byte control header is copied from the first TGuiImageForm record in
// Client-HGE/DxComponent/GUI_Backup/Mir.GUI (file version 20100101), whose 800x600
// geometry is encoded at Delphi's aligned offsets 12/16. The child count is zeroed so
// the fixture can validate just this real header without including its VCL payload.
byte[] realFileHeader = Convert.FromHexString(
    "01000000000000000000000020030000580200000101000000000700090000009C58660102000000");
BinaryPrimitives.WriteInt32LittleEndian(realFileHeader.AsSpan(36), 0);
using var realRecord = new MemoryStream(realFileHeader.Concat(Encoding.ASCII.GetBytes("DLoginDlg")).ToArray());
var realLoader = new DxGuiManageLoader(registry,
    new PayloadReader(new Dictionary<GuiControlRecordType, int> { [GuiControlRecordType.Form] = 0 }), Encoding.ASCII);
Control real = (Control)realLoader.LoadFromStream(realRecord, new Control(GuiControlRecordType.None)).Single();
Check(real.Left == 0 && real.Top == 0 && real.Width == 800 && real.Height == 600,
    "known on-disk Delphi Mir.GUI header geometry");
Check(real.Name == "DLoginDlg" && realRecord.Position == realRecord.Length, "known real header name and boundary");

Console.WriteLine("GuiManage Delphi header offset checks passed.");

sealed class Control(GuiControlRecordType type) : IGuiRuntimeControl
{
    private readonly List<IGuiRuntimeControl> _children = [];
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
    public void AddChild(IGuiRuntimeControl child) => _children.Add(child);
    public void ApplySerializedPayload(ReadOnlyMemory<byte> payload, int guiVersion) => Payload = payload.ToArray();
}

sealed class PayloadReader(IReadOnlyDictionary<GuiControlRecordType, int> lengths) : IGuiRuntimePayloadReader
{
    public List<GuiControlRecordType> Types { get; } = [];
    public ReadOnlyMemory<byte> ReadPayload(Stream stream, GuiControlRecordType type, int guiVersion)
    {
        Types.Add(type);
        int length = lengths[type];
        byte[] payload = new byte[length];
        stream.ReadExactly(payload);
        return payload;
    }
}
