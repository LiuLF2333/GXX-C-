using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Encoding encoding = M2MessageEncoding.Default;
Check(encoding.CodePage > 0, "default ACP code page");
byte[] payload = M2MessageEncoding.Encode("hello世界");
Check(payload.Length == encoding.GetByteCount("hello世界"), "ACP payload byte count");
Check(M2MessageEncoding.Decode(payload) == "hello世界", "ACP round trip");
byte[] nullTerminated = M2MessageEncoding.EncodeNullTerminated("abc");
Check(nullTerminated.Length == 4 && nullTerminated[^1] == 0, "NUL terminator");
Check(M2MessageEncoding.Encode(null).Length == 0, "null payload");
Check(M2MessageEncoding.Decode(ReadOnlySpan<byte>.Empty) == string.Empty, "empty decode");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "M2Engine", "ObjBase.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
string pascal = File.ReadAllText(Path.Combine(root!.FullName, "M2Engine", "ObjBase.pas"));
Check(pascal.Contains("sMsg: AnsiString", StringComparison.Ordinal), "AnsiString source anchor");
Check(pascal.Contains("Move(sMsg[1], SendMessage.Buff^, Length(sMsg))", StringComparison.Ordinal), "raw payload source anchor");
Console.WriteLine($"M2 message encoding checks passed (ACP {encoding.CodePage})");
