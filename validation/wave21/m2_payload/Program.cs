using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var codec = new M2AnsiPayloadCodec(Encoding.GetEncoding(1252));
byte[] empty = codec.Encode(null);
Check(empty.Length == 0, "null payload");
byte[] bytes = codec.Encode("Aé");
Check(bytes.SequenceEqual(new byte[] { 0x41, 0xE9 }), "explicit ACP bytes");
Check(codec.Decode(bytes) == "Aé", "round trip");
Check(!bytes.Contains((byte)0), "no implicit NUL terminator");
byte[] embedded = codec.Encode("a\0b");
Check(embedded.Length == 3 && codec.Decode(embedded) == "a\0b", "embedded NUL uses BuffLen");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "M2Engine", "ObjBase.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
string pascal = File.ReadAllText(Path.Combine(root!.FullName, "M2Engine", "ObjBase.pas"));
Check(pascal.Contains("SendMessage.BuffLen := Length(sMsg)", StringComparison.Ordinal), "BuffLen source anchor");
Check(pascal.Contains("Move(sMsg[1], SendMessage.Buff^, Length(sMsg))", StringComparison.Ordinal), "raw copy source anchor");
Console.WriteLine("M2 Ansi payload checks passed");
