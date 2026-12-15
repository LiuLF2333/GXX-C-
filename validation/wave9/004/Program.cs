using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
using var dialog = new CreateIdDialog();

Check(!dialog.PasswordTextBox.UseSystemPasswordChar,
    "Delphi CreateId.dfm uses a plain TEdit for the password field");
Check(ReferenceEquals(dialog.AcceptButton, dialog.Controls.OfType<Button>().Single(button => button.DialogResult == DialogResult.OK)),
    "the OK button is the dialog's default action");
Check(ReferenceEquals(dialog.CancelButton, dialog.Controls.OfType<Button>().Single(button => button.DialogResult == DialogResult.Cancel)),
    "the Cancel button remains the dialog's cancel action");

dialog.ShowInTaskbar = false;
dialog.Show();
dialog.FormShow(dialog, EventArgs.Empty);
Check(dialog.ActiveControl == dialog.IdTextBox,
    "FormShow focuses the identifier field");
dialog.Hide();

Console.WriteLine("Wave9/004 CreateId production dialog checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
