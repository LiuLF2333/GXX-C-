using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

ApplicationConfiguration.Initialize();

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomItemProperty.dfm"));
string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomItemProperty.pas"));
Check(Regex.Matches(dfm, @"object chk\d{2}: TCheckBox").Count == 60,
    "the DFM declares sixty property checkboxes");
Check(Regex.Matches(pascal, @"\bchk\d{2}:\s*TCheckBox").Count == 60,
    "the Delphi unit declares sixty property checkboxes");
Check(Regex.Matches(dfm, @"Height = 17\s+Caption = '[^']+'", RegexOptions.Singleline).Count >= 60,
    "Delphi checkbox controls use the 17-pixel DFM height");

var host = new PropertyHost();
using var form = new uFrmCustomItemProperty(host);
var tabs = form.Controls.OfType<TabControl>().Single();
var bindTab = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "绑定属性显示");
var panel = bindTab.Controls.OfType<Panel>().Single(control => control.Dock == DockStyle.Fill);
var checks = panel.Controls.OfType<CheckBox>().OrderBy(control => (int)control.Tag!).ToArray();
var names = panel.Controls.OfType<TextBox>().OrderBy(control => (int)control.Tag!).ToArray();

Check(checks.Length == 60 && names.Length == 60, "the C# tab has all sixty paired controls");
Check(checks.Select(control => (int)control.Tag!).SequenceEqual(Enumerable.Range(1, 60)),
    "checkbox tags preserve Delphi one-based property indexes");
Check(names.Select(control => (int)control.Tag!).SequenceEqual(Enumerable.Range(1, 60)),
    "bind-name tags preserve Delphi one-based property indexes");
Check(checks.All(control => control.Size == new Size(116, 17)),
    "C# checkbox dimensions match the Delphi DFM");
Check(checks[0].Location == new Point(6, 6) && checks[19].Location == new Point(6, 462) &&
      checks[20].Location == new Point(314, 6) && checks[40].Location == new Point(622, 6) &&
      checks[59].Location == new Point(622, 462),
    "the sixty controls preserve all three Delphi column and row positions");
Check(names.All(control => control.Size == new Size(170, 20) && control.MaxLength == 80),
    $"bind-name edit bounds and maximum text length match the DFM (first size {names[0].Size}, max {names[0].MaxLength})");
Check(checks[0].Text == "01 AC属性显示：" && checks[1].Text == "02 MAC属性显示：" &&
      checks[6].Text == "07 MaxMP属性：" && checks[7].Text == "08 绑定无属性1：" &&
      checks[59].Text == "60 绑定无属性53：",
    "generated captions match the DFM's numbered property labels");
Check(!bindTab.Controls.OfType<Panel>().Single(control => control.Dock == DockStyle.Bottom)
          .Controls.OfType<Button>().Single().Enabled,
    "the property save button starts disabled after form initialization");

var textTab = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "Text变量");
var textEditor = textTab.Controls.OfType<RichTextBox>().Single();
Check(textEditor.Text == host.TextVariableListText, "the text-variable editor loads its initial host value");
Check(textTab.Controls.OfType<Panel>().Single(control => control.Dock == DockStyle.Bottom)
          .Controls.OfType<Label>().First().Text == "当前行：1",
    "the text tab initializes the line counter to one");

Console.WriteLine("Custom item-property DFM layout checks passed.");

sealed class PropertyHost : ICustomItemPropertyHost
{
    public bool IsStartReady => true;
    public bool GetPropertyCheck(int oneBasedIndex) => oneBasedIndex % 2 == 0;
    public void SetPropertyCheck(int oneBasedIndex, bool value) { }
    public string GetPropertyBindName(int oneBasedIndex) => $"property-{oneBasedIndex}";
    public void SetPropertyBindName(int oneBasedIndex, string value) { }
    public void WriteSetupBoolean(string key, bool value) { }
    public void WriteSetupString(string key, string value) { }
    public uint CustomPropertyConfigCrc => 0;
    public void RebuildCustomItemPropertyConfig() { }
    public void SendCustomItemPropertyConfig() { }
    public string TextVariableListText { get; set; } = "line one\nline two";
    public uint TextVariableListCrc => 0;
    public void SaveCustomItemPropertyTextVariableList() { }
    public void SendCustomItemPropertyTextVariableList() { }
}
