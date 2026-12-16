using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMoney.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMoney.dfm"));
string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMoney.cs"));
Check(!Regex.IsMatch(pascal, @"\b(?:procedure|function)\s+TFrmCustomMoney\."),
    "Delphi custom-money form has no event handlers or business methods");
Check(dfm.Contains("Caption = 'FrmCustomMoney'", StringComparison.Ordinal) &&
      dfm.Contains("Left = 0", StringComparison.Ordinal) && dfm.Contains("Top = 0", StringComparison.Ordinal) &&
      dfm.Contains("ClientHeight = 299", StringComparison.Ordinal) &&
      dfm.Contains("ClientWidth = 635", StringComparison.Ordinal) &&
      dfm.Contains("Color = clBtnFace", StringComparison.Ordinal) &&
      dfm.Contains("Font.Color = clWindowText", StringComparison.Ordinal) &&
      dfm.Contains("Font.Height = -11", StringComparison.Ordinal) &&
      dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal) &&
      dfm.Contains("PixelsPerInch = 96", StringComparison.Ordinal),
    "Delphi DFM declares the empty form identity, size, colors, font, and DPI");
Check(port.Contains("ClientSize = new Size(635, 299)", StringComparison.Ordinal) &&
      port.Contains("BackColor = SystemColors.Control", StringComparison.Ordinal) &&
      port.Contains("ForeColor = SystemColors.WindowText", StringComparison.Ordinal) &&
      port.Contains("Font = new Font(\"Tahoma\", 8.25f", StringComparison.Ordinal) &&
      port.Contains("StartPosition = FormStartPosition.Manual", StringComparison.Ordinal),
    "C# form source maps DFM size, system colors, 96-DPI Tahoma font, and origin positioning");

ApplicationConfiguration.Initialize();
using var form = new FrmCustomMoney();
Check(form.Name == "FrmCustomMoney" && form.Text == "FrmCustomMoney" &&
      form.ClientSize == new Size(635, 299) && form.Location == Point.Empty,
    "C# form matches the Delphi DFM identity, client size, and initial origin");
Check(form.BackColor == SystemColors.Control && form.ForeColor == SystemColors.WindowText &&
      form.Font.Name == "Tahoma" && form.Font.Size == 8.25f && form.Controls.Count == 0,
    "C# form matches the Delphi default colors, font, and empty control collection");

Console.WriteLine("Custom-money Delphi form parity checks passed.");
