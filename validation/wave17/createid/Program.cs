using System.Windows.Forms;
using System.Drawing;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
using var dialog = new CreateIdDialog();

Assert(dialog.ClientSize == new Size(237, 135), "DFM client size");
Assert(dialog.Text == "新建帐号", "DFM form caption");
Assert(dialog.Font.Name == "宋体" && Math.Abs(dialog.Font.SizeInPoints - 9F) < 0.01F, "DFM font");
Assert(dialog.FormBorderStyle == FormBorderStyle.FixedSingle, "DFM fixed border");
Assert(dialog.MinimizeBox && !dialog.MaximizeBox, "DFM border icons");
Assert(dialog.Controls.Find("Label1", false).Single().Text == "帐号:", "ID label caption");
Assert(dialog.Controls.Find("Label2", false).Single().Text == "密码:", "password label caption");
Assert(dialog.IdTextBox.Name == "EdId" && dialog.IdTextBox.TabIndex == 0, "ID edit identity and tab order");
Assert(dialog.IdTextBox.Location == new Point(60, 22) && dialog.IdTextBox.Size == new Size(149, 20), $"ID edit geometry: {dialog.IdTextBox.Location} {dialog.IdTextBox.Size}");
Assert(dialog.PasswordTextBox.Name == "EdPasswd" && dialog.PasswordTextBox.TabIndex == 1, "password edit identity and tab order");
Assert(dialog.PasswordTextBox.Location == new Point(60, 51) && dialog.PasswordTextBox.Size == new Size(149, 20), "password edit geometry");
Assert(dialog.AcceptButton is Button { DialogResult: DialogResult.OK, Text: "确定(&O)" }, "OK modal result and caption");
Assert(dialog.AcceptButton is Button { Name: "BitBtn1", Location: { X: 19, Y: 88 }, Size: { Width: 92, Height: 27 } }, "OK button identity and geometry");
Assert(dialog.CancelButton is Button { Name: "BitBtn2", DialogResult: DialogResult.Cancel, Location: { X: 124, Y: 88 }, Size: { Width: 92, Height: 27 } }, "Cancel button identity, result, and geometry");
Assert(dialog.IdTextBox.TabIndex < dialog.PasswordTextBox.TabIndex, "ID field receives focus first");

Console.WriteLine("CreateId DFM dialog layout and modal-result checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
