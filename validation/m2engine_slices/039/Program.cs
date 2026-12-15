using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static byte[] Header(int length, uint code = RunGateWireProtocol.RunGateCode)
{
    return new RunGateMessageHeader(code, 0, 0, 0, 0, length).Encode();
}

// Differential oracle for the source parser's shared framing predicates:
// nCheckMsgLen := Abs(nLength) + SizeOf(TM2MsgHeader); valid only when < $8000.
static bool SourceAcceptsCompleteFrame(int signedLength) =>
    Math.Abs((long)signedLength) + RunGateMessageHeader.Size < 0x8000;

// Valid non-empty frame with an incomplete body must be retained intact, then emitted once complete.
var decoder = new RunGateFrameDecoder();
byte[] body = [0x11, 0x22, 0x33, 0x44, 0x55];
byte[] positive = RunGateWireProtocol.CreateOutgoingFrame(7, 1, 2, 3, null, body);
Assert(decoder.Feed(positive.AsSpan(0, 23)).Count == 0, "incomplete positive frame not emitted");
Assert(decoder.BufferedByteCount == 23, "incomplete header and body tail are retained");
var finished = decoder.Feed(positive.AsSpan(23));
Assert(finished.Count == 1 && finished[0].Header.Length == -body.Length, "completed signed-length frame emitted once");
Assert(finished[0].Body.SequenceEqual(body) && decoder.BufferedByteCount == 0, "completed body preserved and consumed");

// Negative lengths are the TSocketThread.Add convention for payloads without TDefaultMessage.
// Ensure partial arrivals use the magnitude for byte framing and never interpret payload as a default message.
var negativeDecoder = new RunGateFrameDecoder();
byte[] negative = RunGateWireProtocol.CreateOutgoingFrame(9, 45, 2, 0, null, body);
Assert(BinaryPrimitives.ReadInt32LittleEndian(negative.AsSpan(16)) == -5, "wire writer marks raw payload with negative length");
Assert(negativeDecoder.Feed(negative.AsSpan(0, 22)).Count == 0, "partial negative raw body held");
var negativeFrame = negativeDecoder.Feed(negative.AsSpan(22)).Single();
Assert(negativeFrame.Body.SequenceEqual(body), "negative frame consumes absolute payload length");
Assert(negativeFrame.DefaultMessage is null && negativeFrame.Payload.Span.SequenceEqual(body), "negative frame remains raw payload");

// Source threshold is strict (< 0x8000): total 32767 is valid, total 32768 is corrupt.
const int largestAcceptedBody = 0x7FFF - RunGateMessageHeader.Size;
Assert(SourceAcceptsCompleteFrame(largestAcceptedBody), "source accepts exact largest body");
Assert(!SourceAcceptsCompleteFrame(largestAcceptedBody + 1), "source rejects exact 0x8000 total");
Assert(!SourceAcceptsCompleteFrame(-largestAcceptedBody - 1), "source rejects negative exact 0x8000 total");
var minLengthDecoder = new RunGateFrameDecoder();
Assert(minLengthDecoder.Feed(Header(int.MinValue)).Count == 0, "managed decoder safely rejects Int32.MinValue length");
Assert(minLengthDecoder.BufferedByteCount < RunGateMessageHeader.Size, "minimum-int rejection resynchronizes without retaining corrupt header");
byte[] maxBodyFrame = RunGateWireProtocol.CreateOutgoingFrame(1, 2, 3, 4, null, new byte[largestAcceptedBody]);
var boundaryDecoder = new RunGateFrameDecoder();
Assert(boundaryDecoder.Feed(maxBodyFrame).Count == 1, "decoder accepts largest strict-bound frame");
var corruptBoundaryDecoder = new RunGateFrameDecoder();
Assert(corruptBoundaryDecoder.Feed(Header(-largestAcceptedBody - 1)).Count == 0, "decoder rejects over-bound negative header");
Assert(corruptBoundaryDecoder.BufferedByteCount < RunGateMessageHeader.Size, "invalid header resync keeps only sub-header tail");

// Noise scanning is bytewise: keep the last 19 bytes across calls, then resync to a later valid frame.
var resync = new RunGateFrameDecoder();
byte[] noise19 = Enumerable.Range(1, 19).Select(i => (byte)i).ToArray();
Assert(resync.Feed(noise19).Count == 0 && resync.BufferedByteCount == 19, "short noise tail retained until header can be checked");
var recovered = resync.Feed(positive);
Assert(recovered.Count == 1 && recovered[0].Body.SequenceEqual(body), "valid frame found after retained noise tail");
Assert(resync.BufferedByteCount == 0, "resync consumes recovered frame exactly");

// Empty payload frame is immediately complete; invalid magic is skipped without poisoning the next frame.
var zeroDecoder = new RunGateFrameDecoder();
byte[] zero = Header(0);
Assert(zeroDecoder.Feed(zero).Count == 1, "zero-length frame accepted");
var badMagicThenGood = new RunGateFrameDecoder();
byte[] invalidMagic = Header(0, 0x12345678);
var afterBad = badMagicThenGood.Feed(invalidMagic.Concat(zero).ToArray());
Assert(afterBad.Count == 1 && afterBad[0].Header.Code == RunGateWireProtocol.RunGateCode, "bytewise scan recovers after wrong magic");

Console.WriteLine("RunSock framing edge checks passed.");
