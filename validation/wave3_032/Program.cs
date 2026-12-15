using System.Text;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

var host = new AuditHost();
var lists = new MirConfigBossLists(host, new UTF8Encoding(false));

// The source loads BOSS data first, and only falls back to the built-in list when it is empty.
lists.LoadBosses();
Check(lists.Bosses.SequenceEqual(new[] { "默认首领", "默认末尾" }), "missing boss file uses defaults");
Check(host.BossGlobal == "默认首领\r\n默认末尾\r\n", "boss load publishes CRLF text");
Check(host.DirectoryCalls == 1 && host.Operations.First() == "dir", "configuration directory exists before disk access");
Check(host.Paths.Single().EndsWith("Config\\Srv.1.Hero{.Boss.set", StringComparison.Ordinal), "boss path uses sanitized current player");
Check(lists.BossSelection == -1 && !lists.BossModifyEnabled && !lists.BossDeleteEnabled, "boss load clears selection and actions");

// Unlike BOSS data, an absent/empty GJ-monster file has no fallback list.
lists.LoadMonsters();
Check(lists.Monsters.Count == 0 && host.MonsterGlobal == string.Empty, "missing monster file remains empty");
Check(lists.MonsterSelection == -1 && !lists.MonsterModifyEnabled && !lists.MonsterDeleteEnabled, "monster load clears selection and actions");
Check(host.Paths.Any(path => path.EndsWith("Srv.1.Hero{.GjMon.set", StringComparison.Ordinal)), "monster path uses source filename pattern");

var monsterPath = host.Paths.Last(path => path.EndsWith(".GjMon.set", StringComparison.Ordinal));
host.Files[monsterPath] = "\r\nAlpha\r\nBeta\r\n";
lists.LoadMonsters();
Check(lists.Monsters.SequenceEqual(new[] { string.Empty, "Alpha", "Beta" }), "leading empty and CRLF records preserved");
Check(host.MonsterGlobal == "\r\nAlpha\r\nBeta\r\n", "loaded monster text sync retains leading blank record");

// UI duplicate checks are case-insensitive, permit changing a row without treating itself as a duplicate,
// and reject empty edits before checking selection validity.
Check(lists.AddMonster(" alpha ") == MirConfigListEditResult.DuplicateName, "monster duplicate uses case-insensitive check");
Check(host.Messages.Last() == "怪物名已存在，添加失败", "duplicate add message");
Check(lists.SelectMonster(1) == MirConfigListEditResult.Changed, "select monster row");
Check(lists.ModifySelectedMonster(" ALPHA ") == MirConfigListEditResult.Changed, "same selected row may be case changed");
Check(lists.Monsters[1] == "ALPHA", "edit trims and replaces selected row");
Check(lists.SelectMonster(-1) == MirConfigListEditResult.NoSelection, "invalid selection clears selection");
Check(lists.ModifySelectedMonster(" ") == MirConfigListEditResult.EmptyName, "empty edit prompts before no-selection guard");
Check(lists.ModifySelectedMonster("unused") == MirConfigListEditResult.NoSelection, "unique edit with no selection is a no-op");
Check(lists.Monsters.SequenceEqual(new[] { string.Empty, "ALPHA", "Beta" }), "invalid edits do not mutate list");

// A delete that empties the only selected row leaves the old selection index and action state;
// the Delphi event does not reset ItemIndex/buttons in its save branch.
host.Files.Clear();
host.BuiltInBossNames = Array.Empty<string>();
lists.LoadBosses();
Check(lists.AddBoss("Only") == MirConfigListEditResult.Changed, "add one boss");
Check(lists.SelectBoss(0) == MirConfigListEditResult.Changed, "select the only boss");
Check(lists.DeleteSelectedBoss() == MirConfigListEditResult.Changed, "delete selected boss");
Check(lists.Bosses.Count == 0 && lists.BossSelection == 0, "delete preserves source selection index quirk");
Check(lists.BossModifyEnabled && lists.BossDeleteEnabled, "delete preserves source action enablement quirk");
Check(lists.DeleteSelectedBoss() == MirConfigListEditResult.NoSelection, "stale selection is bounded on next delete");

// Runtime callers use TStringList.IndexOf semantics (case-insensitive by default for TDxLines).
int writesBeforeToggle = host.WriteCalls;
lists.AddOrRemoveBossList("runtime");
Check(host.WriteCalls == writesBeforeToggle + 1, "runtime toggle always persists");
lists.AddToBossList("RUNTIME");
Check(lists.Bosses.Count(name => name.Equals("runtime", StringComparison.OrdinalIgnoreCase)) == 1, "runtime add avoids case-insensitive duplicate");
int writesBeforeMissingRemove = host.WriteCalls;
lists.RemoveFromBossList("absent");
Check(host.WriteCalls == writesBeforeMissingRemove, "runtime remove of missing name does not persist");
lists.RemoveFromBossList("Runtime");
Check(lists.Bosses.All(name => !name.Equals("runtime", StringComparison.OrdinalIgnoreCase)), "runtime remove is case-insensitive");

Check(MirConfigBossLists.ParseLines(string.Empty).Count == 0, "empty text has no records");
Check(MirConfigBossLists.ParseLines("A\r\n\r\n").SequenceEqual(new[] { "A", string.Empty }), "multiple terminal CRLF retains one blank record");
Check(MirConfigBossLists.ToDelphiText(new[] { "A", string.Empty }) == "A\r\n\r\n", "blank record serializes with Delphi CRLF text convention");
Check(MirConfigBossLists.SafeFileNamePart("/\\:*?\"<>|漢😀") == "{};@!~()-漢😀", "filename mapping preserves unrelated Unicode code units");

Console.WriteLine("MirConfigBossLists wave 3 source-audit checks passed.");

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Failed: {label}");
}

sealed class AuditHost : IMirConfigBossListHost
{
    public string RootPath => "C:\\Game";
    public string ServerName => "Srv.1";
    public string CurrentUserName { get; set; } = "Hero/";
    public string PluginUserName { get; set; } = "stale";
    public IReadOnlyList<string> BuiltInBossNames { get; set; } = new[] { "默认首领", "默认末尾" };
    public Dictionary<string, string> Files { get; } = new(StringComparer.Ordinal);
    public List<string> Paths { get; } = new();
    public List<string> Messages { get; } = new();
    public List<string> Operations { get; } = new();
    public int DirectoryCalls { get; private set; }
    public int WriteCalls { get; private set; }
    public bool DirectoryAtFirstWrite { get; private set; }
    public string? BossGlobal { get; private set; }
    public string? MonsterGlobal { get; private set; }

    public bool FileExists(string path) { Operations.Add("exists"); Paths.Add(path); return Files.ContainsKey(path); }
    public string ReadText(string path, Encoding encoding) { Operations.Add("read"); return Files[path]; }
    public void EnsureDirectory(string path) { DirectoryCalls++; Operations.Add("dir"); }
    public void WriteText(string path, string text, Encoding encoding)
    {
        WriteCalls++;
        Operations.Add("write");
        Paths.Add(path);
        DirectoryAtFirstWrite = DirectoryCalls > 0;
        Files[path] = text;
    }
    public void ShowMessage(string text) => Messages.Add(text);
    public void BossListChanged(string text) => BossGlobal = text;
    public void MonsterListChanged(string text) => MonsterGlobal = text;
}
