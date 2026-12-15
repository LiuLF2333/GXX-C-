using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(AddProcessBlacklistRules.Validate("game.exe", "0123456789abcdef0123456789ABCDEF", 0) is null, "valid MD5");
Check(AddProcessBlacklistRules.Validate("", "0123456789abcdef0123456789abcdef", 0) == "进程名不能为空", "empty name");
Check(AddProcessBlacklistRules.Validate("game.exe", "  ", 0) == "进程MD5不能为空", "empty MD5");
Check(AddProcessBlacklistRules.Validate("game.exe", "\u00A0", 0) == "进程MD5长度不对", "NBSP is retained by Delphi Trim");
Check(AddProcessBlacklistRules.Validate("game.exe", "\u2003", 0) == "进程MD5长度不对", "em-space is retained by Delphi Trim");
Check(AddProcessBlacklistRules.Validate("game.exe", "\u00A00123456789abcdef0123456789ABCDEF\u00A0", 0) == "进程MD5长度不对",
    "NBSP-padded MD5 is rejected without Unicode whitespace trimming");
Check(AddProcessBlacklistRules.Validate("game.exe", "\u20030123456789abcdef0123456789ABCDEF\u2003", 0) == "进程MD5长度不对",
    "em-space-padded MD5 is rejected without Unicode whitespace trimming");
Check(AddProcessBlacklistRules.Validate("game.exe", "0123", 0) == "进程MD5长度不对", "short MD5");
Check(AddProcessBlacklistRules.Validate("game.exe", "0123456789abcdef0123456789abcdefg", 0) == "进程MD5长度不对", "long MD5");
Check(AddProcessBlacklistRules.Validate("game.exe", "0123456789abcdef0123456789abcdeg", 0) == "进程MD5包含非法的字符串", "non-hex MD5");
Check(AddProcessBlacklistRules.Validate("game.exe", "0123456789abcdef0123456789abcdef", 80) == "已经达到最多数量，无法添加", "count cap");

var host = new Host();
string? error = AddProcessBlacklistRules.TryAdd(host, "game.exe", " 0123456789abcdef0123456789ABCDEF ", out AddedProcessBlacklistEntry? entry);
Check(error is null && entry?.ProcessName == "game.exe", "successful insert");
Check(host.LockCount == 1 && host.UnlockCount == 1, "lock balanced after insert");
Check(entry!.ProcessMD5 == "0123456789ABCDEF0123456789ABCDEF", "trimmed and uppercased MD5");

error = AddProcessBlacklistRules.TryAdd(host, "game.exe", entry.ProcessMD5, out AddedProcessBlacklistEntry? duplicate);
Check(error == "进程MD5已经存在于黑名单中" && duplicate is null, "duplicate rejected");
Check(host.LockCount == 2 && host.UnlockCount == 2, "lock balanced after duplicate");

Console.WriteLine("port_024 checks passed");

sealed class Host : IAddProcessBlacklistHost
{
    private readonly List<AddedProcessBlacklistEntry> _entries = new();
    public int Count => _entries.Count;
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public void LockBlacklist() => LockCount++;
    public AddedProcessBlacklistEntry? Add(string processName, string md5)
    {
        if (_entries.Any(e => string.Equals(e.ProcessMD5, md5, StringComparison.OrdinalIgnoreCase))) return null;
        var entry = new AddedProcessBlacklistEntry(processName, md5);
        _entries.Add(entry);
        return entry;
    }
    public void UnlockBlacklist() => UnlockCount++;
    public void ShowInformation(string message, string title) { }
}
