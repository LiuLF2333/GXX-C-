using System.Buffers.Binary;
using System.Drawing;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyMissingNodeDataIsNoOp();
VerifyNullObjectIsNoOp();
VerifyDisabledNonTabIsGray();
VerifyEnabledObjectUsesSenderFont();
VerifyDisabledRzTabSheetUsesSenderFont();
VerifyMalformedNodeDataRaisesBoundsError();
Console.WriteLine("MakeGameLogin fragment 118 checks passed.");

static void VerifyMissingNodeDataIsNoOp()
{
    var host = new TestHost { NodeData = null };
    bool defaultDraw = true;
    var result = Draw(host, ref defaultDraw);
    Equal(ObjectListDrawTextResult.NoNodeData, result, "nil node data result");
    Equal(0, host.EnabledReads, "nil node data does not inspect object");
    Equal(0, host.ColorWrites.Count, "nil node data does not change canvas font");
    Assert(defaultDraw, "the callback leaves DefaultDraw unchanged");
}

static void VerifyNullObjectIsNoOp()
{
    var host = new TestHost { NodeData = MakeNodeData(0) };
    bool defaultDraw = false;
    var result = Draw(host, ref defaultDraw);
    Equal(ObjectListDrawTextResult.NullObject, result, "nil object result");
    Equal(0, host.EnabledReads, "nil object avoids Enabled access");
    Equal(0, host.IsRzTabSheetChecks, "nil object avoids class test");
    Equal(0, host.ColorWrites.Count, "nil object does not change canvas font");
    Assert(!defaultDraw, "the callback leaves caller draw flag unchanged");
}

static void VerifyDisabledNonTabIsGray()
{
    var host = new TestHost
    {
        NodeData = MakeNodeData(0x12345678),
        Enabled = false,
        IsTabSheet = false,
        SenderFontColor = 0x00112233
    };
    bool defaultDraw = true;
    var result = Draw(host, ref defaultDraw, column: 6, text: "ignored text", cellRect: new Rectangle(1, 2, 3, 4));
    Equal(ObjectListDrawTextResult.DisabledObjectGray, result, "disabled ordinary control result");
    Equal((0x12345678u, 0x57), host.EnabledReadArguments.Single(), "Enabled byte address and VCL offset");
    EqualSequence(new uint[] { 0x12345678u }, host.TabChecks, "class test on disabled object");
    Equal(TFrmJSYDesign_vstObjectListDrawText.DisabledFontColor, host.ColorWrites.Single().Color,
        "disabled ordinary control gray color");
    Equal(0, host.SenderFontReads, "gray path does not read sender font");
    Assert(defaultDraw, "draw flag remains unchanged on gray path");
}

static void VerifyEnabledObjectUsesSenderFont()
{
    var host = new TestHost
    {
        NodeData = MakeNodeData(0x01020304),
        Enabled = true,
        IsTabSheet = false,
        SenderFontColor = unchecked((int)0xFF12AB34)
    };
    bool defaultDraw = false;
    var result = Draw(host, ref defaultDraw);
    Equal(ObjectListDrawTextResult.SenderFontColor, result, "enabled control result");
    Equal(0, host.IsRzTabSheetChecks, "enabled path short-circuits the class test");
    Equal(1, host.SenderFontReads, "enabled path reads sender font color");
    Equal(unchecked((int)0xFF12AB34), host.ColorWrites.Single().Color, "sender font color copied");
    Assert(!defaultDraw, "draw flag remains unchanged on sender-font path");
}

static void VerifyDisabledRzTabSheetUsesSenderFont()
{
    var host = new TestHost
    {
        NodeData = MakeNodeData(0xAABBCCDD),
        Enabled = false,
        IsTabSheet = true,
        SenderFontColor = 0x0000ABCD
    };
    bool defaultDraw = false;
    var result = Draw(host, ref defaultDraw);
    Equal(ObjectListDrawTextResult.SenderFontColor, result, "disabled TRzTabSheet result");
    EqualSequence(new uint[] { 0xAABBCCDDu }, host.TabChecks, "TRzTabSheet class queried when disabled");
    Equal(0x0000ABCD, host.ColorWrites.Single().Color, "disabled tab retains tree font color");
    Equal(1, host.SenderFontReads, "tab exception path reads sender font");
}

static void VerifyMalformedNodeDataRaisesBoundsError()
{
    var host = new TestHost { NodeData = new byte[7] };
    bool defaultDraw = true;
    bool threw = false;
    try
    {
        Draw(host, ref defaultDraw);
    }
    catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "node")
    {
        threw = true;
    }
    Assert(threw, "truncated node record raises bounds error instead of fabricating a pointer");
    Equal(0, host.EnabledReads, "malformed node data fails before object dereference");
    Equal(0, host.ColorWrites.Count, "malformed node data does not alter font color");
}

static ObjectListDrawTextResult Draw(TestHost host, ref bool defaultDraw, int column = 0,
    string? text = "text", Rectangle? cellRect = null) =>
    TFrmJSYDesign_vstObjectListDrawText.Execute(host, host.Sender, host.Canvas, host.Node,
        column, text, cellRect ?? Rectangle.Empty, ref defaultDraw);

static byte[] MakeNodeData(uint objectAddress)
{
    byte[] data = new byte[TFrmJSYDesign_vstObjectListDrawText.ObjectEntrySize];
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0, 4), 0xDEADBEEF); // Name string pointer, unused here.
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4, 4), objectAddress);
    return data;
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void EqualSequence<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

sealed class TestHost : ITFrmJSYDesignObjectListDrawTextHost
{
    public object Sender { get; } = new();
    public object Canvas { get; } = new();
    public object? Node { get; } = new();
    public ReadOnlyMemory<byte>? NodeData { get; set; }
    public bool Enabled { get; set; }
    public bool IsTabSheet { get; set; }
    public int SenderFontColor { get; set; }
    public int EnabledReads { get; private set; }
    public int IsRzTabSheetChecks { get; private set; }
    public int SenderFontReads { get; private set; }
    public List<(object? Canvas, int Color)> ColorWrites { get; } = new();
    public List<(uint Address, int Offset)> EnabledReadArguments { get; } = new();
    public List<uint> TabChecks { get; } = new();

    public ReadOnlyMemory<byte>? GetNodeData(object? sender, object? node)
    {
        if (!ReferenceEquals(Sender, sender)) throw new InvalidOperationException("Sender passed to GetNodeData changed.");
        if (!ReferenceEquals(Node, node)) throw new InvalidOperationException("Node passed to GetNodeData changed.");
        return NodeData;
    }

    public bool ReadLegacyEnabledFlag(uint objectAddress, int byteOffset)
    {
        EnabledReads++;
        EnabledReadArguments.Add((objectAddress, byteOffset));
        return Enabled;
    }

    public bool IsRzTabSheet(uint objectAddress)
    {
        IsRzTabSheetChecks++;
        TabChecks.Add(objectAddress);
        return IsTabSheet;
    }

    public int GetSenderFontColor(object? sender)
    {
        if (!ReferenceEquals(Sender, sender)) throw new InvalidOperationException("Sender passed to font lookup changed.");
        SenderFontReads++;
        return SenderFontColor;
    }

    public void SetTargetCanvasFontColor(object? targetCanvas, int color)
    {
        if (!ReferenceEquals(Canvas, targetCanvas)) throw new InvalidOperationException("Target canvas passed to font setter changed.");
        ColorWrites.Add((targetCanvas, color));
    }
}
