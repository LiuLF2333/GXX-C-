using System.Text;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

var host = new MemoryHost();
var lists = new MirConfigBossLists(host, new UTF8Encoding(false));

Check(lists.AddBoss("  世界Boss  ") == MirConfigListEditResult.Changed, "trimmed boss add");
Check(lists.Bosses.SequenceEqual(new[] { "世界Boss" }), "boss list value");
Check(host.BossGlobal == "世界Boss\r\n", "boss global sync");
Check(host.Files.Keys.Single().Contains("Test.Server.玩家{.Boss.set", StringComparison.Ordinal), "sanitized user file path");
Check(lists.AddBoss("世界boss") == MirConfigListEditResult.DuplicateName, "case-insensitive duplicate");
Check(host.Messages.Count == 1, "duplicate message");
Check(lists.AddBoss("  ") == MirConfigListEditResult.EmptyName, "empty name");
Check(lists.SelectBoss(0) == MirConfigListEditResult.Changed && lists.BossModifyEnabled, "selection enables actions");
Check(lists.ModifySelectedBoss(" 世界BOSS ") == MirConfigListEditResult.Changed, "editing same row case-insensitively");
Check(lists.Bosses.Single() == "世界BOSS", "modify trimmed row");

var bossPath = host.Files.Keys.Single();
host.Files[bossPath] = "Alpha\r\nBeta\r\n";
lists.LoadBosses();
Check(lists.Bosses.SequenceEqual(new[] { "Alpha", "Beta" }), "boss file roundtrip");
Check(lists.BossSelection == -1 && !lists.BossDeleteEnabled, "load resets selection");
host.Files[bossPath] = "";
lists.LoadBosses();
Check(lists.Bosses.SequenceEqual(new[] { "Default A", "Default B" }), "empty boss file falls back to defaults");

Check(lists.AddMonster("  Ogre ") == MirConfigListEditResult.Changed, "monster add");
Check(lists.AddMonster("ogre") == MirConfigListEditResult.DuplicateName, "monster duplicate");
Check(lists.SelectMonster(0) == MirConfigListEditResult.Changed, "monster selection");
Check(lists.ModifySelectedMonster("Troll") == MirConfigListEditResult.Changed, "monster edit");
Check(host.MonsterGlobal == "Troll\r\n", "monster global sync");
Check(lists.DeleteSelectedMonster() == MirConfigListEditResult.Changed, "monster delete");
Check(lists.Monsters.Count == 0 && host.MonsterGlobal == "", "empty monster persisted and synced");

lists.AddToBossList("live");
lists.AddToBossList("LIVE");
Check(lists.Bosses.Count(x => x.Equals("live", StringComparison.OrdinalIgnoreCase)) == 1, "runtime add avoids duplicates");
lists.AddOrRemoveBossList("LIVE");
Check(lists.Bosses.All(x => !x.Equals("live", StringComparison.OrdinalIgnoreCase)), "runtime toggle removes");
lists.AddOrRemoveBossList("new");
Check(lists.Bosses.Contains("new"), "runtime toggle adds");
lists.RemoveFromBossList("NEW");
Check(lists.Bosses.All(x => !x.Equals("new", StringComparison.OrdinalIgnoreCase)), "runtime remove");

Check(MirConfigBossLists.SafeFileNamePart("a/b\\c:d*e?f\"g<h>i|j") == "a{b}c;d@e!f~g(h)i-j", "file name character mapping");
Check(MirConfigBossLists.ToDelphiText(Array.Empty<string>()) == "", "empty Delphi text");
Check(MirConfigBossLists.ToDelphiText(new[] { "a", "b" }) == "a\r\nb\r\n", "Delphi CRLF text");

Console.WriteLine("MirConfig boss/monster list compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class MemoryHost : IMirConfigBossListHost
{
    public string RootPath => "/game";
    public string ServerName => "Test.Server";
    public string CurrentUserName => "玩家/";
    public string PluginUserName { get; set; } = "old";
    public IReadOnlyList<string> BuiltInBossNames => new[] { "Default A", "Default B" };
    public Dictionary<string, string> Files { get; } = new(StringComparer.Ordinal);
    public List<string> Messages { get; } = new();
    public string BossGlobal { get; private set; } = string.Empty;
    public string MonsterGlobal { get; private set; } = string.Empty;
    public bool FileExists(string path) => Files.ContainsKey(path);
    public string ReadText(string path, Encoding encoding) => Files[path];
    public void EnsureDirectory(string path) { }
    public void WriteText(string path, string text, Encoding encoding) => Files[path] = text;
    public void ShowMessage(string text) => Messages.Add(text);
    public void BossListChanged(string text) => BossGlobal = text;
    public void MonsterListChanged(string text) => MonsterGlobal = text;
}
