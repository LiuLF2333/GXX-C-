using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new Host { Exists = true, Lines = [
    "; comment", "", "*\tAlice\t10.0.0.1", "1\tBob\t10.0.0.2", "9\t\"Quoted Name\"\t192.0.2.1", "0\tignored", "x\tignored", " \tignored" ] };
Check(Wave6LocalDbAdminListPolicy.Load("env\\", host), "existing file loads");
Check(host.File == "env\\AdminList.txt", "path append");
Check(host.Entries.SequenceEqual([new(10, "Alice", "10.0.0.1"), new(9, "Bob", "10.0.0.2"), new(1, "Quoted Name", "192.0.2.1")]), "levels and fields preserve order");
Check(host.Events.SequenceEqual(["exists", "lock:1", "clear", "add:10", "add:9", "add:1", "unlock"]), "lock and mutation order");

var missing = new Host { Exists = false };
Check(!Wave6LocalDbAdminListPolicy.Load("x", missing) && missing.Events.SequenceEqual(["exists"]), "missing file short circuits");
var fail = new Host { Exists = true, ThrowOnRead = true };
Expect<InvalidOperationException>(() => Wave6LocalDbAdminListPolicy.Load("x", fail));
Check(fail.Events.SequenceEqual(["exists", "lock:1", "clear", "unlock"]), "read failure still unlocks");
var addFail = new Host { Exists = true, Lines = ["*x/y"], ThrowOnAdd = true };
Expect<InvalidOperationException>(() => Wave6LocalDbAdminListPolicy.Load("x", addFail));
Check(addFail.Events.SequenceEqual(["exists", "lock:1", "clear", "add:10", "unlock"]), "add failure still unlocks");
Console.WriteLine("Wave6 LocalDB AdminList checks passed.");

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
static void Expect<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException("exception expected"); }

sealed class Host : ILocalDbAdminListHost
{
    public bool Exists; public string File = ""; public IReadOnlyList<string> Lines = []; public List<LocalDbAdminEntry> Entries = []; public List<string> Events = [];
    public bool ThrowOnRead; public bool ThrowOnAdd;
    public bool FileExists(string fileName) { File = fileName; Events.Add("exists"); return Exists; }
    public IReadOnlyList<string> ReadAnsiLines(string fileName) { if (ThrowOnRead) throw new InvalidOperationException("read"); return Lines; }
    public void LockWrite(int reason) => Events.Add($"lock:{reason}");
    public void ClearEntries() => Events.Add("clear");
    public void AddEntry(LocalDbAdminEntry entry) { Events.Add($"add:{entry.Level}"); if (ThrowOnAdd) throw new InvalidOperationException("add"); Entries.Add(entry); }
    public void UnlockWrite() => Events.Add("unlock");
}
