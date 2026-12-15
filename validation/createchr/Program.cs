using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
using var host = new FakeHost();
using var form = new TFrmCreateChr(host);
Assert(form.ClientSize.Width == 250 && form.ClientSize.Height == 130, "DFM client size");
Assert(form.EdUserId.TabIndex == 0 && form.EdChrName.TabIndex == 1 && form.EditSelectID.TabIndex == 4, "DFM tab order");
Assert(form.EditSelectID.Text == "0", "DFM select ID default");

host.Modal = dialog =>
{
    var input = (TFrmCreateChr)dialog;
    input.EdUserId.Text = "  account  ";
    input.EdChrName.Text = "  hero  ";
    input.EditSelectID.Text = "  $2A  ";
    return DialogResult.OK;
};
Assert(form.IncputChrInfo(), "valid dialog result");
Assert(form.sUserId == "account" && form.sChrName == "hero" && form.nSelectID == 42, "trimmed submission and hex select ID");
Assert(host.ErrorCount == 0, "no warning for valid ID");

host.Modal = dialog =>
{
    var input = (TFrmCreateChr)dialog;
    input.EdUserId.Text = "user2";
    input.EdChrName.Text = "hero2";
    input.EditSelectID.Text = "-1";
    return DialogResult.OK;
};
Assert(!form.IncputChrInfo(), "negative select ID rejected");
Assert(form.sUserId == "user2" && form.sChrName == "hero2" && form.nSelectID == -1, "source outputs set before invalid-ID check");
Assert(host.ErrorCount == 1 && host.LastMessage == "选择ID输入不正确！！！" && host.LastCaption == "确认信息", "warning message");

host.Modal = _ => DialogResult.Cancel;
form.sUserId = "preexisting";
form.sChrName = "preexisting-name";
form.nSelectID = 123;
Assert(!form.IncputChrInfo(), "cancel result");
Assert(form.sUserId == string.Empty && form.sChrName == string.Empty, "IncputChrInfo clears text outputs before modal");
Assert(form.nSelectID == 123, "IncputChrInfo leaves select ID unchanged on cancel");

Assert(TFrmCreateChr.ParseDelphiInt32OrDefault("$FF", -1) == 255, "Delphi dollar-hex parse");
Assert(TFrmCreateChr.ParseDelphiInt32OrDefault("0x10", -1) == 16, "hex prefix parse");
Assert(TFrmCreateChr.ParseDelphiInt32OrDefault("-2147483648", 7) == int.MinValue, "minimum signed integer");
Assert(TFrmCreateChr.ParseDelphiInt32OrDefault("2147483648", -1) == -1, "positive overflow fallback");
Assert(TFrmCreateChr.ParseDelphiInt32OrDefault("12x", 9) == 9, "malformed input fallback");
Console.WriteLine("CreateChr modal, trimming, ID parsing, and validation checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

internal sealed class FakeHost : ICreateChrHost, IDisposable
{
    public Func<Form, DialogResult> Modal { get; set; } = _ => DialogResult.Cancel;
    public int ErrorCount { get; private set; }
    public string? LastMessage { get; private set; }
    public string? LastCaption { get; private set; }
    public DialogResult ShowModal(Form form) => Modal(form);
    public void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption)
    {
        ErrorCount++;
        LastMessage = message;
        LastCaption = caption;
    }
    public void Dispose() { }
}

