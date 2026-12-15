using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new ValidationHost();
var ui = new TSerialWindowsIdentity(host);
string[] verificationFields = ["DEditPhone_", "DEdChgBindPhone_", "DEdGetPwdBackPhone", "DEdBindPhone"];

foreach (var field in verificationFields)
{
    host.Clear();
    host.SetText(field, "13800138000");
    ui.RequestPhoneVerification(field);
    Check(host.VerificationRequests.SequenceEqual(["13800138000"]), $"valid verification phone request for {field}");
    Check(host.LastFocus is null && host.LastSelection is null && host.Messages.Count == 0, $"valid phone has no validation side effects for {field}");

    host.Clear();
    host.SetText(field, "1380013800x");
    ui.RequestPhoneVerification(field);
    Check(host.VerificationRequests.Count == 0, $"invalid verification phone does not send for {field}");
    Check(host.Messages.SequenceEqual(["请输入正确的手机号码..."]), $"invalid verification phone warning for {field}");
    Check(host.LastFocus == field && host.LastSelection == field, $"invalid verification phone focuses/selects source edit for {field}");
}

host.Clear();
host.LoginMode = SerialLoginMode.Normal;
host.UsesNewLoginDialog = true;
host.UserCenterLoginDialogVisible = true;
ui.OpenBindPhoneDialog();
Check(host.IsVisible("DNewLoginDlg") && host.IsVisible("DBindPhone") && !host.IsVisible("DNewLogin"), "bind phone navigation visibility");
Check(host.LastFocus == "DEdBindPhone", "bind phone entry focus");
ui.CloseBindPhoneDialog();
Check(!host.IsVisible("DBindPhone"), "bind phone closes without closing parent");

host.Clear();
ui.OpenRealNameDialog();
Check(host.IsVisible("DNewLoginDlg") && host.IsVisible("DRealNameDlg") && !host.IsVisible("DNewLogin"), "real-name dialog navigation");
Check(host.LastFocus == "DEdRealName", "real-name entry focus");

host.Clear();
host.LoginMode = SerialLoginMode.Normal;
host.UsesNewLoginDialog = false;
ui.OpenRegistrationDialog();
Check(host.IsVisible("DNewLoginDlg") && host.IsVisible("DRegAccount") && !host.IsVisible("DNewLogin"), "registration opens in new login dialog container");
ui.CloseRegistrationDialog();
Check(!host.IsVisible("DRegAccount") && host.IsVisible("DNewLoginDlg"), "registration closes while parent remains open");

Console.WriteLine("SerialWindows remaining identity boundary checks passed.");

sealed class ValidationHost : ISerialWindowsIdentityHost
{
    private readonly Dictionary<string, string> _text = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _visible = new(StringComparer.Ordinal);
    public SerialLoginMode LoginMode { get; set; }
    public bool UsesNewLoginDialog { get; set; }
    public bool UserCenterLoginDialogVisible { get; set; }
    public List<string> VerificationRequests { get; } = [];
    public List<string> Messages { get; } = [];
    public string? LastFocus { get; private set; }
    public string? LastSelection { get; private set; }
    public string Text(string controlName) => _text.GetValueOrDefault(controlName, string.Empty);
    public bool IsVisible(string controlName) => _visible.GetValueOrDefault(controlName);
    public void SetText(string controlName, string value) => _text[controlName] = value;
    public void SetVisible(string controlName, bool visible) => _visible[controlName] = visible;
    public void SetEnabled(string controlName, bool enabled) { }
    public void SetFocus(string controlName) => LastFocus = controlName;
    public void SelectAll(string controlName) => LastSelection = controlName;
    public void InitializeUserCenterLoginDialog() { }
    public void ShowMessage(string message) => Messages.Add(message);
    public void SendGetVerification(string phone) => VerificationRequests.Add(phone);
    public void SendBindPhone(string phone, string verificationCode) { }
    public void SendLoginPhone(string phone, string verificationCode) { }
    public void SendChangePassword(string user, string password, string newPassword, string level2Password, string verificationCode) { }
    public void SendChangePhone(string user, string password, string quiz, string answer, string phone, string verificationCode) { }
    public void SendGetPasswordBack(string user, string quiz, string answer) { }
    public void SendGetPasswordBackPhone(string user, string phone, string verificationCode) { }
    public void SendRealName(string name, string identityNumber) { }
    public void SendRegister(SerialRegistration registration) { }
    public void Clear()
    {
        VerificationRequests.Clear();
        Messages.Clear();
        LastFocus = null;
        LastSelection = null;
    }
}
