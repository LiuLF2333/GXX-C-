using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
using var form = new TFrmCreateChr(new FakeHost());
var selectionLabel = form.Controls.OfType<Label>().Single(label => label.Text == "选择ID:");
Check(selectionLabel.Left == 18 && selectionLabel.Top == 66 && selectionLabel.Width == 42 && selectionLabel.Height == 16,
    "selection label matches DFM bounds");
Console.WriteLine("CreateChr selection label DFM bounds passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

internal sealed class FakeHost : ICreateChrHost
{
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
    public void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption) { }
}
