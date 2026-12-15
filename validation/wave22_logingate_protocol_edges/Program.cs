using GameOfGeeM2.CSharp.LoginGate;

var root = AppContext.BaseDirectory;
var appMain = File.ReadAllText(Path.Combine(root, "DelphiAppMain.pas"));
var hutil = File.ReadAllText(Path.Combine(root, "DelphiHUtil32.pas"));
Check(appMain.Contains("ArrestStringEx_Ansi(SendMsg, '#', '!', S);", StringComparison.Ordinal),
    "LoginGate extracts the first #...! payload before decoding");
Check(hutil.Contains("P2 := P1", StringComparison.Ordinal) &&
      hutil.Contains("ArrestStr := Copy(Source, P2 - P + 1, P1 - P2)", StringComparison.Ordinal),
    "Delphi ArrestStringEx_Ansi copies only bytes between delimiters");

var protocol = new LoginGateProtocol();
var payload = new byte[] { 1, (byte)'#', 2, (byte)'!', 3 };
Check(protocol.ExtractMessage(payload, (byte)'#', (byte)'!').Span.SequenceEqual(new byte[] { 2 }),
    "delimiter extraction uses the first prefix and first following suffix");
Check(protocol.ExtractMessage(new byte[] { (byte)'!', 1 }, (byte)'#', (byte)'!').IsEmpty,
    "suffix before prefix does not produce a payload");
Check(protocol.ExtractMessage(new byte[] { (byte)'#', (byte)'!' }, (byte)'#', (byte)'!').IsEmpty,
    "empty Delphi payload remains empty");
Check(protocol.ExtractMessage(new byte[] { (byte)'#', 1 }, (byte)'#', (byte)'!').IsEmpty,
    "partial frame remains empty");

var command = new LoginGateCommand(ushort.MaxValue + 1, int.MinValue, -1, 65536, 65537);
var encoded = protocol.EncodeMessage(command);
Check(encoded.Length == 22, "a packed 16-byte message uses 22 encoded bytes");
var decoded = protocol.DecodeMessage(encoded);
Check(decoded.Identifier == 0 && decoded.Recognition == int.MinValue &&
      decoded.Param == ushort.MaxValue && decoded.Tag == 0 && decoded.Series == 1,
    "wire fields preserve Delphi Word truncation and signed Recog");

var invalid = encoded.ToArray();
invalid[3] = 0;
var invalidDecoded = protocol.DecodeMessage(invalid);
Check(invalidDecoded == default, "invalid six-bit input clears the packed record");
var extended = encoded.ToArray().Concat(new byte[] { (byte)'<' }).ToArray();
Check(protocol.DecodeMessage(extended) == decoded,
    "oversized input is truncated to Delphi's 16-byte destination capacity");

Console.WriteLine("LoginGate protocol edge checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}
