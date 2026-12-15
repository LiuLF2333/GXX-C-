using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var calls = new List<int>();
int RandomStub(int range) { calls.Add(range); return 0; }

Check(!CanStonePolicy.CanStone(true, 9, 3, RandomStub), "unparalysis immunity denies stone");
Check(calls.Count == 0, "immune object does not consume the shared Delphi random stream");

Check(CanStonePolicy.CanStone(false, 9, 3, RandomStub), "random zero permits stone");
Check(calls.SequenceEqual(new[] { 12 }), "byte resistance plus Integer value is passed to Delphi Random");

calls.Clear();
bool denied = CanStonePolicy.CanStone(false, 7, -2, range => { calls.Add(range); return 1; });
Check(!denied && calls.SequenceEqual(new[] { 5 }), "nonzero random value denies stone");

calls.Clear();
Check(CanStonePolicy.CanStone(false, 0, 0, range => { calls.Add(range); return 0; }),
    "zero range result follows the Delphi RTL callback's result");
Check(calls.SequenceEqual(new[] { 0 }), "zero range is passed through instead of normalized");

calls.Clear();
int overflowRange = unchecked(5 + int.MaxValue);
Check(CanStonePolicy.CanStone(false, 5, int.MaxValue, range => { calls.Add(range); return 0; }),
    "the operation result still depends only on the RTL random result");
Check(calls.SequenceEqual(new[] { overflowRange }) && overflowRange == int.MinValue + 4,
    "the Integer addition uses the project's unchecked Delphi-compatible overflow behavior");

bool nullRejected = false;
try { CanStonePolicy.CanStone(true, 0, 0, null!); }
catch (ArgumentNullException ex) { nullRejected = ex.ParamName == "delphiRandom"; }
Check(nullRejected, "required Delphi random source is explicit even on immunity path");

Console.WriteLine("CanStonePolicy checks passed.");
