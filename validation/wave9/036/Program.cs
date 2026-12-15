using System.Globalization;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;
using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var names = new[] { "Alpha", "Ipek", "Beta" };
CompareInfo english = CultureInfo.GetCultureInfo("en-US").CompareInfo;
Check(Wave9_036_BatchAccountImportIndexPolicy.IndexOf(names, "ipek", english) == 1,
    "default TStringList lookup ignores case and returns the first matching index");
Check(!Wave9_036_BatchAccountImportIndexPolicy.ShouldSelectImportMatch(0),
    "source's IndexOf > 0 condition leaves a first-line match unchecked");
Check(Wave9_036_BatchAccountImportIndexPolicy.ShouldSelectImportMatch(1),
    "later matching lines are selected");
Check(Wave9_036_BatchAccountImportIndexPolicy.IndexOf(names, "missing", english) == -1,
    "missing names return -1");

CompareInfo turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
int localeMatch = Wave9_036_BatchAccountImportIndexPolicy.IndexOf(["Ipek"], "ıPEK", turkish);
Check(localeMatch == 0, "Delphi locale-aware TStringList comparison follows Turkish casing");
Check(!string.Equals("Ipek", "ıPEK", StringComparison.OrdinalIgnoreCase),
    "the current C# port's ordinal-ignore-case comparison differs on Turkish I");

CultureInfo originalCulture = CultureInfo.CurrentCulture;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
    var host = new FakeHost();
    using var form = new TFrmBatchEditAccountInfo(host);
    Application.DoEvents();

    int selected = form.ImportAccounts(["other", "ıPEK"]);
    Check(selected == 1 && form.EnabledNodes[0].Checked,
        "actual form import honors current Turkish locale for TStringList.IndexOf");
    Check(host.Messages.Last() == "已成功导入并选中1个帐户",
        "actual form reports its locale-aware selection count");

    selected = form.ImportAccounts(["Ipek", "other"]);
    Check(selected == 0 && !form.EnabledNodes[0].Checked,
        "actual form still observes Delphi's index-greater-than-zero selection condition");
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

Console.WriteLine("Wave9/036 batch account import comparison checks passed.");

sealed class FakeHost : IBatchEditAccountHost
{
    public List<string> Messages { get; } = new();
    public IReadOnlyList<BatchAccountRecord> GetAllAccounts() => [new("Ipek", 0)];
    public bool SetAccountsEnabled(IReadOnlyList<string> accountNames, bool enabled) => true;
    public IReadOnlyList<string> ReadAccountFile(string path) => Array.Empty<string>();
    public Encoding AccountNameEncoding => Encoding.GetEncoding(1254);
    public void ShowMessage(string message, IWin32Window owner) => Messages.Add(message);
}
