using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var state = 0;
Check(DelphiPackedLockPolicy.BeginRead(ref state, TimeSpan.FromMilliseconds(50)), "first reader enters");
Check(state == 2, "reader increments packed state by two");
Check(!DelphiPackedLockPolicy.BeginRead(ref state, TimeSpan.FromMilliseconds(10)), "legacy $FFFFFFFC mask makes a second reader time out");
Check(state == 2, "timed-out second reader leaves first reader state intact");
DelphiPackedLockPolicy.EndRead(ref state);
Check(state == 0, "readers release by two");

Check(DelphiPackedLockPolicy.BeginWrite(ref state, TimeSpan.FromMilliseconds(50)), "writer enters empty state");
Check(state == 1, "writer bit is one");
var readState = state;
Check(!DelphiPackedLockPolicy.BeginRead(ref readState, TimeSpan.FromMilliseconds(10)), "reader times out while writer bit is set");
Check(readState == 1, "reader timeout leaves writer state unchanged");
DelphiPackedLockPolicy.EndWrite(ref state);
Check(state == 0, "writer release clears packed state");

state = 2;
Check(!DelphiPackedLockPolicy.BeginWrite(ref state, TimeSpan.FromMilliseconds(10)), "writer times out with active reader");
Check(state == 2, "writer timeout does not clear active reader");
state = 1;
Check(!DelphiPackedLockPolicy.BeginWrite(ref state, TimeSpan.FromMilliseconds(10)),
    "legacy second timeout phase retains the failed result when a writer flag already exists");
Check(state == 1, "failed writer attempt leaves existing writer state unchanged");
DelphiPackedLockPolicy.EndWrite(ref state);

var yieldCalls = 0;
state = 1;
Check(!DelphiPackedLockPolicy.BeginRead(ref state, TimeSpan.FromMilliseconds(5), () => yieldCalls++),
    "custom yield still observes timeout");
Check(yieldCalls > 0, "contended read yields between CAS attempts");

state = 0;
Check(DelphiPackedLockPolicy.BeginWrite(ref state, TimeSpan.FromMilliseconds(20), () => yieldCalls++),
    "custom-yield writer enters");
DelphiPackedLockPolicy.EndWrite(ref state);
Check(state == 0, "custom-yield writer release");

Console.WriteLine("DelphiPackedLockPolicy checks passed.");
