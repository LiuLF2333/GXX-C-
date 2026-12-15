using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new ClearHost();
Wave7_046_BlockClearClick.OnClick(null, host);
Check(host.Events.SequenceEqual(new[] { "lock", "count", "free:0", "free:1", "clear-global", "unlock", "clear-ui" }), "clear order");
host = new ClearHost { ThrowOnFirstFree = true };
try { Wave7_046_BlockClearClick.OnClick(null, host); throw new Exception("Expected callback failure."); }
catch (TestException) { }
Check(!host.Events.Contains("unlock") && !host.Events.Contains("clear-ui"), "Delphi exception skips unlock and UI clear");
Console.WriteLine("Wave7/046 block clear checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class TestException : Exception { }
sealed class ClearHost : IWave7BlockClearHost
{
    public readonly List<string> Events = new();
    public bool ThrowOnFirstFree;
    public void LockPermanentAddressList() => Events.Add("lock");
    public int ReadPermanentAddressCount() { Events.Add("count"); return 2; }
    public void FreePermanentAddressAt(int index) { Events.Add($"free:{index}"); if (ThrowOnFirstFree) throw new TestException(); }
    public void ClearPermanentAddressList() => Events.Add("clear-global");
    public void UnlockPermanentAddressList() => Events.Add("unlock");
    public void ClearPermanentBlockListBox() => Events.Add("clear-ui");
}
