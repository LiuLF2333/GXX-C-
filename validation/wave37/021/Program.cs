using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string baseDir = AppContext.BaseDirectory;
string pas = File.ReadAllText(Path.Combine(baseDir, "ClientModules.pas"));
string dfm = File.ReadAllText(Path.Combine(baseDir, "ClientModules.dfm"));
Check(pas.Contains("sMD5 := LowerCase(Trim(EditMD5.Text))", StringComparison.Ordinal) &&
      pas.Contains("sFileName := Trim(EditFileName.Text)", StringComparison.Ordinal) &&
      pas.Contains("LoadClientModules();", StringComparison.Ordinal) &&
      pas.Contains("SaveClientBlackModules();", StringComparison.Ordinal),
    "Delphi add normalization and list persistence anchors are present");
Check(dfm.Contains("ClientWidth = 726", StringComparison.Ordinal) &&
      dfm.Contains("ClientHeight = 435", StringComparison.Ordinal) &&
      dfm.Contains("Height = 91", StringComparison.Ordinal) &&
      dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal) &&
      dfm.Contains("GridLines = True", StringComparison.Ordinal) &&
      dfm.Contains("ReadOnly = True", StringComparison.Ordinal) &&
      dfm.Contains("RowSelect = True", StringComparison.Ordinal),
    "DFM form and list presentation anchors are present");

var host = new FakeHost
{
    CheckClientModules = true,
    ClientMayAddModules = false,
    AddToBlacklistMode = true
};
var whiteA = new ClientModuleInfo { Md5 = "a", FileName = "a.dll", IsRemote = true };
var whiteB = new ClientModuleInfo { Md5 = "b", FileName = "b.dll" };
string moveMd5 = new string('d', 32);
var blackA = new ClientModuleInfo { Md5 = moveMd5, FileName = "old.dll" };
host.WhiteModules.Add(whiteA);
host.WhiteModules.Add(whiteB);
host.BlackModules.Add(blackA);

using var form = new TftmClientModules(host);
Check(form.ClientSize == new Size(726, 435) && form.Font.Name.Equals("Tahoma", StringComparison.OrdinalIgnoreCase),
    "form dimensions and font match the DFM");
Check(form.PageControl.TabPages.Cast<TabPage>().Select(tab => tab.Text).SequenceEqual(new[] { "白名单", "黑名单" }),
    "tabs retain their order and captions");
Check(form.ListViewClientModule.View == View.Details && form.ListViewClientModule.GridLines &&
      form.ListViewClientModule.FullRowSelect && form.ListViewClientModule.HideSelection &&
      !form.ListViewClientModule.MultiSelect && form.ListViewClientModule.Columns.Count == 4,
    "module list uses the four-column report presentation");
form.Open();
Check(form.IsOpened && host.ModalCalls == 1 && form.PageControl.SelectedIndex == 0 &&
      form.CheckBoxGetCheckModule.Checked && !form.CheckBoxClientAddModule.Checked &&
      form.RadioGroupModule.SelectedIndex == 1,
    "Open projects host values, resets UI state and restores the first tab");
Check(form.ListViewClientModule.Items.Count == 2 && form.ListViewClientBlackModule.Items.Count == 1 &&
      form.ListViewClientModule.Items[0].SubItems[1].Text == "远程添加" &&
      form.ListViewClientModule.Items[1].SubItems[1].Text == "本地添加",
    "list rows preserve indexes and local/remote labels");

form.SelectModule(whiteB, whiteList: true);
Check(form.ButtonModuleDel.Enabled && form.EditMD5.Text == "b" && form.EditFileName.Text == "b.dll",
    "list selection copies the selected identity and fields");
form.ButtonModuleDelClick();
Check(host.WhiteModules.Count == 1 && ReferenceEquals(host.WhiteModules[0], whiteA) &&
      form.ButtonModuleSave.Enabled && !form.ButtonModuleDel.Enabled,
    "delete removes by object identity, refreshes, and marks save pending");

form.RadioButtonWhiteModule.Checked = true;
form.EditMD5.Text = "  " + moveMd5.ToUpperInvariant() + " \t";
form.EditFileName.Text = "  new.dll  ";
form.ButtonModuleAddClick();
Check(host.WhiteModules.Count == 2 && host.BlackModules.Count == 0 &&
      host.WhiteModules[^1].Md5 == moveMd5 && host.WhiteModules[^1].FileName == "new.dll" &&
      !host.WhiteModules[^1].IsRemote && form.ButtonModuleSave.Enabled,
    "white-list add normalizes input, removes opposite duplicates and records a local item");
int beforeDuplicate = host.WhiteModules.Count;
form.ButtonModuleAddClick();
Check(host.WhiteModules.Count == beforeDuplicate && host.Errors.Count == 1 &&
      host.Errors[0] == "你输入的MD5值已经在白名单！",
    "same-list duplicate is rejected with the source message");

form.RadioButtonBlackModule.Checked = true;
form.EditMD5.Text = "CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC";
form.EditFileName.Text = "black.dll";
form.ButtonModuleAddClick();
Check(host.BlackModules.Single().Md5 == new string('c', 32), "black-list insertion follows the selected radio button");
form.ButtonModuleSaveClick();
Check(host.SaveWhiteCount == 1 && host.SaveBlackCount == 1 && !form.ButtonModuleSave.Enabled,
    "save writes both lists then clears the dirty-button state");

form.ButtonLoadClick();
Check(host.LoadWhiteCount == 1 && host.LoadBlackCount == 1 && !form.ButtonModuleSave.Enabled &&
      !form.ButtonModuleDel.Enabled && form.SelectedModule is null,
    "reload invokes both source loaders and resets selection/save state");
form.CheckBoxGetCheckModule.Checked = false;
form.CheckBoxGetCheckModuleClick();
form.CheckBoxClientAddModule.Checked = true;
form.CheckBoxClientAddModuleClick();
form.RadioGroupModule.SelectedIndex = 0;
Check(host.CheckWrites.SequenceEqual(new[] { ("Setup", "ClientCheckModule", false),
          ("Setup", "ClientAddModule", true), ("Setup", "AddModuleList", false) }) && host.SendCount == 2,
    "open-state setting changes persist source keys and only checkboxes dispatch module refresh");

Console.WriteLine("Wave 37 / 021 ClientModules parity checks passed.");

sealed class FakeHost : IClientModulesHost
{
    public IList<ClientModuleInfo> WhiteModules { get; } = new List<ClientModuleInfo>();
    public IList<ClientModuleInfo> BlackModules { get; } = new List<ClientModuleInfo>();
    public bool CheckClientModules { get; set; }
    public bool ClientMayAddModules { get; set; }
    public bool AddToBlacklistMode { get; set; }
    public List<(string Section, string Key, bool Value)> CheckWrites { get; } = new();
    public List<string> Errors { get; } = new();
    public int ModalCalls { get; private set; }
    public int SaveWhiteCount { get; private set; }
    public int SaveBlackCount { get; private set; }
    public int LoadWhiteCount { get; private set; }
    public int LoadBlackCount { get; private set; }
    public int SendCount { get; private set; }
    public void WriteBool(string section, string key, bool value) => CheckWrites.Add((section, key, value));
    public void SendClientModules() => SendCount++;
    public void LoadWhiteModules() => LoadWhiteCount++;
    public void LoadBlackModules() => LoadBlackCount++;
    public void SaveWhiteModules() => SaveWhiteCount++;
    public void SaveBlackModules() => SaveBlackCount++;
    public void ShowError(string message) => Errors.Add(message);
    public DialogResult ShowDialog(Form form) { ModalCalls++; return DialogResult.OK; }
}
