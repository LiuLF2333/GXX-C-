using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string dfmPath = Path.Combine(AppContext.BaseDirectory, "uFrmIntegration.dfm");
string dfm = File.ReadAllText(dfmPath, Encoding.Default);
int okStart = dfm.IndexOf("object btnOK: TButton", StringComparison.OrdinalIgnoreCase);
Check(okStart >= 0, "DFM declares btnOK");
int okEnd = dfm.IndexOf("end", okStart, StringComparison.OrdinalIgnoreCase);
Check(okEnd > okStart, "btnOK DFM object has an end marker");
string okObject = dfm[okStart..okEnd];
Check(!okObject.Contains("Default = True", StringComparison.OrdinalIgnoreCase),
    "Delphi does not mark btnOK as the default Enter button");

using var form = new TFrmIntegration();
Check(form.AcceptButton is null, "Enter must not be mapped to btnOK");
Check(ReferenceEquals(form.CancelButton, form.btnCancel), "Escape remains mapped to the DFM Cancel button");
Check(form.btnOK.DialogResult == System.Windows.Forms.DialogResult.None,
    "OK only completes the dialog through its Click handler after persistence");

Console.WriteLine("uFrmIntegration Enter/Escape DFM parity checks passed.");
