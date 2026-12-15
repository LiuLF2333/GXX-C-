using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

Application.EnableVisualStyles();
var host = new FakeHost();
using var form = new FrmFindUserIdForm(host);
Check(form.IdGrid.ColumnCount == 15, "fifteen source columns");
Check(form.IdGrid.Columns[0].HeaderText == "帐号" && form.IdGrid.Columns[14].HeaderText == "电子邮箱", "column captions");

form.edtFindAccount.Text = "  user  ";
form.SearchAccounts();
Check(host.FindQueries.SequenceEqual(new[] { "user" }), "search trims account prefix");
Check(form.IdGrid.Rows.Count == 2 && form.IdGrid.Rows[0].Cells[0].Value?.ToString() == "user01", "search appends all results");
Check(form.IdGrid.Rows[1].Cells[12].Value?.ToString() == "20250102" && form.IdGrid.Rows[1].Cells[13].Value?.ToString() == "20250608", "date columns use integer values");

form.edtFindAccount.Text = " exact ";
form.SearchExactAccount();
Check(host.ExactQueries.Last() == "exact" && form.IdGrid.Rows.Count == 1, "exact enter lookup clears and adds one row");
form.edtFindAccount.Text = "  ";
form.SearchAccounts();
Check(form.IdGrid.Rows.Count == 1 && host.FindQueries.Count == 1, "empty button search leaves current results");

form.edtFindAccount.Text = "\u00A0user\u00A0";
form.SearchAccounts();
Check(host.FindQueries.Last() == "\u00A0user\u00A0", "production prefix search retains NBSP edges like Delphi Trim");
form.edtFindAccount.Text = "\u2003exact\u2003";
form.SearchExactAccount();
Check(host.ExactQueries.Last() == "\u2003exact\u2003", "production exact search retains em-space edges like Delphi Trim");

form.IdGrid.CurrentCell = form.IdGrid.Rows[0].Cells[0];
host.EditResult = true;
host.UpdateResult = true;
form.EditSelectedAccount();
Check(host.EditModes.SequenceEqual(new[] { false }) && host.UpdateCalls == 1 && host.LogActions.Last() == "ch2", "edit selected account updates and logs");
form.IdGrid.CurrentCell = null;
form.IdGrid.ClearSelection();
form.EditSelectedAccount();
Check(host.EditModes.Count == 1, "edit without selected row does nothing");

host.EditResult = true;
host.NextEditedAccountName = "abc";
int addedBefore = host.AddCalls;
form.AddAccount();
Check(host.AddCalls == addedBefore, "short new account is rejected at source minimum");
host.NextEditedAccountName = "valid1";
host.ExistingAccounts.Add("valid1");
form.AddAccount();
Check(host.ShowMessages.Last() == "帐号名重复" && host.AddCalls == addedBefore, "duplicate account reports and skips add");
host.ExistingAccounts.Clear();
form.AddAccount();
Check(host.AddCalls == addedBefore + 1 && host.SuccessMessages.Last() == "创建帐号成功: valid1", "new account is added and reported");
Check(host.EditModes.Skip(1).SequenceEqual(new[] { true, true, true }), "new account opens editor in creation mode");

form.OpenServerAddressSetup();
Check(host.LoadServerAddressCalls == 1, "server address button delegates to host");
Console.WriteLine("FrmFindId compatibility checks passed.");

static void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException("Failed: " + name);
}

sealed class FakeHost : IFrmFindIdHost
{
    public int MinimumAccountLength => 4;
    public List<string> FindQueries { get; } = new();
    public List<string> ExactQueries { get; } = new();
    public List<bool> EditModes { get; } = new();
    public List<string> LogActions { get; } = new();
    public List<string> ShowMessages { get; } = new();
    public List<string> SuccessMessages { get; } = new();
    public HashSet<string> ExistingAccounts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool EditResult { get; set; }
    public bool UpdateResult { get; set; }
    public string NextEditedAccountName { get; set; } = string.Empty;
    public int UpdateCalls { get; private set; }
    public int AddCalls { get; private set; }
    public int LoadServerAddressCalls { get; private set; }

    public IReadOnlyList<FindAccountInfo> FindAccount(string accountPrefix)
    {
        FindQueries.Add(accountPrefix);
        return new[] { Info("user01", 20250101, 20250607), Info("user02", 20250102, 20250608) };
    }

    public bool GetAccount(string accountName, out FindAccountInfo accountInfo)
    {
        ExactQueries.Add(accountName);
        accountInfo = Info(accountName, 20250101, 20250607);
        return !string.IsNullOrEmpty(accountName);
    }

    public bool EditAccount(bool isNew, FindAccountInfo accountInfo)
    {
        EditModes.Add(isNew);
        if (!EditResult) return false;
        if (isNew) accountInfo.AccountName = NextEditedAccountName;
        return true;
    }

    public bool UpdateAllAccount(FindAccountInfo accountInfo)
    {
        UpdateCalls++;
        return UpdateResult;
    }

    public bool CheckAccountExists(string accountName) => ExistingAccounts.Contains(accountName);

    public bool AddAccount(FindAccountInfo accountInfo)
    {
        AddCalls++;
        ExistingAccounts.Add(accountInfo.AccountName);
        return true;
    }

    public void LoadServerAddress() => LoadServerAddressCalls++;
    public void WriteLogMessage(string action, FindAccountInfo accountInfo) => LogActions.Add(action);
    public void MainOutMessage(string message) => SuccessMessages.Add(message);
    public void ShowMessage(string message) => ShowMessages.Add(message);

    private static FindAccountInfo Info(string name, int create, int login) => new()
    {
        AccountName = name,
        Password = "pw-" + name,
        UserName = "Name " + name,
        IDCard = "ID" + name,
        BirthDay = "2000-01-01",
        Questions1 = "Q1",
        Answers1 = "A1",
        Questions2 = "Q2",
        Answers2 = "A2",
        Phone = "010",
        MobilePhone = "13900000000",
        Memo = "memo",
        CreateDate = create,
        LoginDate = login,
        Mail = name + "@example.test"
    };
}
