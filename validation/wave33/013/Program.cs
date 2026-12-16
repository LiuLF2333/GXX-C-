using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SellPlayer.pas"));
Check(pascal.Contains("UserEngine.m_AutoLoadSellPlayerList.LockW(2)", StringComparison.Ordinal),
    "Delphi passes diagnostic lock ID 2 to LockW");
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SellPlayer.cs"));
Check(csharp.Contains("LockAutoLoadSellPlayerWrite(int lockId)", StringComparison.Ordinal),
    "C# host contract names the argument as a lock ID rather than a timeout");

var host = new Host { MultiThreadRun = true };
using var list = new SellPlayerList(host, System.Text.Encoding.ASCII);
Check(list.AddSellPlayer("account", "Player", "Delegate", 0, 1, DateTime.UnixEpoch, false, string.Empty),
    "insert queue item");
list.AutoLoadSellPlayer();
Check(host.Events.SequenceEqual(["start:false", "lock:2", "enqueue", "unlock", "start:true", "message"]),
    "queue handoff keeps source lock, enqueue, unlock, and worker-start order");
Check(host.TickReads == 1 && host.Request?.StartLogin == false && host.Request.StartLoginTick == 101,
    "offline request receives the per-entry tick and start flag");

var failingHost = new Host { MultiThreadRun = true, ThrowOnEnqueue = true };
using var failingList = new SellPlayerList(failingHost, System.Text.Encoding.ASCII);
failingList.AddSellPlayer("account", "Player", "Delegate", 0, 1, DateTime.UnixEpoch, false, string.Empty);
bool threw = false;
try { failingList.AutoLoadSellPlayer(); }
catch (InvalidOperationException) { threw = true; }
Check(threw && failingHost.Events.SequenceEqual(["start:false", "lock:2", "enqueue", "unlock"]),
    "queue exceptions propagate while the source finally path releases the lock");

Console.WriteLine("SellPlayer queue lock-ID and finally checks passed.");

sealed class Host : ISellPlayerHost
{
    public string EnvironmentDirectory => string.Empty;
    public bool MultiThreadRun { get; init; }
    public bool ThrowOnEnqueue { get; init; }
    public int TickReads { get; private set; }
    public SellPlayerOfflineLoadRequest? Request { get; private set; }
    public List<string> Events { get; } = [];
    public int PendingAutoLoadSellPlayerCount => Request is null ? 0 : 1;
    public uint GetTickCount32() { TickReads++; return 100u + (uint)TickReads; }
    public bool FileExists(string path) => false;
    public ISellPlayerIni OpenIni(string path) => throw new NotSupportedException();
    public int ComparePlayerNames(string left, string right) => StringComparer.OrdinalIgnoreCase.Compare(left, right);
    public void SetStartAutoLoadSellPlayer(bool value) => Events.Add($"start:{value.ToString().ToLowerInvariant()}");
    public void LockAutoLoadSellPlayerWrite(int lockId) => Events.Add($"lock:{lockId}");
    public void UnlockAutoLoadSellPlayerWrite() => Events.Add("unlock");
    public void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request)
    {
        Events.Add("enqueue");
        if (ThrowOnEnqueue) throw new InvalidOperationException("simulated queue failure");
        Request = request;
    }
    public void MainOutMessage(string message) => Events.Add("message");
}
