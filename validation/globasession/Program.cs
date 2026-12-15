using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var list = new GlobaSessionList();
list.Add(null);
list.Add(new TGlobaSessionInfo("Alice", "127.0.0.1", 7, 8, false, false, false, false, 10, DateTime.UnixEpoch));
list.Add(new TGlobaSessionInfo("ALICE", "127.0.0.2", 7, 9, true, true, true, false, 11, DateTime.UnixEpoch.AddMinutes(1)));

TGlobaSessionInfo?[] initial = list.Snapshot();
Assert(initial.Length == 3 && initial[0] is null, "snapshot retains null TList slots and count");
Assert(initial[1]?.SAccount == "Alice" && initial[2]?.SAccount == "ALICE", "insertion order preserved");
Assert(list.RemoveSession("alice", 7), "case-insensitive first match removed like SameText");
Assert(list.Snapshot()[1]?.SIPaddr == "127.0.0.2", "only first duplicate removed");
Assert(list.UpdateFirst(7, s => s with { BoStartPlay = true }), "session update by first ID");
Assert(list.Snapshot()[1]?.BoStartPlay == true, "record replacement committed atomically");
Assert(!list.RemoveAt(-1) && !list.RemoveAt(99), "invalid indexes are ignored");

using var concurrent = new GlobaSessionList();
var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
Task[] writers = Enumerable.Range(0, 6).Select(worker => Task.Run(() =>
{
    try
    {
        for (int i = 0; i < 750; i++)
        {
            int id = worker * 1000 + i;
            concurrent.Add(new TGlobaSessionInfo($"u{id}", "::1", id, i, false, false, false, false, (uint)i, DateTime.UnixEpoch));
            if ((i & 3) == 0) concurrent.UpdateFirst(id, row => row with { BoLoadRcd = true });
            if ((i & 7) == 0) concurrent.RemoveSession($"U{id}", id);
        }
    }
    catch (Exception ex) { errors.Enqueue(ex); }
})).ToArray();
Task reader = Task.Run(() =>
{
    try
    {
        while (writers.Any(w => !w.IsCompleted))
        {
            TGlobaSessionInfo?[] snapshot = concurrent.Snapshot();
            foreach (TGlobaSessionInfo? row in snapshot)
                if (row is not null && (row.SAccount.Length == 0 || row.NSessionID < 0))
                    throw new InvalidOperationException("torn session row");
        }
    }
    catch (Exception ex) { errors.Enqueue(ex); }
});
await Task.WhenAll(writers.Append(reader));
Assert(errors.IsEmpty, string.Join(Environment.NewLine, errors));
Assert(concurrent.Count > 0, "concurrent additions persisted");
TGlobaSessionInfo?[] final = concurrent.Snapshot();
Assert(final.Length == concurrent.Count, "Count and snapshot agree after concurrent writes");

concurrent.Dispose();
bool disposedReadThrows = false;
try { _ = concurrent.Snapshot(); } catch (ObjectDisposedException) { disposedReadThrows = true; }
Assert(disposedReadThrows, "post-dispose read is rejected");
Console.WriteLine("Global-session concurrency and bounds checks passed");
