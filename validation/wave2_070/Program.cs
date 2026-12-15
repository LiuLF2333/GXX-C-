using GameOfGeeM2.CSharp.MicroServer;

Check(ProtectFileNameValidation.TryValidate("NewopUI.pak", out var error) && error.Length == 0, "pak accepted");
Check(ProtectFileNameValidation.TryValidate("  archive.WZL \t", out error), "trimmed extension is case-insensitive");
Check(!ProtectFileNameValidation.TryValidate("   ", out error) && error == "文件名不能为空", "empty name rejected");
Check(!ProtectFileNameValidation.TryValidate("archive", out error) && error == "未指定文件扩展名", "missing extension rejected");
Check(!ProtectFileNameValidation.TryValidate("archive.zip", out error) && error == "文件扩展名必须是.pak或.wzl", "unsupported extension rejected");
Check(!ProtectFileNameValidation.TryValidate("folder.name/file", out error) && error == "未指定文件扩展名", "extension checked after final path separator");

var host = new FakeHost { ModalResult = System.Windows.Forms.DialogResult.OK };
var fileName = "  images.pak  ";
Check(AddProtectFileForm.TryPrompt(ref fileName, host), "accepted modal returns true");
Check(fileName == "  images.pak  ", "modal wrapper writes original untrimmed edit text");
Check(host.Dialog is { ClientSize.Width: 343, ClientSize.Height: 128, FormBorderStyle: System.Windows.Forms.FormBorderStyle.FixedDialog }, "recovered form geometry");

host.ModalResult = System.Windows.Forms.DialogResult.Cancel;
fileName = "keep.me";
Check(!AddProtectFileForm.TryPrompt(ref fileName, host) && fileName == "keep.me", "cancel does not write back");

var liveHost = new FakeHost { ModalResult = System.Windows.Forms.DialogResult.None };
using (var form = new AddProtectFileForm(liveHost))
{
    form.FileNameText = "folder/test.pak";
    Check(form.TryAcceptInput() && form.DialogResult == System.Windows.Forms.DialogResult.OK, "path is permitted when extension is supported");
    form.FileNameText = "file.txt";
    Check(!form.TryAcceptInput() && liveHost.Messages[^1] == "文件扩展名必须是.pak或.wzl|提示", "invalid edit keeps dialog open and shows message");
}

Console.WriteLine("Add protect file dialog compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {name}");
}

sealed class FakeHost : IAddProtectFileDialogHost
{
    public System.Windows.Forms.DialogResult ModalResult { get; set; }
    public System.Windows.Forms.Form? Dialog { get; private set; }
    public List<string> Messages { get; } = [];
    public System.Windows.Forms.DialogResult ShowModal(System.Windows.Forms.Form dialog)
    {
        Dialog = dialog;
        return ModalResult;
    }
    public void ShowValidationMessage(string message, string caption) => Messages.Add($"{message}|{caption}");
}
