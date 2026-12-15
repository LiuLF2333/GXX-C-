using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding gbk = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
var node = new object();
var source = new FakeSource(node, gbk.GetBytes("登录器界面"));

foreach (int column in new[] { -17, 0, 1, 4, 99 })
{
    string cellText = "caller-value";
    TFrmJSYDesign_vstObjectListGetText.GetText(source, node, column, textType: 12345, gbk, ref cellText);
    Equal("登录器界面", cellText, $"all columns use Name field (column={column})");
}
Sequence(new[]
{
    "trace-before:1234:FFFFFFEF", "trace-after:登录器界面",
    "trace-before:1234:00000000", "trace-after:登录器界面",
    "trace-before:1234:00000001", "trace-after:登录器界面",
    "trace-before:1234:00000004", "trace-after:登录器界面",
    "trace-before:1234:00000063", "trace-after:登录器界面"
}, source.TraceLog, "trace runs before data read and after assignment for every column");
Equal(5, source.ReadCount, "name pointer is read on every column");

source.SetBytes(new byte[] { 0xC9, 0xE8, 0xBC, 0xC6 }); // GBK: "设计"
string text = "old";
TFrmJSYDesign_vstObjectListGetText.GetText(source, node, column: 3, textType: -1, gbk, ref text);
Equal("设计", text, "uses supplied Delphi ANSI encoding");

source.SetBytes(Array.Empty<byte>());
text = "replaced-by-empty-AnsiString";
TFrmJSYDesign_vstObjectListGetText.GetText(source, node, column: 500, textType: 0, gbk, ref text);
Equal(string.Empty, text, "empty AnsiString clears CellText");

source.NodeDataSize = 7;
Throws<InvalidOperationException>(() =>
{
    string untouched = "existing";
    TFrmJSYDesign_vstObjectListGetText.GetText(source, node, 1, 0, gbk, ref untouched);
}, "rejects truncated 8-byte TJSYObjectEntry before native-name access");
Equal(7, source.ReadCount, "invalid node layout is rejected before reading name");

source.NodeDataSize = 8;
source.Payload = new DelphiAnsiStringPayload(new byte[] { 0x41 }, 2);
Throws<FormatException>(() =>
{
    string untouched = "existing";
    TFrmJSYDesign_vstObjectListGetText.GetText(source, node, 0, 0, gbk, ref untouched);
}, "rejects AnsiString length beyond bounded payload");

Console.WriteLine("TFrmJSYDesign.vstObjectListGetText: all-column Name mapping, GBK decode, bounds and trace semantics passed.");

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected '{expected}', got '{actual}'");
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    string[] left = expected.ToArray();
    string[] right = actual.ToArray();
    if (!left.SequenceEqual(right))
        throw new InvalidOperationException($"{message}: expected [{string.Join(" | ", left)}], got [{string.Join(" | ", right)}]");
}

static void Throws<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeSource(object node, byte[] bytes) : ITFrmJSYDesignObjectListTextSource
{
    public int NodeDataSize { get; set; } = 8;
    public int ReadCount { get; private set; }
    public DelphiAnsiStringPayload Payload { get; set; } = new(bytes, bytes.Length);
    public List<string> TraceLog { get; } = new();

    public nint GetNativeNodeAddress(object requestedNode)
    {
        if (!ReferenceEquals(node, requestedNode)) throw new InvalidOperationException("Unexpected node identity.");
        return (nint)0x1234;
    }

    public DelphiAnsiStringPayload GetNameAnsiString(object requestedNode)
    {
        if (!ReferenceEquals(node, requestedNode)) throw new InvalidOperationException("Unexpected node identity.");
        ReadCount++;
        return Payload;
    }

    public void TraceGetText(nint nodeAddress, int column) =>
        TraceLog.Add($"trace-before:{nodeAddress:X}:{unchecked((uint)column):X8}");

    public void TraceGetTextResult(string text) => TraceLog.Add($"trace-after:{text}");

    public void SetBytes(byte[] value) => Payload = new DelphiAnsiStringPayload(value, value.Length);
}
