using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckAssignedDelphiSources();
        CheckEditUserInfo();
        CheckAccountView();
        CheckFindId();
        CheckGateSet();
        CheckGlobalSession();
        Console.WriteLine("Wave13 manifest task 038 checks passed.");
    }

    private static void CheckAssignedDelphiSources()
    {
        string[] sources = ["EditUserInfo", "FAccountView", "FrmFindId", "GateSet", "GrobalSession"];
        foreach (string name in sources)
            Require(File.Exists(Path.Combine(AppContext.BaseDirectory, name + ".pas")) &&
                    File.Exists(Path.Combine(AppContext.BaseDirectory, name + ".dfm")),
                $"Delphi source and DFM for {name} are present in the validator");

        string editor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditUserInfo.pas"));
        Contains(editor, "Length(Trim(edtAccountName.Text)) <= MIN_ACCOUNT_LEN", "Delphi account name boundary");
        Contains(editor, "AccountInfo.MobilePhone := Trim(edtMobilePhone.Text)", "Delphi mobile phone value is trimmed on accept");
        Contains(editor, "if g_AccountDB.UnLockAccount(edtAccountName.Text)", "Delphi unlock receives the raw edit text");

        string accountView = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FAccountView.pas"));
        Contains(accountView, "if Key <> #13 then exit", "account and IP lookups run on Enter");
        Contains(accountView, "EdFindID.Text = ListBox1.Items.Strings[i]", "account lookup uses exact text");
        Contains(accountView, "ListBox2.ItemIndex := i", "IP lookup retains the last exact match");

        string findId = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FrmFindId.pas"));
        Contains(findId, "sAccount := Trim(edtFindAccount.Text)", "FindId trims search input");
        Contains(findId, "g_AccountDB.FindAccount(sAccount, AccountList)", "FindId uses prefix search for the button");
        Contains(findId, "Length(AccountInfo.AccountName) >= MIN_ACCOUNT_LEN", "FindId applies its add-account lower boundary");

        string gateSet = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateSet.pas"));
        Contains(gateSet, "GetValidStr3(sGateAddr, sIPaddr, [':'])", "GateSet parses the first colon-delimited address");
        Contains(gateSet, "if nGateIdx >= 59 then break", "GateSet save skips route slot 59");
        Contains(gateSet, "SaveGateConfig()", "GateSet persists accepted route edits");

        string sessions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GrobalSession.pas"));
        Contains(sessions, "GridSession.Cells[5, I + 1] := BoolToCStr(ConnInfo.boPayCost)", "session list formats payment status through host BoolToCStr");
        Contains(sessions, "Config.SessionList.Lock", "session list refresh locks the shared list");

        byte[] editorDfm = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "EditUserInfo.dfm"));
        byte[] mobileLimit = [0x65, 0x64, 0x74, 0x4D, 0x6F, 0x62, 0x69, 0x6C, 0x65, 0x50, 0x68, 0x6F, 0x6E, 0x65,
            0x04, 0x4C, 0x65, 0x66, 0x74, 0x02, 0x4E, 0x03, 0x54, 0x6F, 0x70, 0x03, 0x00, 0x01,
            0x05, 0x57, 0x69, 0x64, 0x74, 0x68, 0x02, 0x79, 0x06, 0x48, 0x65, 0x69, 0x67, 0x68, 0x74, 0x02, 0x14,
            0x09, 0x4D, 0x61, 0x78, 0x4C, 0x65, 0x6E, 0x67, 0x74, 0x68, 0x02, 0x0D];
        Require(editorDfm.AsSpan().IndexOf(mobileLimit) >= 0, "Delphi DFM sets mobile phone MaxLength to 13");
    }

    private static void CheckEditUserInfo()
    {
        var host = new EditHost();
        using var form = new EditUserInfoForm(host);
        var account = new LoginAccountInfo { AccountName = "existing", MobilePhone = "1234567890123" };
        form.PrepareAccountInfo(isNew: false, account);
        Require(!form.edtAccountName.Enabled && form.edtPassword.Enabled && !form.edtUserName.Enabled,
            "edit mode keeps account/password enabled and profile fields disabled");
        Require(form.edtMobilePhone.MaxLength == 13, "mobile phone editor follows the Delphi DFM maximum");
        form.PrepareAccountInfo(isNew: true, account);
        Require(form.edtAccountName.Enabled && form.edtMobilePhone.Enabled,
            "new-account mode enables the account name and profile fields");
        form.edtAccountName.Text = "\u0001abc\u0001";
        Require(form.Button1Click() is not null && host.Messages.Last() == "帐户名称长度最低4个字符或2汉字",
            "account-name validation uses Delphi SysUtils.Trim boundary and source message");
        form.edtAccountName.Text = "\u00A0abc\u00A0";
        Require(form.Button1Click() is null,
            "Delphi Trim preserves nonbreaking spaces instead of applying .NET whitespace rules");
        form.edtAccountName.Text = " \u0001acct\u0001 ";
        Require(form.Button3Click() && host.LastUnlockName == form.edtAccountName.Text && host.Messages.Last() == "解锁成功",
            "unlock passes the exact edit text and reports only success");

        using var commitForm = new EditUserInfoForm(host);
        var committed = new LoginAccountInfo();
        EventHandler? acceptOnShow = null;
        acceptOnShow = (_, _) =>
        {
            commitForm.Shown -= acceptOnShow;
            commitForm.edtAccountName.Text = "\u0001newacct\u0001";
            commitForm.edtPassword.Text = "\u00A0secret\u00A0";
            commitForm.edtUserName.Text = "\u0001Alice\u0001";
            commitForm.Button1Click();
        };
        commitForm.Shown += acceptOnShow;
        Require(commitForm.InputAccountInfo(isNew: true, ref committed) && committed.AccountName == "newacct" &&
                committed.Password == "\u00A0secret\u00A0" && committed.UserName == "Alice",
            "accepted edit values are committed with Delphi Trim semantics");

        CheckSourceEncodingTrim();
    }

    private static void CheckSourceEncodingTrim()
    {
        Require(Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue("\u0001value\u0001") == "value",
            "accepted account values use Delphi Trim");
        Require(Wave8_073_EditUserInfoDelphiTextPolicy.Trim("\u00A0value\u00A0") == "\u00A0value\u00A0",
            "Delphi Trim leaves nonbreaking spaces intact");
    }

    private static void CheckAccountView()
    {
        Require(AccountViewForm.FindLastExactIndex(["alice", "bob", "alice"], "alice") == 2,
            "account view chooses the last exact duplicate");
        Require(AccountViewForm.FindLastExactIndex(["Alice", "alice"], "ALICE") == -1,
            "account view matching is case sensitive");
        var host = new AccountViewHost(["alice", "bob", "alice"], ["10.0.0.1", "10.0.0.2"]);
        using var form = new AccountViewForm(host);
        form.LoadAccountLists();
        form.ListBox1.SelectedIndex = 0;
        form.EdFindID.Text = "alice";
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('x'));
        Require(form.ListBox1.SelectedIndex == 0, "non-Enter account input leaves selection unchanged");
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('\r'));
        Require(form.ListBox1.SelectedIndex == 2, "Enter selects the final exact account match");
        form.EdFindID.Text = "missing";
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('\r'));
        Require(form.ListBox1.SelectedIndex == 2, "no account match leaves the previous selection intact");
        form.EdFindIP.Text = "10.0.0.2";
        form.EdFindIPKeyPress(form.EdFindIP, new KeyPressEventArgs('\r'));
        Require(form.ListBox2.SelectedIndex == 1, "Enter selects the exact IP match");
    }

    private static void CheckFindId()
    {
        var host = new FindHost();
        using var form = new FrmFindUserIdForm(host);
        form.edtFindAccount.Text = "\u0001ali\u0001";
        form.SearchAccounts();
        Require(host.LastPrefix == "ali", "FindId button search trims using Delphi rules");
        Require(form.IdGrid.Rows.Count == 1 && Convert.ToString(form.IdGrid.Rows[0].Cells[0].Value) == "alice",
            "FindId button search displays all prefix results");
        form.edtFindAccount.Text = "\u00A0ali\u00A0";
        form.SearchExactAccount();
        Require(host.LastExact == "\u00A0ali\u00A0" && form.IdGrid.Rows.Count == 0,
            "FindId Enter path trims only control characters before exact lookup");
        form.edtFindAccount.Text = "   ";
        form.SearchAccounts();
        Require(host.LastPrefix == "ali", "empty prefix search keeps current rows and does not query the host");

        Require(form.AcceptButton is null, "FindId does not map Enter to the prefix-search button");
        form.IdGrid.Rows.Add(new object[15]);
        form.edtFindAccount.Text = "alice";
        int prefixSearchCount = host.PrefixSearchCount;
        MethodInfo enterHandler = typeof(FrmFindUserIdForm).GetMethod("AccountSearchKeyPress",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Missing FindId Enter handler");
        enterHandler.Invoke(form, [form.edtFindAccount, new KeyPressEventArgs('\r')]);
        Require(host.LastExact == "alice" && host.PrefixSearchCount == prefixSearchCount,
            "FindId Enter dispatches exact lookup without invoking prefix search");
        Require(form.IdGrid.Rows.Count == 1 && Convert.ToString(form.IdGrid.Rows[0].Cells[0].Value) == "alice",
            "FindId Enter clears prior rows and shows only the exact account result");

        form.edtFindAccount.Text = "newacct";
        form.AddAccount();
        Require(host.AddedAccount == "newacct" && host.LoggedActions.SequenceEqual(["ch2"]),
            "FindId add accepts the four-character lower boundary and logs successful creation");
    }

    private static void CheckGateSet()
    {
        var config = new LSShare.TConfig();
        int saves = 0;
        using var empty = new GateSetForm(config, () => saves++);
        config.GateRoute[0].sTitle = "route0";
        config.GateRoute[0].Gate[0].sIPaddr = "10.0.0.1";
        config.GateRoute[0].Gate[0].nPort = 7000;
        Field<ComboBox>(empty, "_serverList").Items.Add("server");
        Field<ComboBox>(empty, "_serverList").SelectedIndex = 0;
        Field<ComboBox>(empty, "_gateList").Items.Add("route0");
        Field<ComboBox>(empty, "_gateList").SelectedIndex = 0;
        empty.CbGateListChange(null, EventArgs.Empty);
        var gateFields = Field<TextBox[]>(empty, "_gateAddresses");
        var enabledFields = Field<CheckBox[]>(empty, "_gateEnabled");
        Require(gateFields[0].Text == "10.0.0.1:7000" && gateFields[1].Text == "",
            "GateSet loads the selected route and clears empty gateways");
        Require(GateSetTrimPolicy.Trim("\u0001route\u0001") == "route" &&
                GateSetTrimPolicy.Trim("\u00A0route\u00A0") == "\u00A0route\u00A0",
            "GateSet trim follows Delphi SysUtils.Trim");
        foreach (TextBox address in gateFields) address.Text = string.Empty;
        Require(!empty.TrySaveSelectedRoute(out _) && saves == 0,
            "GateSet rejects incomplete gateway addresses without saving");

        config.GateRoute[0].sServerName = "server";
        config.nRouteCount = 1;
        using var form = new GateSetForm(config, () => saves++);
        form.RefRouteList();
        var addresses = Field<TextBox[]>(form, "_gateAddresses");
        var enabled = Field<CheckBox[]>(form, "_gateEnabled");
        Field<TextBox>(form, "_title").Text = "\u0001renamed route\u0001";
        form.BtnChangeTitleClick(null, EventArgs.Empty);
        Require(config.GateRoute[0].sTitle == "renamed_route",
            "GateSet trims the edited title and replaces spaces with underscores");
        for (int i = 0; i < 10; i++)
        {
            addresses[i].Text = $"\u000110.0.0.{i + 1}:700{i}\u0001";
            enabled[i].Checked = i % 2 == 0;
        }
        Field<TextBox>(form, "_privateAddress").Text = "inside";
        Field<TextBox>(form, "_publicAddress").Text = "outside";
        Require(form.TrySaveSelectedRoute(out _) && saves == 1,
            "GateSet accepts trimmed IP:port values and persists once");
        Require(config.GateRoute[0].sRemoteAddr == "inside" && config.GateRoute[0].sPublicAddr == "outside" &&
                config.GateRoute[0].Gate[0].sIPaddr == "10.0.0.1" && config.GateRoute[0].Gate[0].nPort == 7000 &&
                config.GateRoute[0].Gate[0].boEnable && config.GateRoute[0].Gate[1].boEnable == false,
            "GateSet writes route addresses, ports, and enabled flags");
    }

    private static void CheckGlobalSession()
    {
        var sessions = new LoginSrvSessionList();
        var host = new GrobalSessionHost(sessions);
        using var form = new TfrmGrobalSession(host);
        form.RefGridSession();
        DataGridView grid = Field<DataGridView>(form, "GridSession");
        Require(grid.Rows.Count == 1 && grid.Rows[0].Cells.Cast<DataGridViewCell>().All(cell => cell.Value is null),
            "empty session view keeps one blank data row");

        sessions.Add(new LoginSrvConnectionInfo("alice", "10.0.0.5", "server", 27, true));
        sessions.Add(new LoginSrvConnectionInfo("bob", "10.0.0.6", "server2", 28, false));
        form.RefGridSession();
        Require(grid.Rows.Count == 2 &&
                Cell(form, 0, 0) == "0" && Cell(form, 0, 1) == "alice" && Cell(form, 0, 2) == "10.0.0.5" &&
                Cell(form, 0, 3) == "server" && Cell(form, 0, 4) == "27" && Cell(form, 0, 5) == "是" &&
                Cell(form, 1, 0) == "1" && Cell(form, 1, 5) == "否",
            "session view renders ordered fields and Delphi payment status");
    }

    private static string Cell(TfrmGrobalSession form, int row, int column) =>
        Convert.ToString(Field<DataGridView>(form, "GridSession").Rows[row].Cells[column].Value) ?? string.Empty;

    private static T Field<T>(object instance, string name) where T : class =>
        instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance) as T
        ?? throw new InvalidOperationException($"Missing {instance.GetType().Name}.{name}");

    private static void Contains(string text, string expected, string message) =>
        Require(text.Contains(expected, StringComparison.Ordinal), message);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed class EditHost : IEditUserInfoHost
    {
        public List<string> Messages { get; } = [];
        public string? LastUnlockName { get; private set; }
        public bool UnlockAccount(string accountName) { LastUnlockName = accountName; return true; }
        public void ShowMessage(string message) => Messages.Add(message);
    }

    private sealed class AccountViewHost(IReadOnlyList<string> accounts, IReadOnlyList<string> ips) : IAccountViewHost
    {
        public IReadOnlyList<string> GetAccountCostList() => accounts;
        public IReadOnlyList<string> GetIpAddressCostList() => ips;
    }

    private sealed class FindHost : IFrmFindIdHost
    {
        public int MinimumAccountLength => 4;
        public string? LastPrefix { get; private set; }
        public string? LastExact { get; private set; }
        public string? AddedAccount { get; private set; }
        public List<string> LoggedActions { get; } = [];
        public int PrefixSearchCount { get; private set; }
        public IReadOnlyList<FindAccountInfo> FindAccount(string accountPrefix)
        {
            PrefixSearchCount++;
            LastPrefix = accountPrefix;
            return accountPrefix == "ali" ? [new FindAccountInfo { AccountName = "alice" }] : [];
        }
        public bool GetAccount(string accountName, out FindAccountInfo accountInfo)
        {
            LastExact = accountName;
            accountInfo = new FindAccountInfo { AccountName = accountName };
            return accountName == "alice";
        }
        public bool EditAccount(bool isNew, FindAccountInfo accountInfo)
        {
            if (isNew) accountInfo.AccountName = "newacct";
            return true;
        }
        public bool UpdateAllAccount(FindAccountInfo accountInfo) => true;
        public bool CheckAccountExists(string accountName) => false;
        public bool AddAccount(FindAccountInfo accountInfo) { AddedAccount = accountInfo.AccountName; return true; }
        public void LoadServerAddress() { }
        public void WriteLogMessage(string action, FindAccountInfo accountInfo) => LoggedActions.Add(action);
        public void MainOutMessage(string message) { }
        public void ShowMessage(string message) { }
    }
}
