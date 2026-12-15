using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

ApplicationConfiguration.Initialize();

var databaseRows = new[]
{
    new MagicDatabaseRow(0, "普通", "无效"),
    new MagicDatabaseRow(1, "普通", "火球术"),
    new MagicDatabaseRow(1, "普通", "重复火球"),
    new MagicDatabaseRow(2, "英雄", "英雄技能"),
    new MagicDatabaseRow(3, "静之", "静之技能"),
    new MagicDatabaseRow(4, "怒之", "怒之技能"),
    new MagicDatabaseRow(5, "普通", "冰咆哮")
};
var existing = new[] { new MagicCooldownRow(1, "", 1500), new MagicCooldownRow(9, "", 600) };
IReadOnlyList<MagicCooldownRow> rows = MagicCooldownRules.BuildRows(databaseRows, existing);
Assert(rows.Count == 2, "filtered and deduplicated skills");
Assert(rows[0] == new MagicCooldownRow(1, "火球术", 1500), "preserved cooldown");
Assert(rows[1] == new MagicCooldownRow(5, "冰咆哮", 0), "default cooldown");
Assert(MagicCooldownRules.FindFirst(rows, "球") == 0, "case-sensitive first search");
Assert(MagicCooldownRules.FindFirst(rows, "不存在") == -1, "missing first search");
Assert(MagicCooldownRules.FindNext(rows, "冰", 0) == 1, "next starts after focused row");
Assert(MagicCooldownRules.FindNext(rows, "火", 0) == -1, "next does not wrap");
Assert(MagicCooldownRules.FindNext(rows, "火", -1) == 0, "next starts at first if nothing focused");
Assert(MagicCooldownRules.ForSave(rows).Select(row => row.MagicId).SequenceEqual(new ushort[] { 1, 5 }), "stable sorted save order");

var host = new TestHost();
var ctor = typeof(TFrmMagicCD).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance,
    binder: null, new[] { typeof(IMagicCooldownHost), typeof(MagicCooldownSettings), typeof(IReadOnlyList<MagicCooldownRow>) }, modifiers: null);
Assert(ctor is not null, "form constructor is available for host wiring");
using var form = (Form)ctor!.Invoke(new object[] { host, MagicCooldownSettings.Default, rows });
Assert(form.Text == "技能CD设置" && form.ClientSize.Width == 369 && form.ClientSize.Height == 429, "DFM dialog metrics");
var grid = form.Controls.OfType<DataGridView>().Single();
Assert(grid.Columns.Count == 3 && grid.Rows.Count == 2, "three-column cooldown grid");
Assert(grid.Columns[2].HeaderText == "冷确时间 [毫秒]" && grid.Columns[0].ReadOnly && grid.Columns[1].ReadOnly && !grid.Columns[2].ReadOnly, "only cooldown column editable");
Assert(form.AcceptButton is Button { Text: "确定" }, "confirm button is default action");

Console.WriteLine("uFrmMagicCD rule and form checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class TestHost : IMagicCooldownHost
{
    public string ExecutablePath => @"C:\Game\RunGate\RunGate.exe";
    public bool FileExists(string path) => true;
    public MagicCooldownSettings ReadSettings() => MagicCooldownSettings.Default;
    public IReadOnlyList<MagicDatabaseRow> ReadMagicDatabase(string path) => Array.Empty<MagicDatabaseRow>();
    public IReadOnlyList<MagicCooldownRow> ReadCooldowns() => Array.Empty<MagicCooldownRow>();
    public void SaveSettings(MagicCooldownSettings settings) { }
    public void ReplaceCooldowns(IReadOnlyList<MagicCooldownRow> cooldowns) { }
    public string? ChooseMagicDatabase(string initialFileName, string title, string filter) => null;
    public void ShowInformation(string message, string title) { }
}
