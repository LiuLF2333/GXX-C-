using GameOfGeeM2.CSharp.LoginGate;

var root = AppContext.BaseDirectory;
var grobal = File.ReadAllText(Path.Combine(root, "DelphiGrobal2.pas"));
var delphiEdcode = File.ReadAllText(Path.Combine(root, "DelphiEDcode.pas"));
Check(grobal.Contains("Recog: Int64", StringComparison.Ordinal),
    "Delphi TDefaultMessage declares Recog as Int64");
Check(delphiEdcode.Contains("Encode6BitBuf(@Msg, @Result[1], SizeOf(Msg), Length(Result));", StringComparison.Ordinal) &&
      delphiEdcode.Contains("Decode6BitBuf(@S[1], @Result, Length(S), SizeOf(Result));", StringComparison.Ordinal),
    "Delphi encodes and decodes the complete native message record");

var protocol = new LoginGateProtocol();
long[] recognitions = [0, -1, 0x1_0000_0000L, -0x1_0000_0001L, long.MinValue, long.MaxValue];
foreach (long recognition in recognitions)
{
    var source = new LoginGateCommand(503, recognition, 11, 12, 13);
    var decoded = protocol.DecodeMessage(protocol.EncodeMessage(source));
    Check(decoded == source, $"Int64 recognition round-trips exactly for {recognition}");
}

var positiveBoundary = protocol.DecodeMessage(protocol.EncodeMessage(
    new LoginGateCommand(503, 0x1_0000_0000L, 0, 0, 0)));
Check(positiveBoundary.Recognition != 0,
    "positive values whose low 32 bits are zero do not trigger the zero-recognition branch");

var negativeBoundary = protocol.DecodeMessage(protocol.EncodeMessage(
    new LoginGateCommand(503, -0x1_0000_0001L, 0, 0, 0)));
Check(negativeBoundary.Recognition != -1,
    "negative values whose low 32 bits are minus one do not trigger the minus-one branch");

var rewritten = protocol.MakeDefaultMessage(503,
    new LoginGateCommand(2009, long.MaxValue, 3, 4, 5));
Check(rewritten.Identifier == 503 && rewritten.Recognition == long.MaxValue,
    "password-failure message replacement retains the full recognition value");

Console.WriteLine("LoginGate Int64 recognition Release checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}
