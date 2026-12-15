using System.Text;
using GameOfGeeM2.CSharp.LoginSrv;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var pending = new StringBuilder("orphan)");
var frames = MasSockFrameParserPolicy.Drain(pending);
Require(frames.Count == 0, "an unmatched closing delimiter must not produce a frame");
Require(pending.ToString() == "orphan)", "Delphi ArrestStringEx preserves an incomplete receive buffer");

pending.Append("(1030/Shard/1/2)");
frames = MasSockFrameParserPolicy.Drain(pending);
Require(frames.SequenceEqual(new[] { "1030/Shard/1/2" }), "completed frame extraction mismatch");
Require(pending.Length == 0, "consumed frame should be removed");

pending.Append("noise(1030/A/0/1)(1040/1");
frames = MasSockFrameParserPolicy.Drain(pending);
Require(frames.SequenceEqual(new[] { "1030/A/0/1" }), "multiple frame extraction mismatch");
Require(pending.ToString() == "(1040/1", "partial trailing frame must remain buffered");

pending.Clear();
pending.Append("noise(1040/partial");
frames = MasSockFrameParserPolicy.Drain(pending);
Require(frames.Count == 0 && pending.ToString() == "noise(1040/partial",
    "ArrestStringEx retains garbage before an incomplete opening frame");

Console.WriteLine("LoginSrv MasSock parser boundary checks passed.");
