using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

var host = new FakeHost();
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var encoding = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
using var list = new SellPlayerList(host, encoding);
Check(list.IniFileName == "env\\SellPlayer.ini", "source path concatenation");

Check(list.AddSellPlayer("账户账户账户", "Zed", "委托甲", 1, 150, new DateTime(2024, 1, 2), false, ""), "first insert");
Check(list.AddSellPlayer("acct", "Alpha", "owner", 0, 100, DateTime.UnixEpoch, false, ""), "sorted insert");
Check(list[0].Player == "Alpha" && list[1].Player == "Zed", "case-insensitive sorted order");
Check(list[1].Account == "账户账户账", "shortstring byte truncation (10 bytes)");
Check(!list.AddSellPlayer("other", "ALPHA", "other", 0, 1, default, false, ""), "duplicate rejection case-insensitive");
Check(list.Search("Zed", out int existingIndex) && existingIndex == 1, "binary search returns matching midpoint");
Check(!list.Search("Middle", out int insertionIndex) && insertionIndex == 1, "binary search insertion index");
Check(list[1].IsBuying == false, "FillChar default for IsBuying");
list[1].IsBuying = true;
Check(list[1].IsBuying, "Items exposes mutable record state like a Delphi record pointer");
list[1].IsBuying = false;
list[1].Account = "ABCDEFGHIJKLM";
Check(list[1].Account == "ABCDEFGHIJ", "mutable ShortString field assignment truncates to byte capacity");
list[1].Account = "账户账户账";

Check(!list.DeletePlayer("Alpha", "wrong"), "delegater gate prevents deletion");
Check(list.DeletePlayer("Alpha", "OWNER"), "delegater comparison ignores case");
Check(host.Ini.WriteIntegerCalls > 0, "successful delete auto-saves");
Check(list.AddSellPlayer("acct", "丙", "owner", 2, 300, DateTime.UnixEpoch, true, "买家"), "reinsert after delete");
Check(list.DeletePlayerEx("丙"), "extended delete ignores delegater");
Check(!list.DeletePlayerEx("missing"), "missing extended delete");

list.Clear();
host.Ini.Reset();
host.Ini.WriteString("setup", "ignored", "x");
host.Ini.WriteInteger("setup", "count", 6);
Seed(1, "acc", "Hero", "Owner", 0, 100, true, "", "invalid");
Seed(2, "acc", "HERO", "Owner", 1, 200, false, ""); // duplicate name is ignored; first wins
Seed(3, "acc", "NoDelegate", "", 0, 10, false, "");
Seed(4, "acc", "BadMoney", "Owner", 5, 10, false, "");
Seed(5, "acc", "BadPrice", "Owner", 4, 0, false, "");
Seed(6, "acc", "BoundUser", "Owner", 4, 55, true, "Buyer");
list.LoadConfig();
Check(list.Count == 2, "load validates rows and skips duplicates");
Check(list[0].Player == "BoundUser" && list[1].Player == "Hero", "loaded entries stay sorted");
Check(!list[1].SetUser && list[1].SetUserName == "", "empty designated user clears SetUser");
Check(list[1].SellTime == SellPlayerList.DelphiDateTimeZero, "invalid INI date defaults to Delphi TDateTime zero");

host.Ini.Values[("9", "stale")] = "preserve";
list.SaveConfig();
Check(host.Ini.GetInteger("setup", "count") == 2, "saved count");
Check(host.Ini.ReadString("1", "Player", "") == "BoundUser" && host.Ini.ReadString("2", "Player", "") == "Hero", "one-based sections and field names");
Check(host.Ini.ReadString("9", "stale", "") == "preserve", "save does not clear trailing sections");

host.Ini.ThrowOnWrite = true;
list.SaveConfig(); // Delphi catches persistence errors.
host.Ini.ThrowOnWrite = false;

host.MultiThreadRun = true;
host.Pending.Clear();
host.StateChanges.Clear();
host.NextTick = 123;
host.AutoLoadStarted = true;
list.AutoLoadSellPlayer();
Check(host.StateChanges.SequenceEqual([false, true]), "autosell loading clears then restores running flag");
Check(host.AutoLoadStarted, "autosell worker enabled after enqueue");
Check(host.LockCalls == 1 && host.UnlockCalls == 1 && host.LockTimeout == 2, "conditional write lock and timeout");
Check(host.Pending.Count == 2, "autosell entries appended to existing worker queue");
Check(host.Pending[0] == new SellPlayerOfflineLoadRequest("acc", "BoundUser", false, 123, null), "offline login fields");
Check(host.Pending[1].StartLoginTick == 124, "tick sampled per queued player");
Check(host.AutoLoadStarted && host.Messages.Single() == "正在登录出售角色...", "worker flag and output message");

host.MultiThreadRun = false;
host.Pending.Clear();
list.AutoLoadSellPlayer();
Check(host.LockCalls == 1 && host.UnlockCalls == 1, "single-thread mode skips the lock");

host.Ini.Reset();
host.Ini.WriteInteger("setup", "count", SellPlayerList.MaxPersistedEntries + 1);
host.Ini.ResetReadTracking();
host.Logs.Clear();
list.LoadConfig();
Check(list.Count == 0, "oversized load ignores missing rows");
Check(host.Ini.ReadCallCount == 1 + SellPlayerList.MaxPersistedEntries * 8,
    "oversized load reads exactly the capped number of rows");
