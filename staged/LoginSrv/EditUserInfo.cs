using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Managed view of Grobal2.TAccountInfo's editable fields. The original packed protocol/database
/// record stays in the account-storage adapter; this class is only the form's UI data transfer type.
/// </summary>
public sealed class LoginAccountInfo
{
    public string AccountName { get; set; } = "";
    public string Password { get; set; } = "";
    public string UserName { get; set; } = "";
    public string IdCard { get; set; } = "";
    public string Birthday { get; set; } = "";
    public string Question1 { get; set; } = "";
    public string Answer1 { get; set; } = "";
    public string Question2 { get; set; } = "";
    public string Answer2 { get; set; } = "";
    public string Phone { get; set; } = "";
    public string MobilePhone { get; set; } = "";
    public string Memo { get; set; } = "";
    public string Level2Password { get; set; } = "";
    public string Mail { get; set; } = "";
}

/// <summary>Host services owned by LoginSrv, including g_AccountDB and VCL ShowMessage.</summary>
public interface IEditUserInfoHost
{
    bool UnlockAccount(string accountName);
    void ShowMessage(string message);
}

/// <summary>
/// WinForms port of TFrmUserInfoEdit. It preserves the source's edit-mode rules and account-name
/// boundary (the original rejects trimmed names of length <= MIN_ACCOUNT_LEN, despite the message
/// saying “minimum 4”).
/// </summary>
public sealed partial class EditUserInfoForm : Form
{
    private const int MinAccountLength = 4;
    private readonly IEditUserInfoHost _host;
    private readonly Dictionary<string, TextBox> _fields = new(StringComparer.Ordinal);
    public TextBox edtAccountName => _fields[nameof(LoginAccountInfo.AccountName)];
    public TextBox edtPassword => _fields[nameof(LoginAccountInfo.Password)];
    public TextBox edtUserName => _fields[nameof(LoginAccountInfo.UserName)];
    public TextBox edtIDCard => _fields[nameof(LoginAccountInfo.IdCard)];
    public TextBox edtBirthday => _fields[nameof(LoginAccountInfo.Birthday)];
    public TextBox edtQuestions1 => _fields[nameof(LoginAccountInfo.Question1)];
    public TextBox edtAnswers1 => _fields[nameof(LoginAccountInfo.Answer1)];
    public TextBox edtQuestions2 => _fields[nameof(LoginAccountInfo.Question2)];
    public TextBox edtAnswers2 => _fields[nameof(LoginAccountInfo.Answer2)];
    public TextBox edtPhone => _fields[nameof(LoginAccountInfo.Phone)];
    public TextBox edtMobilePhone => _fields[nameof(LoginAccountInfo.MobilePhone)];
    public TextBox edtMemo => _fields[nameof(LoginAccountInfo.Memo)];
    public TextBox edtL2Password => _fields[nameof(LoginAccountInfo.Level2Password)];
    public TextBox edtMail => _fields[nameof(LoginAccountInfo.Mail)];
    public CheckBox chkEditAccount => _chkEditAccount;

    private static readonly (string Property, string Label, int MaxLength)[] FieldDefinitions =
    {
        (nameof(LoginAccountInfo.AccountName), "账户名称", 10),
        (nameof(LoginAccountInfo.Password), "密码", 10),
        (nameof(LoginAccountInfo.UserName), "用户名", 20),
        (nameof(LoginAccountInfo.IdCard), "身份证", 14),
        (nameof(LoginAccountInfo.Birthday), "生日", 10),
        (nameof(LoginAccountInfo.Question1), "安全问题一", 20),
        (nameof(LoginAccountInfo.Answer1), "安全答案一", 12),
        (nameof(LoginAccountInfo.Question2), "安全问题二", 20),
        (nameof(LoginAccountInfo.Answer2), "安全答案二", 12),
        (nameof(LoginAccountInfo.Phone), "电话", 14),
        (nameof(LoginAccountInfo.MobilePhone), "移动电话", 13),
        (nameof(LoginAccountInfo.Mail), "邮箱", 40),
        (nameof(LoginAccountInfo.Memo), "备注", 20),
        (nameof(LoginAccountInfo.Level2Password), "二级密码", 20)
    };

