using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

ApplicationConfiguration.Initialize();
using var host = new FakeHost();
using var form = new TFrmCreateChr(host);

Check(Wave9_003_CreateChrInputPolicy.Trim("\0 \tuser\r\n") == "user",
    "Delphi Trim removes edge control and ASCII space code units");
Check(Wave9_003_CreateChrInputPolicy.Trim("\u00A0hero\u00A0") == "\u00A0hero\u00A0",
    "Delphi Trim retains no-break spaces");
Check(Wave9_003_CreateChrInputPolicy.Trim("\u2003hero\u2003") == "\u2003hero\u2003",
    "Delphi Trim retains Unicode em spaces");
Check(Wave9_003_CreateChrInputPolicy.Trim(" \r\n\0") == string.Empty,
    "all code units through U+0020 trim to empty");
Check(Wave9_003_CreateChrInputPolicy.Trim(null) == string.Empty,
    "nil Delphi string maps to empty managed text");
Check(TFrmCreateChr.ParseDelphiInt32OrDefault("x2A", -1) == 42,
    "StrToIntDef accepts Delphi's bare x hexadecimal prefix");
Check(TFrmCreateChr.ParseDelphiInt32OrDefault("$80000000", -1) == int.MinValue
    && TFrmCreateChr.ParseDelphiInt32OrDefault("$FFFFFFFF", -1) == -1
    && TFrmCreateChr.ParseDelphiInt32OrDefault("-$FFFFFFFF", -1) == 1,
    "hexadecimal inputs preserve Delphi's signed 32-bit bit-pattern conversion");
Check(TFrmCreateChr.ParseDelphiInt32OrDefault("0$2A", -1) == -1,
    "Delphi rejects the 0-dollar hexadecimal prefix");

host.Modal = dialog =>
{
    var input = (TFrmCreateChr)dialog;
    input.EdUserId.Text = "\u00A0account\u00A0";
    input.EdChrName.Text = "\u2003hero\u2003";
    input.EditSelectID.Text = " \u00A0$2A\u00A0 ";
    return DialogResult.OK;
};
Check(!form.IncputChrInfo(), "retained NBSP makes selection input invalid in the actual dialog");
Check(form.sUserId == "\u00A0account\u00A0" && form.sChrName == "\u2003hero\u2003",
    "actual dialog preserves Unicode whitespace that Delphi Trim preserves");
Check(form.nSelectID == -1, "actual dialog passes Delphi-trimmed selection text to StrToIntDef equivalent");
Check(host.ErrorCount == 1, "invalid retained NBSP shows the original warning once");

host.Modal = dialog =>
{
    var input = (TFrmCreateChr)dialog;
    input.EdUserId.Text = " \taccount\r\n";
    input.EdChrName.Text = "\0 hero \0";
    input.EditSelectID.Text = " \t$2A\r\n";
    return DialogResult.OK;
};
Check(form.IncputChrInfo(), "dialog accepts values with Delphi-trimmable edge code units");
Check(form.sUserId == "account" && form.sChrName == "hero" && form.nSelectID == 42,
    "actual dialog returns Delphi-trimmed values and parses the selected ID");
Check(host.ErrorCount == 1, "valid trimmed selection does not show a warning");

host.Modal = dialog =>
{
    var input = (TFrmCreateChr)dialog;
    input.EdUserId.Text = "account";
    input.EdChrName.Text = "hero";
    input.EditSelectID.Text = "x2A";
    return DialogResult.OK;
};
Check(form.IncputChrInfo() && form.nSelectID == 42,
    "production CreateChr dialog accepts Delphi's bare x hexadecimal ID");
Check(host.ErrorCount == 1, "production bare-x ID does not show a warning");

Console.WriteLine("Wave9/003 CreateChr production Trim checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

internal sealed class FakeHost : ICreateChrHost, IDisposable
{
    public Func<Form, DialogResult> Modal { get; set; } = _ => DialogResult.Cancel;
    public int ErrorCount { get; private set; }
    public DialogResult ShowModal(Form form) => Modal(form);
    public void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption) => ErrorCount++;
    public void Dispose() { }
}
