using System.Windows.Forms;
using GameOfGeeM2.CSharp.MicroServer;

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

var cases = new (string Input, bool Accepted, string Error)[]
{
    (" \t\r\n", false, "文件名不能为空"),
    ("archive", false, "未指定文件扩展名"),
    ("archive.zip", false, "文件扩展名必须是.pak或.wzl"),
    ("folder.name/file", false, "未指定文件扩展名"),
    (" archive.PAK \t", true, ""),
    ("folder\\name.WzL", true, "")
};

foreach (var test in cases)
{
    var host = new RecordingHost();
    using var dialog = new AddProtectFileForm(host, test.Input);
    Check(dialog.FileNameText == test.Input, "construction preserves the caller's untrimmed text");
    bool accepted = dialog.TryAcceptInput();
    Check(accepted == test.Accepted, $"acceptance for [{test.Input}]");
    if (test.Accepted)
    {
        Check(dialog.DialogResult == DialogResult.OK, "valid btnOK path sets mrOk");
        Check(host.Messages.Count == 0, "valid path does not show a validation message");
    }
    else
    {
        Check(dialog.DialogResult == DialogResult.None, "invalid btnOK path leaves the modal dialog open");
        Check(host.Messages.SequenceEqual(new[] { (test.Error, "提示") }), "invalid path shows exactly the source message and caption");
    }
}

// Method_757050's modal wrapper only writes the edited text back on mrOk.
string acceptedName = "  selected.WZL  ";
var acceptHost = new RecordingHost
{
    OnShowModal = dialog =>
    {
        var form = (AddProtectFileForm)dialog;
        Check(form.TryAcceptInput(), "modal OK handler accepts a valid filename");
        return form.DialogResult;
    }
};
Check(AddProtectFileForm.TryPrompt(ref acceptedName, acceptHost), "mrOk returns true from the helper");
Check(acceptedName == "  selected.WZL  ", "valid helper path writes back the original, untrimmed edit text");
Check(acceptHost.ShowModalCount == 1, "helper displays exactly one modal form");

string canceledName = "keep.pak";
var cancelHost = new RecordingHost { OnShowModal = _ => DialogResult.Cancel };
Check(!AddProtectFileForm.TryPrompt(ref canceledName, cancelHost), "cancel returns false");
Check(canceledName == "keep.pak", "cancel leaves the caller's var parameter unchanged");

var throwingHost = new RecordingHost { MessageException = new InvalidOperationException("message host failed") };
using (var throwingDialog = new AddProtectFileForm(throwingHost, " "))
{
    bool propagated = false;
    try { throwingDialog.TryAcceptInput(); }
    catch (InvalidOperationException ex) when (ex.Message == "message host failed") { propagated = true; }
    Check(propagated, "message-host exceptions propagate from btnOKClick's validation path");
    Check(throwingDialog.DialogResult == DialogResult.None, "message failure does not accept the form");
}

Console.WriteLine("TFrmAddProtectFile.btnOKClick differential checks passed.");

sealed class RecordingHost : IAddProtectFileDialogHost
{
    public List<(string Message, string Caption)> Messages { get; } = [];
    public int ShowModalCount { get; private set; }
    public Func<Form, DialogResult>? OnShowModal { get; init; }
    public Exception? MessageException { get; init; }

    public DialogResult ShowModal(Form dialog)
    {
        ShowModalCount++;
        return OnShowModal?.Invoke(dialog) ?? DialogResult.Cancel;
    }

    public void ShowValidationMessage(string message, string caption)
    {
        if (MessageException is not null) throw MessageException;
        Messages.Add((message, caption));
    }
}
