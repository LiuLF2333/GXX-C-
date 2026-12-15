using System.Windows.Forms;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

var edit = new TestDxEdit { Text = "abcd" };
edit.SelStart = 3;
edit.SendControlD();
Check(edit.PlainText == "abd", "Ctrl+D deletes the character before the caret");
Check(edit.SelStart == 2 && edit.SelLength == 0, "Ctrl+D leaves the caret at the deletion point");

edit.Text = "abcd";
edit.SelStart = 1;
edit.SelLength = 2;
edit.SendControlD();
Check(edit.PlainText == "ad", "Ctrl+D deletes the selected text");
Check(edit.SelStart == 1 && edit.SelLength == 0, "Ctrl+D collapses the selection at its start");

edit.Text = "abcd";
edit.SelStart = 0;
edit.SendControlD();
Check(edit.PlainText == "abcd", "Ctrl+D at the start of the text is a no-op");

edit.Text = "abcd";
edit.SelStart = 3;
edit.ReadOnly = true;
edit.SendControlD();
Check(edit.PlainText == "abcd", "Ctrl+D respects the read-only setting");
edit.Dispose();

// Delphi's ANSI strings use the Windows system ACP, not the process culture.
// Force a contrasting culture so this regression catches culture-derived codepages.
var originalCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    using var encodedEdit = new TestDxEdit();
    encodedEdit.Text = "中";
    int systemCodePage = checked((int)NativeAnsi.GetACP());
    Encoding systemAnsi = Encoding.GetEncoding(systemCodePage,
        EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    Check(systemAnsi.GetByteCount(encodedEdit.PlainText) > 1,
        "fixture character requires multiple system-ACP bytes");
    encodedEdit.MaxLength = 1;
    Check(encodedEdit.PlainText.Length == 0,
        "a character not representable within one system-ACP byte is truncated");
}
finally { CultureInfo.CurrentCulture = originalCulture; }

Console.WriteLine("DxEdit Ctrl+D and system-ACP checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestDxEdit : DxEdit
{
    public void SendControlD() => OnKeyDown(new KeyEventArgs(Keys.Control | Keys.D));
}

static partial class NativeAnsi
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
