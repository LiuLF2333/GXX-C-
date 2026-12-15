using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var events = new List<string>();
var state = new M2LockWrapperState("items") { LockerId = 17 };

// TSafeList suppresses the failed read diagnostic because its Delphi branch is commented out.
M2LockerWrapperPolicy.LockRead(M2LockWrapperKind.SafeList, state, 4, () => false, events.Add);
Check(state.IsLock && state.LockerId == 17 && events.Count == 0,
    "SafeList failed read keeps prior locker id and suppresses diagnostic");

state = new M2LockWrapperState("strings") { LockerId = 17 };
M2LockerWrapperPolicy.LockRead(M2LockWrapperKind.SafeStringList, state, 4, () => false, events.Add);
Check(state.IsLock && state.LockerId == 17 && events[^1] == "发现死锁:strings; 17, 4",
    "SafeStringList failed read reports prior and requested ids");

state = new M2LockWrapperState("critical");
M2LockerWrapperPolicy.LockRead(M2LockWrapperKind.CriticalSection, state, 9, () => true, events.Add);
Check(state.IsLock && state.LockerId == 9 && events.Count == 1,
    "successful read records lock id without diagnostic");
var ended = false;
M2LockerWrapperPolicy.UnlockRead(M2LockWrapperKind.CriticalSection, state, () => ended = true);
Check(ended && !state.IsLock && state.LockerId == 0, "critical read unlock clears id and flag");

state = new M2LockWrapperState("write") { LockerId = 2 };
M2LockerWrapperPolicy.LockWrite(state, 10, () => false, events.Add);
Check(state.IsLock && state.LockerId == 2 && events[^1] == "发现死锁:write; 2, 10",
    "failed write reports diagnostic and keeps old owner id");
M2LockerWrapperPolicy.UnlockWrite(state, () => { });
Check(!state.IsLock && state.LockerId == 0, "write unlock clears id and flag");

state = new M2LockWrapperState("safe-list") { LockerId = 8 };
M2LockerWrapperPolicy.LockRead(M2LockWrapperKind.SafeList, state, 3, () => true, events.Add);
M2LockerWrapperPolicy.UnlockRead(M2LockWrapperKind.SafeList, state, () => { });
Check(!state.IsLock && state.LockerId == 3, "SafeList read unlock preserves locker id per source");

state = new M2LockWrapperState("exception") { IsLock = true, LockerId = 12 };
var threw = false;
try { M2LockerWrapperPolicy.UnlockWrite(state, () => throw new ApplicationException("end")); }
catch (ApplicationException) { threw = true; }
Check(threw && state.IsLock && state.LockerId == 12,
    "end callback exception propagates before wrapper state cleanup");

Console.WriteLine("M2Locker wrapper policy checks passed.");

