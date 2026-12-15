using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>UI fields displayed by TFrmFindUserId; storage details remain in the host account DB.</summary>
public sealed class FindAccountInfo
{
    public string AccountName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string IDCard { get; set; } = string.Empty;
    public string BirthDay { get; set; } = string.Empty;
    public string Questions1 { get; set; } = string.Empty;
    public string Answers1 { get; set; } = string.Empty;
    public string Questions2 { get; set; } = string.Empty;
    public string Answers2 { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string MobilePhone { get; set; } = string.Empty;
    public string Memo { get; set; } = string.Empty;
    public int CreateDate { get; set; }
    public int LoginDate { get; set; }
    public string Mail { get; set; } = string.Empty;
}

/// <summary>
/// Database, modal account editor, server address setup and logging are owned by LoginSrv.
/// EditAccount mutates its DTO only when the modal editor accepts.
/// </summary>
public interface IFrmFindIdHost
{
    int MinimumAccountLength { get; }
    IReadOnlyList<FindAccountInfo> FindAccount(string accountPrefix);
    bool GetAccount(string accountName, out FindAccountInfo accountInfo);
    bool EditAccount(bool isNew, FindAccountInfo accountInfo);
    bool UpdateAllAccount(FindAccountInfo accountInfo);
    bool CheckAccountExists(string accountName);
    bool AddAccount(FindAccountInfo accountInfo);
    void LoadServerAddress();
    void WriteLogMessage(string action, FindAccountInfo accountInfo);
    void MainOutMessage(string message);
    void ShowMessage(string message);
}

/// <summary>
/// WinForms port of LoginSrv/FrmFindId.pas. The source uses an account grid as a search result
/// view and delegates database/editor/remote-server operations to the host.
/// </summary>
public sealed partial class FrmFindUserIdForm : Form
{
    private readonly IFrmFindIdHost _host;
    public FrmFindUserIdForm(IFrmFindIdHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        _idGrid.DoubleClick += (_, _) => EditSelectedAccount();
        _accountSearch.KeyPress += AccountSearchKeyPress;
        _findButton.Click += (_, _) => SearchAccounts();
        _serverAddressButton.Click += (_, _) => OpenServerAddressSetup();
        _editButton.Click += (_, _) => EditSelectedAccount();
        _addButton.Click += (_, _) => AddAccount();
    }

    public DataGridView IdGrid => _idGrid;
    public TextBox edtFindAccount => _accountSearch;
    public Button btnFindAccount => _findButton;
    public Button BtnEdit => _editButton;
    public Button Button1 => _serverAddressButton;
    public Button Button2 => _addButton;

    public void OpenServerAddressSetup() => _host.LoadServerAddress();

    /// <summary>Source button/Enter key search: trims the prefix, clears old rows, then appends all matches.</summary>
    public void SearchAccounts()
    {
        string account = Wave9_018_FindAccountInputPolicy.TrimAccount(_accountSearch.Text);
        if (account.Length == 0) return;
        _idGrid.Rows.Clear();
        try
        {
            foreach (FindAccountInfo info in _host.FindAccount(account))
                AddGridRow(info);
        }
        catch
        {
            _host.MainOutMessage("TFrmFindUserId.BtnFindAllClick");
        }
    }

    /// <summary>Source edit handler for Enter: exact account lookup, without prefix search.</summary>
    public void SearchExactAccount()
    {
        string account = Wave9_018_FindAccountInputPolicy.TrimAccount(_accountSearch.Text);
        _idGrid.Rows.Clear();
        if (_host.GetAccount(account, out FindAccountInfo info)) AddGridRow(info);
    }

    public void EditSelectedAccount()
    {
        if (_idGrid.CurrentRow is null || _idGrid.CurrentRow.Index < 0) return;
        string account = Convert.ToString(_idGrid.CurrentRow.Cells[0].Value, CultureInfo.InvariantCulture) ?? string.Empty;
        if (account.Length == 0 || !_host.GetAccount(account, out FindAccountInfo info)) return;
        if (_host.EditAccount(isNew: false, info) && _host.UpdateAllAccount(info))
            _host.WriteLogMessage("ch2", info);
    }

    public void AddAccount()
    {
        var info = new FindAccountInfo();
        if (!_host.EditAccount(isNew: true, info) ||
            Wave8_073_EditUserInfoDelphiTextPolicy.Trim(info.AccountName).Length < _host.MinimumAccountLength) return;
        if (_host.CheckAccountExists(info.AccountName))
        {
            _host.ShowMessage("帐号名重复");
            return;
        }

        string account = info.AccountName;
        if (_host.AddAccount(info))
        {
            _host.MainOutMessage($"创建帐号成功: {account}");
            _host.WriteLogMessage("ch2", info);
        }
    }

    private void AccountSearchKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar == (char)Keys.Return) SearchExactAccount();
    }

    private void AddGridRow(FindAccountInfo info)
    {
        _idGrid.Rows.Add(
            info.AccountName,
            info.Password,
            info.UserName,
            info.IDCard,
            info.BirthDay,
            info.Questions1,
            info.Answers1,
            info.Questions2,
            info.Answers2,
            info.Phone,
            info.MobilePhone,
            info.Memo,
            info.CreateDate.ToString(CultureInfo.InvariantCulture),
            info.LoginDate.ToString(CultureInfo.InvariantCulture),
            info.Mail);
    }
}
