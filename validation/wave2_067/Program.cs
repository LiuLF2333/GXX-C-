using GameOfGeeM2.CSharp.LoginSrv;
using System.Text;
using System.Windows.Forms;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Application.SetHighDpiMode(HighDpiMode.SystemAware);
var host = new FakeHost();
using var form = new TFrmBatchEditAccountInfo(host);
form.Show();
Application.DoEvents();
Check(form.Text == "批量禁用帐户", "DFM form caption");
Check(form.EnabledNodes.Select(x => x.AccountName).SequenceEqual(new[] { "Alpha", "李雷", "CaseKeep", "12345678901234" }), "enabled list membership and shortstring truncation");
Check(form.DisabledNodes.Select(x => x.AccountName).SequenceEqual(new[] { "Disabled" }), "disabled list membership");
Check(form.EnabledAccountList.Items.Count == 4 && form.DisabledAccountList.Items.Count == 1, $"initial lists populated ({form.EnabledAccountList.Items.Count}/{form.DisabledAccountList.Items.Count})");

form.FilterEnabledAccounts("ha");
Check(form.EnabledAccountList.Items.Count == 1 && ((BatchAccountNode)form.EnabledAccountList.Items[0]).AccountName == "Alpha", "enabled filter uses case-sensitive substring");
form.FilterEnabledAccounts("HA");
Check(form.EnabledAccountList.Items.Count == 0, "filter preserves Pos case behavior");
form.FilterEnabledAccounts("");

form.ImportAccounts(new[] { "Alpha", "李雷", "Disabled" });
Check(!form.EnabledNodes[0].Checked && form.EnabledNodes[1].Checked && !form.EnabledNodes[2].Checked, "import retains source IndexOf > 0 first-line quirk");
Check(host.Messages.Last() == "已成功导入并选中1个帐户", "import count message");
Check(form.EnabledNodes.All(x => x.Visible), "import resets every enabled node to visible");

form.EnabledNodes[0].Checked = true;
host.DatabaseSuccess = false;
Check(!form.DisableCheckedAccounts() && form.EnabledNodes.Count == 4 && form.DisabledNodes.Count == 1, "DB failure leaves both trees unchanged");
host.DatabaseSuccess = true;
Check(form.DisableCheckedAccounts(), "disable checked operation succeeds");
Check(host.Updates.Last().Enabled == false && host.Updates.Last().Names.SequenceEqual(new[] { "Alpha", "李雷" }), $"disable DB receives checked nodes in source order ({string.Join(",", host.Updates.Last().Names)})");
Check(form.EnabledNodes.Select(x => x.AccountName).SequenceEqual(new[] { "CaseKeep", "12345678901234" }), "disabled accounts removed from enabled tree");
Check(form.DisabledNodes.Select(x => x.AccountName).SequenceEqual(new[] { "Disabled", "Alpha", "李雷" }), "newly disabled nodes appended in source order");
Check(form.DisabledNodes.All(x => !x.Checked && x.Visible), "moved nodes reset check and visibility");
Check(host.Messages.Last() == "已成功禁用2个帐户", "disable success message count");

form.DisabledNodes[0].Checked = true;
Check(form.EnableCheckedAccounts(), "enable checked operation succeeds");
Check(host.Updates.Last().Enabled == true && host.Updates.Last().Names.SequenceEqual(new[] { "Disabled" }), "enable DB receives names before list moves");
Check(form.EnabledNodes.Last().AccountName == "Disabled" && form.DisabledNodes.Count == 2, "enabled account appended to enabled list");
Check(host.Messages.Last() == "已成功解禁1个帐户", "enable message");

Console.WriteLine("Batch edit account behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

sealed class FakeHost : IBatchEditAccountHost
{
    public bool DatabaseSuccess { get; set; } = true;
    public List<string> Messages { get; } = new();
    public List<(string[] Names, bool Enabled)> Updates { get; } = new();
    public Encoding AccountNameEncoding => Encoding.GetEncoding(936);
    public IReadOnlyList<BatchAccountRecord> GetAllAccounts() => new[]
    {
        new BatchAccountRecord("Alpha", 0),
        new BatchAccountRecord("李雷", 0),
        new BatchAccountRecord("Disabled", 1),
        new BatchAccountRecord("CaseKeep", 0),
        new BatchAccountRecord("123456789012345", 0)
    };
    public bool SetAccountsEnabled(IReadOnlyList<string> accountNames, bool enabled)
    {
        Updates.Add((accountNames.ToArray(), enabled));
        return DatabaseSuccess;
    }
    public IReadOnlyList<string> ReadAccountFile(string path) => Array.Empty<string>();
    public void ShowMessage(string message, IWin32Window owner) => Messages.Add(message);
}
