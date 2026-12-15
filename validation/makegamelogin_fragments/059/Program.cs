using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var form = new FakeFormState
{
    ButtonEnabled = false,
    LoginGateKey = "unchanged",
    AppDirectory = @"C:\Game\",
    Messages = 0,
    Errors = 0
};

TFrmMain_btnNewLoginGateKeyClick.Handle(form);
AssertUnchanged(form, "form sender");

TFrmMain_btnNewLoginGateKeyClick.Handle(null);
AssertUnchanged(form, "null sender has no captured-form effects");

Console.WriteLine("MakeGameLogin fragment 059 nullsub behavior passed.");

static void AssertUnchanged(FakeFormState form, string scenario)
{
    if (form.ButtonEnabled || form.LoginGateKey != "unchanged" || form.AppDirectory != @"C:\Game\" ||
        form.Messages != 0 || form.Errors != 0)
        throw new InvalidOperationException($"The native nullsub must have no side effects ({scenario}).");
}

sealed class FakeFormState
{
    public bool ButtonEnabled { get; set; }
    public string LoginGateKey { get; set; } = string.Empty;
    public string AppDirectory { get; set; } = string.Empty;
    public int Messages { get; set; }
    public int Errors { get; set; }
}
