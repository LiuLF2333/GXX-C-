using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
host.WhiteModules.Add(new ClientModuleInfo { Md5 = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", FileName = "white.dll", IsRemote = true });
host.BlackModules.Add(new ClientModuleInfo { Md5 = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", FileName = "black.dll" });
host.CheckClientModules = true;
host.ClientMayAddModules = false;
host.AddToBlacklistMode = true;

using var form = new TftmClientModules(host);
form.Open();
Check(form.ClientSize.Width == 726 && form.ClientSize.Height == 435, "DFM dimensions");
Check(form.Text == "客户端模块白名单" && form.PageControl.SelectedIndex == 0, "DFM caption and initial page");
Check(form.CheckBoxGetCheckModule.Checked && !form.CheckBoxClientAddModule.Checked && form.RadioGroupModule.SelectedIndex == 1, "configuration load");
Check(form.ListViewClientModule.Items.Count == 1 && form.ListViewClientModule.Items[0].SubItems[2].Text == "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "white list display");
Check(form.ListViewClientBlackModule.Items.Count == 1 && form.ListViewClientBlackModule.Items[0].SubItems[2].Text == "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "black list display");

form.EditMD5.Text = " BAD ";
form.ButtonModuleAddClick();
Check(host.Errors.Last() == "请输入正确的MD5值！" && host.WhiteModules.Count == 1, "invalid MD5 validation");

form.RadioButtonWhiteModule.Checked = true;
form.EditMD5.Text = " BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB ";
form.EditFileName.Text = " new.dll ";
form.ButtonModuleAddClick();
Check(host.BlackModules.Count == 0 && host.WhiteModules.Count == 2, "moving opposite list entry by MD5");
ClientModuleInfo added = host.WhiteModules[1];
Check(added.Md5 == "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb" && added.FileName == "new.dll" && !added.IsRemote, "add creates local mode record");
Check(form.ButtonModuleSave.Enabled && form.ListViewClientModule.Items.Count == 2, "add refreshes and marks dirty");

form.EditMD5.Text = added.Md5;
form.ButtonModuleAddClick();
Check(host.Errors.Last() == "你输入的MD5值已经在白名单！" && host.WhiteModules.Count == 2, "duplicate rejection");

form.SelectModule(added, whiteList: true);
Check(ReferenceEquals(form.SelectedModule, added) && form.ButtonModuleDel.Enabled && form.EditFileName.Text == "new.dll" && form.RadioButtonWhiteModule.Checked, "selection populates editor");
form.ButtonModuleDelClick();
Check(host.WhiteModules.Count == 1 && form.ButtonModuleSave.Enabled && !form.ButtonModuleDel.Enabled, "delete selected identity");

form.ButtonModuleSaveClick();
Check(host.Saves.SequenceEqual(["white", "black"]) && !form.ButtonModuleSave.Enabled, "save order");
form.ButtonLoadClick();
Check(host.Loads.SequenceEqual(["white", "black"]) && !form.ButtonModuleSave.Enabled && form.SelectedModule is null, "reload order and reset state");

form.CheckBoxGetCheckModule.Checked = false;
form.CheckBoxGetCheckModuleClick();
form.CheckBoxClientAddModule.Checked = true;
form.CheckBoxClientAddModuleClick();
form.RadioGroupModule.SelectedIndex = 0;
Check(!host.CheckClientModules && host.ClientMayAddModules && !host.AddToBlacklistMode, "live config changes");
Check(host.Writes.Select(x => x.Key).SequenceEqual(["ClientCheckModule", "ClientAddModule", "AddModuleList"]), "config write keys in source order");
Check(host.SendCount == 2, "only module check/add toggles send updated list");

Console.WriteLine("ClientModules behavior checks passed.");

sealed class TestHost : IClientModulesHost
{
    public IList<ClientModuleInfo> WhiteModules { get; } = new List<ClientModuleInfo>();
    public IList<ClientModuleInfo> BlackModules { get; } = new List<ClientModuleInfo>();
    public bool CheckClientModules { get; set; }
    public bool ClientMayAddModules { get; set; }
    public bool AddToBlacklistMode { get; set; }
    public List<(string Section, string Key, bool Value)> Writes { get; } = new();
    public List<string> Errors { get; } = new();
    public List<string> Loads { get; } = new();
    public List<string> Saves { get; } = new();
    public int SendCount { get; private set; }
    public void WriteBool(string section, string key, bool value) => Writes.Add((section, key, value));
    public void SendClientModules() => SendCount++;
    public void LoadWhiteModules() => Loads.Add("white");
    public void LoadBlackModules() => Loads.Add("black");
    public void SaveWhiteModules() => Saves.Add("white");
    public void SaveBlackModules() => Saves.Add("black");
    public void ShowError(string message) => Errors.Add(message);
    public DialogResult ShowDialog(Form form) => DialogResult.OK;
}
