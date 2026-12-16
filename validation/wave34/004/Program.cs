using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RunSock.pas"));
int parserStart = pascal.IndexOf("procedure TRunSocket.ExecGateBuffers(", StringComparison.Ordinal);
int parserEnd = pascal.IndexOf("procedure TRunSocket.SocketRead(", parserStart, StringComparison.Ordinal);
Check(parserStart >= 0 && parserEnd > parserStart, "Delphi ExecGateBuffers source range exists");
string parser = pascal[parserStart..parserEnd];
Check(parser.Contains("nCheckMsgLen := abs(MsgHeader.nLength) + SizeOf(TM2MsgHeader)", StringComparison.OrdinalIgnoreCase),
    "Delphi computes the complete frame size from the absolute signed payload length");
Check(parser.Contains("Buff := Buff + SizeOf(TM2MsgHeader) + MsgHeader.nLength", StringComparison.Ordinal) &&
      parser.Contains("nLen := nLen - (MsgHeader.nLength + SizeOf(TM2MsgHeader))", StringComparison.Ordinal),
    "Delphi later advances and reduces the tail by the signed length");

string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RunSock.candidate.cs"));
Check(candidate.Contains("Math.Abs((long)header.Length)", StringComparison.Ordinal) &&
      candidate.Contains("consumed += (int)totalLength", StringComparison.Ordinal),
    "the managed decoder advances complete frames by the nonnegative body extent");

byte[] rawFrame = RunGateWireProtocol.CreateOutgoingFrame(5, 92, 7, 0, null, [0x41, 0x00, 0x42]);
var message = new RunGateDefaultMessage(0x0102030405060708, 0x1122, 0x3344, 0x5566, 0x7788);
byte[] framedMessage = RunGateWireProtocol.CreateOutgoingFrame(5, 91, 7, 3, message, [0x99, 0x88]);
var decoder = new RunGateFrameDecoder();
var frames = decoder.Feed(rawFrame.Concat(framedMessage).ToArray());
Check(frames.Count == 2, "managed parser continues after a negative-length raw frame");
Check(frames[0].Header.Length == -3 && frames[0].Body.SequenceEqual(new byte[] { 0x41, 0x00, 0x42 }),
    "raw frame body is consumed by its absolute byte count");
Check(frames[1].DefaultMessage == message && frames[1].Payload.Span.SequenceEqual(new byte[] { 0x99, 0x88 }),
    "the following default-message frame remains aligned");
Check(decoder.BufferedByteCount == 0, "both frames are fully consumed");

Console.WriteLine("RunSock signed-length source boundary checks passed.");
