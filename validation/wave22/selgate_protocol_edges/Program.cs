using System.Text;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var sourceRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../.."));
var appMainPas = File.ReadAllText(Path.Combine(sourceRoot, "SelGate", "AppMain.pas"));
var miscPas = File.ReadAllText(Path.Combine(sourceRoot, "SelGate", "Misc.pas"));
Check(appMainPas.Contains("if NativeUInt(pTREnd) - NativeUInt(pTRBuf) <= 2", StringComparison.Ordinal),
    "Delphi CltOnRead keeps a two-byte tail pending");
Check(appMainPas.Contains("ClientThread.ReaderDone(NativeUInt(pTRBuf) - NativeUInt(Buffer))", StringComparison.Ordinal),
    "Delphi CltOnRead acknowledges only the consumed prefix");
Check(miscPas.Contains("while ((c >= '0') and (c <= '9'))", StringComparison.Ordinal),
    "Delphi AnsiStrToVal accepts digits only");

var frames = new List<string>();
int consumed = SelGateServerPacketPolicy.DispatchFrames(
    Encoding.ASCII.GetBytes("noise%123$tail%45$"),
    payload => frames.Add(Encoding.ASCII.GetString(payload)));
Check(frames.SequenceEqual(["123", "45"]), "complete frames are dispatched in source order");
Check(consumed == "noise%123$tail%45$".Length, "all complete data is acknowledged");

Check(SelGateServerPacketPolicy.DispatchFrames(Encoding.ASCII.GetBytes("%$")) == 0,
    "two-byte %$ tail remains pending");
Check(SelGateServerPacketPolicy.DispatchFrames(Encoding.ASCII.GetBytes("%12")) == 0,
    "unterminated frame remains pending");
Check(SelGateServerPacketPolicy.DispatchFrames(Encoding.ASCII.GetBytes("%1$")) == 3,
    "one-byte payload is consumed but not dispatched");

var parsed = SelGateServerPacketPolicy.ParseLegacyInteger(Encoding.ASCII.GetBytes("123x"), out var digits);
Check(parsed == 123 && digits == 3, "digit prefix parsing matches AnsiStrToVal");
parsed = SelGateServerPacketPolicy.ParseLegacyInteger(Encoding.ASCII.GetBytes(" -12"), out digits);
Check(parsed == 0 && digits == 0, "whitespace and signs are not accepted by AnsiStrToVal");
parsed = SelGateServerPacketPolicy.ParseLegacyInteger(Encoding.ASCII.GetBytes("2147483648"), out digits);
Check(parsed == int.MinValue && digits == 10, "unchecked Delphi Integer overflow is preserved");

Console.WriteLine("SelGate protocol edge checks passed.");
