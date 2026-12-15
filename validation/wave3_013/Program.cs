using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
var ui = new TSerialWindowsIdentity(host);

Check(TSerialWindowsIdentity.IsMobileNumber("13812345678"), "valid mainland mobile number");
Check(TSerialWindowsIdentity.IsMobileNumber("13812345678 "), "Delphi trims only for length and integer conversion accepts trailing space");
Check(!TSerialWindowsIdentity.IsMobileNumber(" 13812345678"), "leading whitespace still fails original first-character check");
Check(!TSerialWindowsIdentity.IsMobileNumber("23812345678"), "mobile prefix");
Check(!TSerialWindowsIdentity.IsMobileNumber("1381234567"), "short number");
Check(!TSerialWindowsIdentity.IsMobileNumber("13812x45678"), "non-numeric number");

host.LoginMode = SerialLoginMode.Normal;
ui.OpenLoginDialog();
Check(host.Visible("DLoginDlg") && host.Visible("DLogin"), "normal old login page visibility");
Check(host.LastFocus == "DEdId", "normal login focus");

host.ClearCalls();
host.UsesNewLoginDialog = true;
host.LoginMode = SerialLoginMode.Custom;
ui.OpenLoginDialog();
Check(host.Visible("DNewLoginDlg") && host.Visible("DNewLogin"), "custom new login visibility");
Check(!host.Visible("DLoginNew") && !host.Visible("DLoginChgPw"), "custom mode hides register and password-change buttons");
Check(host.LastFocus == "DEdId", "new login focus");

host.ClearCalls();
host.LoginMode = SerialLoginMode.UserCenter;
host.UserCenterLoginDialogVisible = false;
ui.OpenLoginDialog();
Check(host.Visible("DNewLoginDlg") && !host.Visible("DNewLogin"), "UC hides the local new login panel");
Check(host.Visible("DUserCenterLoginDlg") && host.UcInitialized, "UC dialog initialized once when needed");
Check(host.LastFocus == "DUcAccountEdit", "UC account focus");
host.ClearCalls();
host.UserCenterLoginDialogVisible = true;
ui.OpenLoginDialog();
Check(!host.Calls.Contains("init-uc"), "already visible UC dialog is not initialized again");
Check(host.LastFocus is null, "already visible UC dialog does not steal focus");

host.ClearCalls();
host.SetText("DEditPhone_", "22345678901");
ui.RequestPhoneVerification("DEditPhone_");
Check(host.Calls.Contains("message:请输入正确的手机号码..."), "invalid phone prompt");
Check(host.LastFocus == "DEditPhone_" && host.SelectedAll == "DEditPhone_", "invalid phone focus/selection");
Check(!host.Calls.Any(c => c.StartsWith("verification:", StringComparison.Ordinal)), "invalid phone does not send request");

host.ClearCalls();
host.SetText("DEditPhone_", "13812345678");
host.SetText("DEditCheckCode_", " 3210 ");
ui.RequestPhoneVerification("DEditPhone_");
ui.LoginByPhoneClick();
Check(host.Calls.Contains("verification:13812345678"), "verification request uses original phone text");
Check(host.Calls.Contains("phone-login:13812345678: 3210 "), "phone login fields passed unchanged");

host.ClearCalls();
host.SetText("DEdRegUser", "ABC");
host.SetText("DEdRegPwd", "pwd");
host.SetText("DEdRegQ1", "quiz");
host.SetText("DEdRegA1", "  answer \t");
host.UsesNewLoginDialog = false;
host.LoginMode = SerialLoginMode.Normal;
ui.OpenRegistrationDialog();
host.ClearCalls();
ui.RegisterSubmitClick();
Check(host.Registration == new SerialRegistration("ABC", "pwd", "quiz", "answer", "1999/9/9"), "registration fields/default birthday/trimmed answer");
Check(host.Calls.IndexOf("register:ABC") < host.Calls.IndexOf("visible:DRegAccount:False"), "registration is sent before the form closes");
Check(!host.Visible("DRegAccount") && host.Visible("DLoginDlg") && host.Visible("DLogin"), "registration returns to login dialog");

host.ClearCalls();
host.SetText("DEdGetPwdBackUser", "user");
host.SetText("DEdGetPwdBackQ1", "question");
host.SetText("DEdGetPwdBackA1", "answer");
ui.LoginPasswordRecoveryClick();
Check(!host.Visible("DLogin") && host.Visible("DGetPwdBack"), "login-to-recovery navigation");
ui.RecoverPasswordClick();
Check(host.Calls.Contains("password-recovery:user:question:answer"), "password recovery packet mapping");
ui.PasswordRecoveryExitClick();
Check(!host.Visible("DGetPwdBack") && host.Visible("DLogin"), "recovery exit returns to login");