Check(host.Ini.MaximumReadSection == SellPlayerList.MaxPersistedEntries,
    "oversized load stops at the 100,000th section");
Check(host.Logs.Single().Contains("100000", StringComparison.Ordinal),
    "oversized load logs the persisted-entry cap");

Console.WriteLine("SellPlayer compatibility checks passed.");

void Seed(int index, string account, string player, string delegater, int moneyType, int price, bool setUser, string setUserName, string? dateText = null)
{
    string section = index.ToString(CultureInfo.InvariantCulture);
    host.Ini.WriteString(section, "Account", account);
    host.Ini.WriteString(section, "Player", player);
    host.Ini.WriteString(section, "Delegater", delegater);
    host.Ini.WriteInteger(section, "MoneyType", moneyType);
    host.Ini.WriteInteger(section, "SellPrices", price);
    if (dateText is null) host.Ini.WriteFixedDateTime(section, "SellTime", new DateTime(2020, 1, index));
    else host.Ini.WriteString(section, "SellTime", dateText);
    host.Ini.WriteBoolean(section, "SetUser", setUser);
    host.Ini.WriteString(section, "SetUserName", setUserName);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class FakeHost : ISellPlayerHost, ISellPlayerDiagnosticHost
{
    public string EnvironmentDirectory => "env\\";
    public bool MultiThreadRun { get; set; }
    public int PendingAutoLoadSellPlayerCount => Pending.Count;
    public bool AutoLoadStarted { get; set; }
    public List<bool> StateChanges { get; } = [];
    public uint NextTick { get; set; }
    public int LockCalls { get; private set; }
    public int UnlockCalls { get; private set; }
    public int LockTimeout { get; private set; }
    public List<string> Messages { get; } = [];
    public List<string> Logs { get; } = [];
    public List<SellPlayerOfflineLoadRequest> Pending { get; } = [];
    public MemoryIni Ini { get; } = new();

    public bool FileExists(string path) => true;
    public ISellPlayerIni OpenIni(string path) => Ini;
    public int ComparePlayerNames(string left, string right) => CultureInfo.InvariantCulture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase);
    public uint GetTickCount32() => NextTick++;
    public void SetStartAutoLoadSellPlayer(bool value) { AutoLoadStarted = value; StateChanges.Add(value); }
    public void LockAutoLoadSellPlayerWrite(int timeoutMilliseconds) { LockCalls++; LockTimeout = timeoutMilliseconds; }
    public void UnlockAutoLoadSellPlayerWrite() => UnlockCalls++;
    public void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request) => Pending.Add(request);
    public void MainOutMessage(string message) => Messages.Add(message);
    public void Log(string message) => Logs.Add(message);
}

sealed class MemoryIni : ISellPlayerIni
{
    public Dictionary<(string Section, string Key), string> Values { get; } = new();
    public int WriteIntegerCalls { get; private set; }
    public bool ThrowOnWrite { get; set; }
    public int ReadCallCount { get; private set; }
    public int MaximumReadSection { get; private set; }
    public void Reset() { Values.Clear(); WriteIntegerCalls = 0; ThrowOnWrite = false; }
    public void ResetReadTracking() { ReadCallCount = 0; MaximumReadSection = 0; }
    public int ReadInteger(string section, string key, int defaultValue)
    {
        TrackRead(section);
        return Values.TryGetValue((section.ToLowerInvariant(), key.ToLowerInvariant()), out string? value) && int.TryParse(value, out int parsed) ? parsed : defaultValue;
    }
    public string ReadString(string section, string key, string defaultValue)
    {
        TrackRead(section);
        return Values.TryGetValue((section.ToLowerInvariant(), key.ToLowerInvariant()), out string? value) ? value : defaultValue;
    }
    public DateTime ReadFixedDateTime(string section, string key, DateTime defaultValue) =>
        DateTime.TryParse(ReadString(section, key, ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ? parsed : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) =>
        bool.TryParse(ReadString(section, key, ""), out bool parsed) ? parsed : defaultValue;
    public void WriteInteger(string section, string key, int value) { MaybeThrow(); WriteIntegerCalls++; Values[(section.ToLowerInvariant(), key.ToLowerInvariant())] = value.ToString(CultureInfo.InvariantCulture); }
    public void WriteString(string section, string key, string value) { MaybeThrow(); Values[(section.ToLowerInvariant(), key.ToLowerInvariant())] = value; }
    public void WriteFixedDateTime(string section, string key, DateTime value) { MaybeThrow(); Values[(section.ToLowerInvariant(), key.ToLowerInvariant())] = value.ToString("O", CultureInfo.InvariantCulture); }
    public void WriteBoolean(string section, string key, bool value) { MaybeThrow(); Values[(section.ToLowerInvariant(), key.ToLowerInvariant())] = value.ToString(); }
    public void Dispose() { }
    private void MaybeThrow() { if (ThrowOnWrite) throw new IOException("test write failure"); }
    public int GetInteger(string section, string key) => ReadInteger(section, key, int.MinValue);
    private void TrackRead(string section)
    {
        ReadCallCount++;
        if (int.TryParse(section, NumberStyles.None, CultureInfo.InvariantCulture, out int index))
            MaximumReadSection = Math.Max(MaximumReadSection, index);
    }
}
