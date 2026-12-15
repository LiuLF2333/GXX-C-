using GameOfGeeM2.CSharp.ClientHge.DxComponent;

using var edit = new DxEdit();
edit.Text = "abcd";
edit.SelStart = 1;
edit.SelLength = 2;
edit.PasswordChar = '*';
Check(edit.PlainText == "abcd", "PasswordChar must preserve the stored text");
Check(edit.SelText == "**", "SelText follows Delphi GetText masking semantics");
edit.PasswordChar = '\0';

// Delphi inserts the complete replacement, then SetText applies MaxLength by
// ACP byte count to the resulting full string. This matters for middle edits.
edit.Text = "abcd";
edit.MaxLength = 4;
edit.SelStart = 1;
edit.SelLength = 1;
edit.SelText = "XY";
Check(edit.PlainText == "aXYc", "middle replacement truncates the resulting full text");

Console.WriteLine("DxEdit parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