host.ClearCalls();
host.SetText("DEdChgPwdUser_", "acct");
host.SetText("DEdChgPwdPwd_", "old");
host.SetText("DEdChgPwdNew_", "new");
ui.ChangePasswordClick();
Check(host.Calls.Contains("change-password:acct:old:new::"), "password change leaves level-2 and verification fields empty");
host.SetText("DEdChgBindUser_", "acct2");
host.SetText("DEdChgBindPwd_", "pw");
host.SetText("DEdChgBindQ1_", "q");
host.SetText("DEdChgBindA1_", "a");
host.SetText("DEdChgBindPhone_", "13800000000");
host.SetText("DEdChgBindCheckCode_", "1234");
ui.ChangePhoneClick();
Check(host.Calls.Contains("change-phone:acct2:pw:q:a:13800000000:1234"), "change-phone request field order");
host.SetText("DEdBindPhone", "13800000001");
host.SetText("DEdBindPhoneCode", "9876");
ui.BindPhoneSubmitClick();
Check(host.Calls.Contains("bind-phone:13800000001:9876"), "bind-phone request mapping");
host.SetText("DEdGetPwdBackUser1", "acct3");
host.SetText("DEdGetPwdBackPhone", "13800000002");
host.SetText("DEdGetPwdBackCheckCode", "3210");
ui.RecoverPasswordByPhoneClick();
Check(host.Calls.Contains("password-recovery-phone:acct3:13800000002:3210"), "phone password recovery request mapping");
host.SetText("DEdRealName", "name");
host.SetText("DEdRealId", "id");
ui.RealNameSubmitClick();
Check(host.Calls.Contains("real-name:name:id"), "real-name request mapping");

Console.WriteLine("SerialWindows identity flow checks passed.");

sealed class TestHost : ISerialWindowsIdentityHost
{
    private readonly Dictionary<string, string> _text = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _visible = new(StringComparer.Ordinal);
    public List<string> Calls { get; } = [];
    public SerialLoginMode LoginMode { get; set; }
    public bool UsesNewLoginDialog { get; set; }
    public bool UserCenterLoginDialogVisible { get; set; }
    public bool UcInitialized { get; private set; }
    public string? LastFocus { get; private set; }
    public string? SelectedAll { get; private set; }
    public SerialRegistration? Registration { get; private set; }
    public string Text(string controlName) => _text.GetValueOrDefault(controlName, string.Empty);
    public bool Visible(string controlName) => _visible.GetValueOrDefault(controlName);
    public void SetText(string controlName, string value) => _text[controlName] = value;
    public void SetVisible(string controlName, bool visible) { _visible[controlName] = visible; Calls.Add($"visible:{controlName}:{visible}"); }
    public void SetEnabled(string controlName, bool enabled) => Calls.Add($"enabled:{controlName}:{enabled}");
    public void SetFocus(string controlName) { LastFocus = controlName; Calls.Add($"focus:{controlName}"); }
    public void SelectAll(string controlName) { SelectedAll = controlName; Calls.Add($"select:{controlName}"); }
    public void InitializeUserCenterLoginDialog() { UcInitialized = true; Calls.Add("init-uc"); }
    public void ShowMessage(string message) => Calls.Add($"message:{message}");
    public void SendGetVerification(string phone) => Calls.Add($"verification:{phone}");
    public void SendBindPhone(string phone, string verificationCode) => Calls.Add($"bind-phone:{phone}:{verificationCode}");
    public void SendLoginPhone(string phone, string verificationCode) => Calls.Add($"phone-login:{phone}:{verificationCode}");
    public void SendChangePassword(string user, string password, string newPassword, string level2Password, string verificationCode) => Calls.Add($"change-password:{user}:{password}:{newPassword}:{level2Password}:{verificationCode}");
    public void SendChangePhone(string user, string password, string quiz, string answer, string phone, string verificationCode) => Calls.Add($"change-phone:{user}:{password}:{quiz}:{answer}:{phone}:{verificationCode}");
    public void SendGetPasswordBack(string user, string quiz, string answer) => Calls.Add($"password-recovery:{user}:{quiz}:{answer}");
    public void SendGetPasswordBackPhone(string user, string phone, string verificationCode) => Calls.Add($"password-recovery-phone:{user}:{phone}:{verificationCode}");
    public void SendRealName(string name, string identityNumber) => Calls.Add($"real-name:{name}:{identityNumber}");
    public void SendRegister(SerialRegistration registration) { Registration = registration; Calls.Add($"register:{registration.Account}"); }
    public void ClearCalls() { Calls.Clear(); LastFocus = null; SelectedAll = null; }
}
