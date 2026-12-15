using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var events = new List<string>();
var entries = new List<Wave9_048_NewIdAttemptEntry>();
int reads = 0;
bool disabled = Wave9_048_NewIdAttemptPolicy.Check(false, 3, entries, 42,
    () => { reads++; return 10; }, () => events.Add("enter"), () => events.Add("exit"));
Check(!disabled && events.Count == 0 && reads == 0 && entries.Count == 0,
    "disabled guard returns before locking or reading the clock");

uint[] firstTicks = [100];
int firstIndex = 0;
bool first = Wave9_048_NewIdAttemptPolicy.Check(true, 3, entries, 42,
    () => firstTicks[firstIndex++], () => events.Add("enter"), () => events.Add("exit"));
Check(!first && entries.Count == 1 && entries[0].Count == 1 && entries[0].Tick == 100,
    "first address inserts count one and samples the tick once");
Check(events.SequenceEqual(["enter", "exit"]), "new entry remains inside the critical section");

uint[] withinTicks = [4_099];
int withinIndex = 0;
events.Clear();
bool exceeded = Wave9_048_NewIdAttemptPolicy.Check(true, 1, entries, 42,
    () => withinTicks[withinIndex++], () => events.Add("enter"), () => events.Add("exit"));
Check(exceeded && entries[0].Count == 2 && withinIndex == 1,
    "3999ms remains in the active window and increments before checking the threshold");
Check(events.SequenceEqual(["enter", "exit"]), "in-window check unlocks after returning its result");

entries[0].Count = 2;
entries[0].Tick = 100;
uint[] expiredTicks = [4_100, 4_200];
int expiredIndex = 0;
bool expired = Wave9_048_NewIdAttemptPolicy.Check(true, 3, entries, 42,
    () => expiredTicks[expiredIndex++], () => events.Add("enter"), () => events.Add("exit"));
Check(!expired && entries[0].Tick == 4_200 && entries[0].Count == 1 && expiredIndex == 2,
    "expired window uses a second fresh tick read, then decays the old count");

entries[0].Count = 1;
entries[0].Tick = 100;
uint[] removalTicks = [4_100, 4_101];
int removalIndex = 0;
_ = Wave9_048_NewIdAttemptPolicy.Check(true, 3, entries, 42,
    () => removalTicks[removalIndex++], () => events.Add("enter"), () => events.Add("exit"));
Check(entries.Count == 0 && removalIndex == 2, "expired count decaying to zero removes the entry");

entries.Add(new Wave9_048_NewIdAttemptEntry(9, 4, uint.MaxValue - 10));
uint[] wrapTicks = [5];
int wrapIndex = 0;
bool wrapped = Wave9_048_NewIdAttemptPolicy.Check(true, 4, entries, 9,
    () => wrapTicks[wrapIndex++], () => events.Add("enter"), () => events.Add("exit"));
Check(wrapped && entries[0].Count == 5, "elapsed tick arithmetic wraps as unsigned 32-bit Delphi DWORD");

entries[0].Count = 2;
entries[0].Tick = 100;
var failure = new InvalidOperationException("second tick");
int failureReads = 0;
events.Clear();
try
{
    Wave9_048_NewIdAttemptPolicy.Check(true, 5, entries, 9,
        () => ++failureReads == 1 ? 4_100U : throw failure,
        () => events.Add("enter"), () => events.Add("exit"));
    throw new InvalidOperationException("Expected tick source failure.");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { }
Check(entries[0].Count == 2 && entries[0].Tick == 100 && events.SequenceEqual(["enter", "exit"]),
    "failure during fresh tick read preserves old fields and releases the lock");

Console.WriteLine("Wave9/048 LoginGate new-ID attempt checks passed.");
