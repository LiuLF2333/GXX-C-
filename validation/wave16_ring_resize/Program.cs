using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var ring = new TDxRingStream(4);
ring.WriteBuffer(new byte[] { 10, 20, 30 });
Require(ring.DataSize == 3 && ring.CanWriteSize == 1, "initial ring accounting");

ring.SetLength(6);
Require(ring.Length == 6, "growth updates capacity");
Require(ring.DataSize == 3 && ring.CanWriteSize == 3, "growth retains queued data and frees capacity");
var contents = new byte[3];
Require(ring.Read(contents, 0, contents.Length) == 3, "read after growth");
Require(contents.SequenceEqual(new byte[] { 10, 20, 30 }), "growth retains existing byte order");

ring.SetLength(2);
Require(ring.Length == 2 && ring.ReadPosition == 2 && ring.WritePosition == 2, "shrink clamps both positions");
Require(ring.DataSize == 2 && ring.CanWriteSize == 0, "clamped end positions follow Delphi full-ring accounting");

ring.SetLength(0);
Require(ring.Length == 0 && ring.ReadPosition == 0 && ring.WritePosition == 0, "zero capacity resets positions");
Require(ring.DataSize == 0 && ring.CanWriteSize == 0, "zero-capacity accounting");

ring.SetLength(3);
ring.WriteBuffer(new byte[] { 1, 2, 3 });
Require(ring.DataSize == 3, "zero-capacity ring can be resized and reused");
Console.WriteLine("PASS: TDxRingStream resizing preserves bytes and matches Delphi position/accounting behavior.");
