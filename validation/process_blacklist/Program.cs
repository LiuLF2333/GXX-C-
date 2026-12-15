using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Assert(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
}

var entries = new[]
{
    new ProcessBlacklistEntry("Alpha.EXE", "0123456789abcdef0123456789ABCDEF"),
    new ProcessBlacklistEntry("Beta.exe", "fedcba9876543210fedcba9876543210"),
    new ProcessBlacklistEntry("Gamma", "11111111111111111111111111111111")
};
Assert(ProcessBlacklistRules.FindMatch(entries, 0, "alpha") == 0, "case-insensitive process substring");
Assert(ProcessBlacklistRules.FindMatch(entries, 1, "FEDC", 0) == 1, "case-insensitive MD5 substring");
Assert(ProcessBlacklistRules.FindMatch(entries, 0, "beta", 2) == -1, "search start is honored without wrap");
Assert(ProcessBlacklistRules.FindMatch(entries, 0, "", 0) == 0, "empty text matches first row like Delphi Pos");
Assert(ProcessBlacklistRules.GetNextSearchStart(-1, 3) == 0, "next search with no selection starts at zero");
Assert(ProcessBlacklistRules.GetNextSearchStart(2, 3) == 0, "next search wraps after selected final row");
Assert(ProcessBlacklistRules.GetNextSearchStart(0, 3) == 1, "next search starts after current selection");
Assert(ProcessBlacklistRules.ValidateAdd("proc.exe", " 0123456789abcdef0123456789ABCDEF ", 79, 80) is null,
    "valid MD5 is trimmed");
Assert(ProcessBlacklistRules.ValidateAdd("", new string('a', 32), 0, 80) == "进程名不能为空", "empty name rejected");
Assert(ProcessBlacklistRules.ValidateAdd("p", new string('a', 31), 0, 80) == "进程MD5长度不对", "bad MD5 length rejected");
Assert(ProcessBlacklistRules.ValidateAdd("p", new string('g', 32), 0, 80) == "进程MD5包含非法的字符串", "non-hex rejected");
Assert(ProcessBlacklistRules.ValidateAdd("p", new string('a', 32), 80, 80) == "已经达到最多数量，无法添加", "max count enforced");
Assert(ProcessBlacklistRules.DelphiTrim("\u0000\u001fabc\u0020") == "abc", "SysUtils.Trim removes edge control code units through U+0020");
Assert(ProcessBlacklistRules.DelphiTrim("\u00a0abc\u00a0") == "\u00a0abc\u00a0", "SysUtils.Trim preserves NBSP");
Assert(ProcessBlacklistRules.ValidateAdd("p", "\u00a0" + new string('a', 32) + "\u00a0", 0, 80) == "进程MD5长度不对",
    "NBSP-wrapped MD5 remains invalid like Delphi instead of being Unicode-trimmed into a valid MD5");
Assert(ProcessBlacklistRules.ValidateAdd("p", "\u00a0", 0, 80) == "进程MD5长度不对",
    "NBSP-only MD5 is nonempty under Delphi Trim and fails length validation");

var blacklist = GateShare.ProcessBlacklist;
blacklist.Clear();
var host = new GateShareProcessBlacklistHost();
Assert(host.TryAddProcess("Test.EXE", "0123456789abcdef0123456789abcdef", out var added) && added is not null,
    "GateShare host inserts a process");
Assert(!host.TryAddProcess("Other.exe", "0123456789ABCDEF0123456789ABCDEF", out _),
    "GateShare host rejects duplicate MD5 case-insensitively");
Assert(host.DeleteProcess(added!), "GateShare host deletes the added record");
Assert(host.Snapshot().Count == 0, "GateShare host snapshot reflects deletion");
blacklist.Clear();

Console.WriteLine("Process blacklist search/add/delete smoke tests passed.");

/// <summary>Example adapter to the staged GateShare global. Persist/rebuild are no-ops here.</summary>
sealed class GateShareProcessBlacklistHost : IProcessBlacklistHost
{
    public int MaxCount => GateShare.ProcessBlacklist.MaxCount;
    public IReadOnlyList<ProcessBlacklistEntry> Snapshot() => GateShare.ProcessBlacklist.Snapshot()
        .Select(x => new ProcessBlacklistEntry(x.ProcessName, x.ProcessMD5)).ToArray();
    public bool TryAddProcess(string processName, string md5, out ProcessBlacklistEntry? added)
    {
        var result = GateShare.ProcessBlacklist.Add(processName, md5);
        added = result is { } item ? new ProcessBlacklistEntry(item.ProcessName, item.ProcessMD5) : null;
        return result is not null;
    }
    public bool DeleteProcess(ProcessBlacklistEntry entry)
    {
        var found = GateShare.ProcessBlacklist.Find(entry.ProcessMD5);
        if (found is not { } item || !string.Equals(item.ProcessName, entry.ProcessName, StringComparison.Ordinal)) return false;
        GateShare.ProcessBlacklist.Delete(item);
        return true;
    }
    public void SaveProcessBlacklist() { }
    public void RebuildProcessBlacklist() { }
}
