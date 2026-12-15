using System.Windows.Forms;
using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var edit = new TextBox { Text = "*.wzl" };
int textChanged = 0;
edit.TextChanged += (_, _) => textChanged++;
ushort key = Wave7_007_EscapeFilterClearPolicy.EscapeKey;
Wave7_007_EscapeFilterClearPolicy.HandleKeyDown(key, edit);
Check(edit.Text == string.Empty, "Escape clears the sender filter edit");
Check(textChanged == 1, "TEdit.Clear semantics raise the normal text-change notification once");
Check(key == Wave7_007_EscapeFilterClearPolicy.EscapeKey, "the source handler does not rewrite the key");

using var other = new TextBox { Text = "keep" };
int otherChanged = 0;
other.TextChanged += (_, _) => otherChanged++;
Wave7_007_EscapeFilterClearPolicy.HandleKeyDown(0x41, other);
Check(other.Text == "keep" && otherChanged == 0, "non-Escape keys leave the sender unchanged");

// The Delphi cast is evaluated only after the Escape comparison.
Wave7_007_EscapeFilterClearPolicy.HandleKeyDown(0x41, new object());
bool invalidCastPropagated = false;
try { Wave7_007_EscapeFilterClearPolicy.HandleKeyDown(0x1B, new object()); }
catch (InvalidCastException) { invalidCastPropagated = true; }
Check(invalidCastPropagated, "Escape preserves the sender-as-TEdit cast failure");

Console.WriteLine("Wave7_007 Escape filter clear checks passed.");
