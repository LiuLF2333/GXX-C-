using GameOfGeeM2.CSharp.LoginGate;

var appMain = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiAppMain.pas"));
var edcode = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiEDcode.pas"));
var grobal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiGrobal2.pas"));

Check(appMain.Contains("ArrestStringEx_Ansi(SendMsg, '#', '!', S);", StringComparison.Ordinal),
    "Delphi AppMain extracts the #...! payload before decoding");
Check(edcode.Contains("Decode6BitBuf(@S[1], @Result, Length(S), SizeOf(Result));", StringComparison.Ordinal),
    "Delphi DecodeMessage decodes the complete packed record");
Check(grobal.Contains("SM_SETL2PASSWORD = 2009", StringComparison.Ordinal) &&
      grobal.Contains("SM_CHECKL2PASSWORD = 2011", StringComparison.Ordinal) &&
      grobal.Contains("SM_SELECTSERVER_OK = 530", StringComparison.Ordinal) &&
      grobal.Contains("SM_PASSWD_FAIL = 503", StringComparison.Ordinal),
    "command identifiers match Common/Grobal2.pas");

var protocol = new LoginGateProtocol();
Check(protocol.SetSecondPassword == 2009 && protocol.CheckSecondPassword == 2011 &&
      protocol.SelectServerOk == 530 && protocol.PasswordFailed == 503,
    "protocol identifier properties are source-backed");

var command = new LoginGateCommand(530, -1, 2, 3, 4);
var encoded = protocol.EncodeMessage(command);
Check(encoded.Length == 22, "16-byte Delphi message encodes to 22 six-bit bytes");
var decoded = protocol.DecodeMessage(encoded);
Check(decoded == command, "encode/decode preserves signed recognition and word fields");

var framed = new byte[] { (byte)'x', (byte)'#', 1, 2, 3, (byte)'!', (byte)'z' };
Check(protocol.ExtractMessage(framed, (byte)'#', (byte)'!').Span.SequenceEqual(new byte[] { 1, 2, 3 }),
    "extract returns the first framed payload");
Check(protocol.ExtractMessage(new byte[] { (byte)'#', 1 }, (byte)'#', (byte)'!').IsEmpty,
    "partial frame returns empty payload");

var rewritten = protocol.MakeDefaultMessage(protocol.PasswordFailed, command);
Check(rewritten.Identifier == protocol.PasswordFailed && rewritten.Recognition == command.Recognition,
    "default message replacement only changes identifier");

Console.WriteLine("LoginGate protocol Release checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