    public EditUserInfoForm(IEditUserInfoHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        _fields.Add(nameof(LoginAccountInfo.AccountName), _edtAccountName);
        _fields.Add(nameof(LoginAccountInfo.Password), _edtPassword);
        _fields.Add(nameof(LoginAccountInfo.UserName), _edtUserName);
        _fields.Add(nameof(LoginAccountInfo.IdCard), _edtIDCard);
        _fields.Add(nameof(LoginAccountInfo.Birthday), _edtBirthday);
        _fields.Add(nameof(LoginAccountInfo.Question1), _edtQuestions1);
        _fields.Add(nameof(LoginAccountInfo.Answer1), _edtAnswers1);
        _fields.Add(nameof(LoginAccountInfo.Question2), _edtQuestions2);
        _fields.Add(nameof(LoginAccountInfo.Answer2), _edtAnswers2);
        _fields.Add(nameof(LoginAccountInfo.Phone), _edtPhone);
        _fields.Add(nameof(LoginAccountInfo.MobilePhone), _edtMobilePhone);
        _fields.Add(nameof(LoginAccountInfo.Mail), _edtMail);
        _fields.Add(nameof(LoginAccountInfo.Memo), _edtMemo);
        _fields.Add(nameof(LoginAccountInfo.Level2Password), _edtL2Password);
        chkEditAccount.CheckedChanged += (_, _) => ChkEditAccountClick();
        _accept.Click += (_, _) => Button1Click();
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _unlock.Click += (_, _) => Button3Click();
        AcceptButton = _accept;
        CancelButton = _cancel;
    }

    /// <summary>Equivalent to InputAccountInfo; returns false on cancel or failed validation.</summary>
    public bool InputAccountInfo(bool isNew, ref LoginAccountInfo accountInfo)
    {
        ArgumentNullException.ThrowIfNull(accountInfo);
        PrepareAccountInfo(isNew, accountInfo);
        if (ShowDialog() != DialogResult.OK) return false;

        if (isNew) accountInfo.AccountName = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtAccountName.Text);
        accountInfo.Password = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtPassword.Text);
        accountInfo.UserName = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtUserName.Text);
        accountInfo.IdCard = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtIDCard.Text);
        accountInfo.Birthday = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtBirthday.Text);
        accountInfo.Question1 = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtQuestions1.Text);
        accountInfo.Answer1 = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtAnswers1.Text);
        accountInfo.Question2 = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtQuestions2.Text);
        accountInfo.Answer2 = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtAnswers2.Text);
        accountInfo.Phone = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtPhone.Text);
        accountInfo.MobilePhone = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtMobilePhone.Text);
        accountInfo.Memo = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtMemo.Text);
        accountInfo.Level2Password = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtL2Password.Text);
        accountInfo.Mail = Wave8_073_EditUserInfoDelphiTextPolicy.CommitEditValue(edtMail.Text);
        return true;
    }

    /// <summary>Sets fields and enabled-state without displaying the modal dialog; useful to host and tests.</summary>
    public void PrepareAccountInfo(bool isNew, LoginAccountInfo accountInfo)
    {
        ArgumentNullException.ThrowIfNull(accountInfo);
        _chkEditAccount.Enabled = !isNew;
        _chkEditAccount.Checked = isNew;
        ChkEditAccountClick();
        edtAccountName.Enabled = isNew;

        edtAccountName.Text = accountInfo.AccountName;
        edtPassword.Text = accountInfo.Password;
        edtUserName.Text = accountInfo.UserName;
        edtIDCard.Text = accountInfo.IdCard;
        edtBirthday.Text = accountInfo.Birthday;
        edtQuestions1.Text = accountInfo.Question1;
        edtAnswers1.Text = accountInfo.Answer1;
        edtQuestions2.Text = accountInfo.Question2;
        edtAnswers2.Text = accountInfo.Answer2;
        edtPhone.Text = accountInfo.Phone;
        edtMobilePhone.Text = accountInfo.MobilePhone;
        edtMemo.Text = accountInfo.Memo;
        edtL2Password.Text = accountInfo.Level2Password;
        edtMail.Text = accountInfo.Mail;
        DialogResult = DialogResult.None;
    }

    /// <summary>Source checkbox toggles every profile field except account name and password.</summary>
    public void ChkEditAccountClick()
    {
        var enabled = _chkEditAccount.Checked;
        edtUserName.Enabled = enabled;
        edtIDCard.Enabled = enabled;
        edtBirthday.Enabled = enabled;
        edtQuestions1.Enabled = enabled;
        edtAnswers1.Enabled = enabled;
        edtQuestions2.Enabled = enabled;
        edtAnswers2.Enabled = enabled;
        edtPhone.Enabled = enabled;
        edtMobilePhone.Enabled = enabled;
        edtMemo.Enabled = enabled;
        edtL2Password.Enabled = enabled;
        edtMail.Enabled = enabled;
    }

    /// <summary>Returns validation error, or null and sets DialogResult.OK when acceptable.</summary>
    public string? Button1Click()
    {
        if (!Wave8_073_EditUserInfoDelphiTextPolicy.IsAccountNameAccepted(
                edtAccountName.Text, edtAccountName.Enabled, MinAccountLength))
        {
            const string message = "帐户名称长度最低4个字符或2汉字";
            _host.ShowMessage(message);
            return message;
        }

        DialogResult = DialogResult.OK;
        if (Visible) Close();
        return null;
    }

    /// <summary>Source uses the untrimmed edit control value and shows a message only on success.</summary>
    public bool Button3Click()
    {
        var succeeded = _host.UnlockAccount(edtAccountName.Text);
        if (succeeded) _host.ShowMessage("解锁成功");
        return succeeded;
    }
}
