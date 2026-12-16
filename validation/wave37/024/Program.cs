using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SellPlayer.pas"));
string cs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SellPlayer.cs"));
string autoLoad = ExtractRoutine(pas, "procedure TSellPlayerList.AutoLoadSellPlayer;", "\nend;");
Check(pas.Contains("Account: string[ACCOUNT_LEN]", StringComparison.Ordinal) &&
      pas.Contains("Player: string[ACTOR_NAME_LEN]", StringComparison.Ordinal) &&
      pas.Contains("Delegater: string[ACTOR_NAME_LEN]", StringComparison.Ordinal) &&
      pas.Contains("SetUserName: string[ACTOR_NAME_LEN]", StringComparison.Ordinal),
    "the Delphi sale record uses its declared short-string fields");
Check(autoLoad.IndexOf("m_boStartAutoLoadSellPlayer := False", StringComparison.Ordinal) <
      autoLoad.IndexOf("LockW(2)", StringComparison.Ordinal) &&
      autoLoad.IndexOf("LockW(2)", StringComparison.Ordinal) < autoLoad.IndexOf("try", StringComparison.Ordinal) &&
      autoLoad.IndexOf("MyGetTickCount", StringComparison.Ordinal) < autoLoad.IndexOf("m_AutoLoadSellPlayerList.Add", StringComparison.Ordinal) &&
      autoLoad.IndexOf("finally", StringComparison.Ordinal) < autoLoad.IndexOf("UnLockW", StringComparison.Ordinal) &&
      autoLoad.IndexOf("UnLockW", StringComparison.Ordinal) < autoLoad.IndexOf("m_AutoLoadSellPlayerList.Count > 0", StringComparison.Ordinal),
    "the Delphi handoff order and exception region remain anchored");
Check(cs.Contains("LockAutoLoadSellPlayerWrite(int lockId)", StringComparison.Ordinal) &&
      cs.Contains("StartLogin: false", StringComparison.Ordinal) &&
      cs.Contains("SessionInfo: null", StringComparison.Ordinal),
    "the managed host and offline request expose the source's lock and login contract");

var host = new FakeHost { MultiThreadRun = true };
using (var list = new SellPlayerList(host, Encoding.ASCII))
{
    list.AddSellPlayer("acct-a", "Alpha", "owner-a", 2, 55, new DateTime(2024, 1, 2), true, "Buyer");
    list.AddSellPlayer("acct-b", "Beta", "owner-b", 1, 66, new DateTime(2024, 2, 3), false, string.Empty);
    host.Pending.Add(new SellPlayerOfflineLoadRequest("preexisting", "already-queued", true, 17, new object()));
    host.Tick = 100;
    host.TickStep = 5;
    list.AutoLoadSellPlayer();
    Check(host.Events.SequenceEqual(new[] { "start:false", "lock:2", "add:Alpha", "add:Beta", "unlock", "start:true", "message:正在登录出售角色..." }),
        "the populated handoff preserves lock ID, insertion order, and start/message order");
    Check(host.Pending.Count == 3 &&
          host.Pending[1] == new SellPlayerOfflineLoadRequest("acct-a", "Alpha", false, 100, null) &&
          host.Pending[2] == new SellPlayerOfflineLoadRequest("acct-b", "Beta", false, 105, null),
        "each request carries the record fields and a separately sampled 32-bit tick");
}

var addFailure = new FakeHost { MultiThreadRun = true, ThrowOnAdd = true };
using (var list = new SellPlayerList(addFailure, Encoding.ASCII))
{
    list.AddSellPlayer("acct", "Alpha", "owner", 0, 1, DateTime.UnixEpoch, false, string.Empty);
    try
    {
        list.AutoLoadSellPlayer();
        throw new InvalidOperationException("host add failure should propagate");
    }
    catch (HostAddException) { }
    Check(addFailure.Events.SequenceEqual(new[] { "start:false", "lock:2", "add:Alpha", "unlock" }),
        "an add failure propagates after finally unlock and skips post-loop state/message calls");
}

var lockFailure = new FakeHost { MultiThreadRun = true, ThrowOnLock = true };
using (var list = new SellPlayerList(lockFailure, Encoding.ASCII))
{
    list.AddSellPlayer("acct", "Alpha", "owner", 0, 1, DateTime.UnixEpoch, false, string.Empty);
    try
    {
        list.AutoLoadSellPlayer();
        throw new InvalidOperationException("lock failure should propagate");
    }
    catch (LockFailureException) { }
    Check(lockFailure.Events.SequenceEqual(new[] { "start:false", "lock:2" }),
        "a lock failure occurs before the protected try and does not attempt unlock");
}

Console.WriteLine("SellPlayer Delphi host-contract checks passed.");

static string ExtractRoutine(string text, string start, string end)
{
    int begin = text.IndexOf(start, StringComparison.Ordinal);
    if (begin < 0) throw new InvalidOperationException($"Missing Pascal source anchor {start}");
    int finish = text.IndexOf(end, begin + start.Length, StringComparison.Ordinal);
    if (finish < 0) throw new InvalidOperationException($"Missing Pascal routine terminator after {start}");
    return text[begin..finish];
}

sealed class HostAddException : Exception;
sealed class LockFailureException : Exception;

sealed class FakeHost : ISellPlayerHost
{
    public string EnvironmentDirectory => "env\\";
    public bool FileExists(string path) => false;
    public ISellPlayerIni OpenIni(string path) => throw new NotSupportedException();
    public int ComparePlayerNames(string left, string right) => StringComparer.OrdinalIgnoreCase.Compare(left, right);
    public bool MultiThreadRun { get; set; }
    public uint Tick { get; set; }
    public uint TickStep { get; set; }
    public bool ThrowOnAdd { get; set; }
    public bool ThrowOnLock { get; set; }
    public List<SellPlayerOfflineLoadRequest> Pending { get; } = [];
    public List<string> Events { get; } = [];
    public uint GetTickCount32() { uint tick = Tick; Tick = unchecked(Tick + TickStep); return tick; }
    public void SetStartAutoLoadSellPlayer(bool value) => Events.Add($"start:{value.ToString().ToLowerInvariant()}");
    public int PendingAutoLoadSellPlayerCount => Pending.Count;
    public void LockAutoLoadSellPlayerWrite(int lockId)
    {
        Events.Add($"lock:{lockId}");
        if (ThrowOnLock) throw new LockFailureException();
    }
    public void UnlockAutoLoadSellPlayerWrite() => Events.Add("unlock");
    public void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request)
    {
        Events.Add($"add:{request.CharacterName}");
        if (ThrowOnAdd) throw new HostAddException();
        Pending.Add(request);
    }
    public void MainOutMessage(string message) => Events.Add($"message:{message}");
}
