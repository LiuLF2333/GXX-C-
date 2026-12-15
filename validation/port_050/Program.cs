using GameOfGeeM2.CSharp.M2Engine;
using System.Collections;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Container surface behavior.
using (var list = new TSafeList("items"))
{
    list.Add(10);
    list.Add("x");
    Check(list.Count == 2 && (int)list[0]! == 10, "TSafeList ArrayList behavior");
    list.LockR(11);
    list.LockR(12); // recursive read locks match the source reader counter
    Check(list.LastLockId == 12, "latest diagnostic lock id");
    list.UnLockR();
    list.UnLockR();
    list.LockW(13);
    list[0] = 20;
    list.UnLockW();
    Check((int)list[0]! == 20 && list.LastLockId == 0, "write and release");
}

using (var strings = new TSafeStringList("strings"))
{
    strings.Add("Alice");
    strings.Add("Bob");
    Check(strings.IndexOf("alice") == 0 && strings.Contains("BOB"), "case-insensitive TStringList lookup");
    Check(strings.Text == "Alice\r\nBob\r\n", "TStringList text");
    strings.LockW(1);
    strings.Insert(1, "middle");
    strings.Delete(0);
    strings.UnLockW();
    Check(strings.ToArray().SequenceEqual(new[] { "middle", "Bob" }), "string list mutation");
}

// Readers may nest. A writer blocks readers until it releases the section.
using (var gate = new TM2CriticalSection("gate"))
{
    gate.LockR(1);
    gate.LockR(2);
    gate.UnLockR();
    gate.UnLockR();

    gate.LockW(3);
    using var entered = new ManualResetEventSlim(false);
    var reader = Task.Run(() => { gate.LockR(4); entered.Set(); gate.UnLockR(); });
    Check(!entered.Wait(TimeSpan.FromMilliseconds(80)), "reader must wait behind writer");
    gate.UnLockW();
    Check(entered.Wait(TimeSpan.FromSeconds(2)), "reader enters after writer release");
    reader.GetAwaiter().GetResult();

    var threw = false;
    try { gate.UnLockW(); }
    catch (SynchronizationLockException) { threw = true; }
    Check(threw, "unlock without ownership should reject misuse");
}

// Stress mutual exclusion and packed-state helpers.
using (var gate = new TM2CriticalSection("stress"))
{
    var inside = 0;
    var failures = 0;
    Parallel.For(0, 8, _ =>
    {
        for (var i = 0; i < 1000; i++)
        {
            gate.LockW(i);
            if (Interlocked.Increment(ref inside) != 1) Interlocked.Increment(ref failures);
            Interlocked.Decrement(ref inside);
            gate.UnLockW();
        }
    });
    Check(failures == 0 && inside == 0, "writer mutual exclusion");
}

var state = 0;
Check(M2Locker.BeginRead(ref state), "BeginRead");
Check(state == 2, "reader state increment");
Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(10)),
    "legacy $FFFFFFFC mask prevents a second reader");
Check(state == 2, "timed-out reader leaves the first reader state intact");
M2Locker.EndRead(ref state);
Check(state == 0, "EndRead returns to clear state");
Check(M2Locker.BeginWrite(ref state), "BeginWrite");
Check(state == 1, "writer flag");
Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(10)), "reader timeout behind writer");
Check(state == 1, "reader timeout leaves writer state intact");
M2Locker.EndWrite(ref state);
Check(state == 0, "EndWrite clears writer flag");
Check(M2Locker.SpinLock(ref state, "spin"), "SpinLock");
Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(10)), "reader timeout behind spin lock");
Check(M2Locker.SpinUnLock(ref state, "spin"), "SpinUnLock");

state = 2; // one reader remains active
Check(!M2Locker.BeginWrite(ref state, TimeSpan.FromMilliseconds(10)), "writer timeout behind reader");
Check(state == 2, "failed writer releases its intent and retains reader count");
M2Locker.EndRead(ref state);
Check(M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(20)), "reader proceeds after timed-out writer");
Check(!M2Locker.BeginRead(ref state, TimeSpan.FromMilliseconds(10)), "second reader still observes source mask");
M2Locker.EndRead(ref state);
Check(state == 0, "reader release clears state after timed-out writer");

Console.WriteLine("M2Locker compatibility checks passed.");
