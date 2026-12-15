using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

static void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
}

Check(Wave9_033_ClientModulesTextPolicy.TrimDelphi(" \t\r\n\0x\0\n ") == "x",
    "Delphi removes edge code units through U+0020");
Check(Wave9_033_ClientModulesTextPolicy.TrimDelphi("\u00A0file.dll\u2003") == "\u00A0file.dll\u2003",
    "Delphi preserves NBSP and EM SPACE");

string edgeUnicodeMd5 = "\u00A0" + new string('A', 30) + "\u00A0";
var delphiInput = Wave9_033_ClientModulesTextPolicy.NormalizeAddInput(edgeUnicodeMd5, "\u00A0client.dll\u00A0");
Check(delphiInput.Md5.Length == 32 && delphiInput.Md5[0] == '\u00A0' && delphiInput.Md5[^1] == '\u00A0',
    "Delphi retains wider whitespace before the 32-character length check");
Check(delphiInput.FileName == "\u00A0client.dll\u00A0", "Delphi retains wider whitespace in file names");

string currentCSharpMd5 = edgeUnicodeMd5.Trim().ToLowerInvariant();
Check(currentCSharpMd5.Length == 30,
    "platform .Trim() removes NBSP and consequently rejects the same input");

var host = new TestHost();
using var form = new TftmClientModules(host);
form.EditMD5.Text = edgeUnicodeMd5;
form.EditFileName.Text = "\u00A0client.dll\u00A0";
form.ButtonModuleAddClick();
Check(host.WhiteModules.Count == 1,
    "production ClientModules handler accepts the MD5 when Delphi Trim preserves NBSP");
Check(host.WhiteModules[0].Md5 == delphiInput.Md5,
    "production ClientModules handler stores the Delphi-normalized MD5");
Check(host.WhiteModules[0].FileName == delphiInput.FileName,
    "production ClientModules handler stores the Delphi-normalized file name");
Check(host.Errors.Count == 0, "valid edge input does not raise the MD5 length error");

Console.WriteLine("Wave9/033 ClientModules trim checks passed.");

sealed class TestHost : IClientModulesHost
{
    public IList<ClientModuleInfo> WhiteModules { get; } = new List<ClientModuleInfo>();
    public IList<ClientModuleInfo> BlackModules { get; } = new List<ClientModuleInfo>();
    public List<string> Errors { get; } = new();
    public bool CheckClientModules { get; set; }
    public bool ClientMayAddModules { get; set; }
    public bool AddToBlacklistMode { get; set; }
    public void WriteBool(string section, string key, bool value) { }
    public void SendClientModules() { }
    public void LoadWhiteModules() { }
    public void LoadBlackModules() { }
    public void SaveWhiteModules() { }
    public void SaveBlackModules() { }
    public void ShowError(string message) => Errors.Add(message);
    public DialogResult ShowDialog(Form form) => DialogResult.OK;
}
