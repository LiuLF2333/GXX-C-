using System.Globalization;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

var oldCulture = CultureInfo.CurrentCulture;
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
try
{
    var rows = ItemDropLogParser.ParseLines(new[]
    {
        "2024-02-01 10:20:30 ownerA monsterA mapA 12 -4",
        " 2024-02-02\t11:21:31\townerB\tmonsterB\tmapB\t$10\tbad ",
        "2024-02-03 12:22:32 ownerC MONSTERC mapC 2147483648 3"
    }, "monsterB");
    Check(rows.Count == 1, "Delphi source compares the requested map filter against the monster token");
    Check(rows[0].ItemOwner == "ownerB" && rows[0].DropMonName == "monsterB" && rows[0].MapName == "mapB", "seven-field mapping");
    Check(rows[0].X == 16 && rows[0].Y == 0, "StrToIntDef decimal/$hex and invalid default");
    Check(rows[0].ToCells().SequenceEqual(new[] { "2024/02/02 11:21:31", "ownerB", "monsterB", "mapB", "16, 0" }), "five virtual-tree text columns");

    var asciiTrim = ItemDropLogParser.ParseLines(
        new[] { "2024-02-02 11:21:31 owner monster map \t$10\u001F 5" }, "*");
    Check(asciiTrim.Count == 1 && asciiTrim[0].X == 0,
        "production StrToIntDef parser rejects trailing control characters other than ordinary spaces");
    var unicodeSpace = ItemDropLogParser.ParseLines(
        new[] { "2024-02-02 11:21:31 owner monster map \u00A0$10\u2003 5" }, "*");
    Check(unicodeSpace.Count == 1 && unicodeSpace[0].X == 0,
        "production StrToIntDef parser preserves NBSP and em-space unlike Delphi Trim");

    var all = ItemDropLogParser.ParseLines(new[]
    {
        "2024-02-01 10:20:30 ownerA monsterA mapA 12 -4",
        "2024-02-02 11:21:31 ownerB monsterB mapB 13 5"
    }, "*");
    Check(all.Count == 2 && all[0].ItemOwner == "ownerB" && all[1].ItemOwner == "ownerA", "reverse file order");
    Check(ItemDropLogParser.ParseLines(new[] { "2024-02-01 10:20:30 owner monster map 1 2" }, "mOnStEr").Count == 1, "case-insensitive filter");
    Check(ItemDropLogParser.ParseDelphiIntegerDefault("2147483648") == 0 && ItemDropLogParser.ParseDelphiIntegerDefault("-2147483648") == int.MinValue, "integer overflow/default boundary");
    try
    {
        ItemDropLogParser.ParseLines(new[] { "not-a-date owner monster map 1 2" }, "*");
        throw new Exception("invalid Delphi date should propagate as load failure");
    }
    catch (FormatException) { }

    var host = new FakeHost { Exists = true, Lines = ["2024-02-02 11:21:31 ownerB monsterB mapB 16 0"] };
    using (var form = new ItemDropLogForm(host))
    {
        form.LoadItem("Rare Item", "*");
        Check(form.Text == "Rare Item 掉落日志" && form.Rows.Count == 1, "item caption and loading");
        Check(form.ClientSize == new System.Drawing.Size(525, 501), "DFM client size");
        Check(form.LogGrid.Columns.Count == 5 && form.LogGrid.Columns[0].HeaderText == "掉落时间", "DFM columns");
        Check(form.LogGrid.Rows.Count == 1 && form.LogGrid.Rows[0].Cells[4].Value?.ToString() == "16, 0", "grid row rendering");
        form.ShowKey(Keys.Escape);
        Check(form.DialogResult == DialogResult.Cancel, "Escape closes with mrCancel");
    }
    bool shown = ItemDropLogForm.ShowFrmItemDropLog(host, "Rare Item", "*");
    Check(shown && host.LastFileName == "C:\\drop\\Rare Item.txt", "verbatim directory concatenation and source True return");
    Console.WriteLine("ItemDropLog source behavior checks passed.");
}
finally { CultureInfo.CurrentCulture = oldCulture; }

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

sealed class FakeHost : IItemDropLogHost
{
    public string ItemDropLogDirectory => "C:\\drop\\";
    public Encoding LegacyEncoding => Encoding.UTF8;
    public bool Exists { get; set; }
    public IReadOnlyList<string> Lines { get; set; } = Array.Empty<string>();
    public string? LastFileName { get; private set; }
    public bool FileExists(string fileName) { LastFileName = fileName; return Exists; }
    public IReadOnlyList<string> ReadAllLines(string fileName, Encoding encoding) => Lines;
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
}

static class FormTestExtensions
{
    public static void ShowKey(this ItemDropLogForm form, Keys key)
    {
        var method = typeof(ItemDropLogForm).GetMethod("HandleFormKeyPress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        method.Invoke(form, new object?[] { form, new KeyPressEventArgs((char)key) });
    }
}
