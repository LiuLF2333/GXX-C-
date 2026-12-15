using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>Client login modes declared by MShare.pas.</summary>
public enum SerialLoginMode
{
    Normal = 0,
    UserCenter = 1,
    Custom = 2
}

/// <summary>
/// Minimal registration payload constructed by TSerialWindows.DRegOKClick.
/// The other packed TUserEntry fields remain zero/default as in the source.
/// The host maps this slice to the client's full packed record.
/// </summary>
public readonly record struct SerialRegistration(string Account, string Password, string Quiz, string Answer, string Birthday);

/// <summary>
/// Host boundary for the identity/account section of SerialWindowsDlg. Control names
/// deliberately match the Delphi component names so the existing renderer can bind them.
/// </summary>
public interface ISerialWindowsIdentityHost
{
    SerialLoginMode LoginMode { get; }
    bool UsesNewLoginDialog { get; }
    bool UserCenterLoginDialogVisible { get; }
    string Text(string controlName);

    void SetVisible(string controlName, bool visible);
    void SetEnabled(string controlName, bool enabled);
    void SetFocus(string controlName);
    void SelectAll(string controlName);
    void InitializeUserCenterLoginDialog();
    void ShowMessage(string message);

    void SendGetVerification(string phone);
    void SendBindPhone(string phone, string verificationCode);
    void SendLoginPhone(string phone, string verificationCode);
    void SendChangePassword(string user, string password, string newPassword, string level2Password, string verificationCode);
    void SendChangePhone(string user, string password, string quiz, string answer, string phone, string verificationCode);
    void SendGetPasswordBack(string user, string quiz, string answer);
    void SendGetPasswordBackPhone(string user, string phone, string verificationCode);
    void SendRealName(string name, string identityNumber);
    void SendRegister(SerialRegistration registration);
}

/// <summary>
/// Behavior slice for the login, account recovery, phone binding and real-name
/// dialogs in Client-HGE/GUI/Mir/SerialWindowsDlg.pas. Rendering and network
/// packet construction remain with the client host.
/// </summary>
public sealed class TSerialWindowsIdentity
{
    private readonly ISerialWindowsIdentityHost _host;

    public TSerialWindowsIdentity(ISerialWindowsIdentityHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public static bool IsMobileNumber(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        if (number.Trim().Length != 11 || number.Length == 0 || number[0] != '1')
            return false;
        return long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) && parsed != 0;
    }

    public void OpenLoginDialog()
    {
        if (_host.LoginMode == SerialLoginMode.UserCenter)
        {
            if (_host.UsesNewLoginDialog)
            {
                _host.SetVisible("DNewLoginDlg", true);
                _host.SetVisible("DNewLogin", false);
            }
            else
            {
                _host.SetVisible("DLoginDlg", true);
                _host.SetVisible("DLogin", false);
            }

            if (!_host.UserCenterLoginDialogVisible)
            {
                _host.InitializeUserCenterLoginDialog();
                _host.SetVisible("DUserCenterLoginDlg", true);
                _host.SetFocus("DUcAccountEdit");
            }
            return;
        }

        if (_host.UsesNewLoginDialog)
        {
            _host.SetVisible("DNewLoginDlg", true);
            _host.SetVisible("DNewLogin", true);
        }
        else
        {
            _host.SetVisible("DLoginDlg", true);
            _host.SetVisible("DLogin", true);
        }

        _host.SetFocus("DEdId");
        if (_host.LoginMode == SerialLoginMode.Custom)
        {
            _host.SetVisible("DLoginNew", false);
            _host.SetVisible("DLoginChgPw", false);
        }
    }

    public void CloseLoginDialog()
    {
        _host.SetVisible("DLogin", false);
        _host.SetVisible("DNewLoginDlg", false);
    }

    public void OpenRealNameDialog()
    {
        _host.SetVisible("DNewLogin", false);
        _host.SetVisible("DNewLoginDlg", true);
        _host.SetVisible("DRealNameDlg", true);
        _host.SetFocus("DEdRealName");
    }

    public void OpenPasswordRecoveryDialog()
    {
        _host.SetVisible("DNewLoginDlg", true);
        _host.SetVisible("DGetPwdBack", true);
        _host.SetVisible("DNewLogin", false);
    }

    public void ClosePasswordRecoveryDialog() => _host.SetVisible("DGetPwdBack", false);

    public void OpenRegistrationDialog()
    {
        _host.SetVisible("DNewLoginDlg", true);
        _host.SetVisible("DRegAccount", true);
        _host.SetVisible("DNewLogin", false);
    }

    public void CloseRegistrationDialog() => _host.SetVisible("DRegAccount", false);

    public void OpenBindPhoneDialog()
    {
        _host.SetVisible("DNewLoginDlg", true);
        _host.SetVisible("DBindPhone", true);
        _host.SetVisible("DNewLogin", false);
        _host.SetFocus("DEdBindPhone");
    }

    public void CloseBindPhoneDialog() => _host.SetVisible("DBindPhone", false);

    public void LoginRegistrationClick()
    {
        CloseLoginDialog();
        OpenRegistrationDialog();
    }

    public void LoginPasswordRecoveryClick()
    {
        CloseLoginDialog();
        OpenPasswordRecoveryDialog();
    }

    public void PasswordRecoveryExitClick()
    {
        ClosePasswordRecoveryDialog();
        OpenLoginDialog();
    }

    public void RequestPhoneVerification(string phoneControl)
    {
        string phone = _host.Text(phoneControl);
        if (!IsMobileNumber(phone))
        {
            _host.ShowMessage("请输入正确的手机号码...");
            _host.SetFocus(phoneControl);
            _host.SelectAll(phoneControl);
            return;
        }
        _host.SendGetVerification(phone);
    }

    public void LoginByPhoneClick()
    {
        string phone = _host.Text("DEditPhone_");
        if (!IsMobileNumber(phone))
        {
            _host.ShowMessage("请输入正确的手机号码...");
            _host.SetFocus("DEditPhone_");
            _host.SelectAll("DEditPhone_");
            return;
        }
        _host.SendLoginPhone(phone, _host.Text("DEditCheckCode_"));
    }

    public void ChangePasswordClick() =>
        _host.SendChangePassword(_host.Text("DEdChgPwdUser_"), _host.Text("DEdChgPwdPwd_"),
            _host.Text("DEdChgPwdNew_"), "", "");

    public void ChangePhoneClick() =>
        _host.SendChangePhone(_host.Text("DEdChgBindUser_"), _host.Text("DEdChgBindPwd_"),
            _host.Text("DEdChgBindQ1_"), _host.Text("DEdChgBindA1_"),
            _host.Text("DEdChgBindPhone_"), _host.Text("DEdChgBindCheckCode_"));

    public void RecoverPasswordClick() =>
        _host.SendGetPasswordBack(_host.Text("DEdGetPwdBackUser"), _host.Text("DEdGetPwdBackQ1"),
            _host.Text("DEdGetPwdBackA1"));

    public void RecoverPasswordByPhoneClick() =>
        _host.SendGetPasswordBackPhone(_host.Text("DEdGetPwdBackUser1"), _host.Text("DEdGetPwdBackPhone"),
            _host.Text("DEdGetPwdBackCheckCode"));

    public void RealNameSubmitClick() =>
        _host.SendRealName(_host.Text("DEdRealName"), _host.Text("DEdRealId"));

    public void RegisterSubmitClick()
    {
        var registration = new SerialRegistration(
            Account: _host.Text("DEdRegUser"),
            Password: _host.Text("DEdRegPwd"),
            Quiz: _host.Text("DEdRegQ1"),
            Answer: _host.Text("DEdRegA1"),
            Birthday: "1999/9/9");
        _host.SendRegister(registration);
        CloseRegistrationDialog();
        OpenLoginDialog();
    }

    public void BindPhoneSubmitClick() =>
        _host.SendBindPhone(_host.Text("DEdBindPhone"), _host.Text("DEdBindPhoneCode"));
}
