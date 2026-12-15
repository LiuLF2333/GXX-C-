using GameOfGeeM2.CSharp.Client;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var items = new List<string> { "one", "中文", "" };
Check(NGItemEditText.GetText(items) == "one\r\n中文\r\n\r\n", "Delphi TStrings.Text encoding");
var accepted = new FakeHost(true, "alpha\nbeta\n");
Check(NGItemEditText.ShowFrmNGItemEdit(items, accepted), "accepted result");
Check(accepted.Initial == "one\r\n中文\r\n\r\n", "dialog initial text");
Check(items.SequenceEqual(new[] { "alpha", "beta" }), "accepted writeback and newline normalization");
var original = new List<string> { "keep", "as-is" };
Check(!NGItemEditText.ShowFrmNGItemEdit(original, new FakeHost(false, "discarded")), "cancel result");
Check(original.SequenceEqual(new[] { "keep", "as-is" }), "cancel must not mutate caller list");
Check(NGItemEditText.SetText("a\r\nb\n\nc\r") .SequenceEqual(new[] { "a", "b", "", "c" }), "mixed line separators");
var emptyItem = NGItemEditText.SetText(NGItemEditText.GetText(new[] { "" }));
Check(emptyItem.Count == 1 && emptyItem[0] == "", "empty item round trip");

using var form = new FrmNGItemEdit("seed");
Check(form.FormBorderStyle == FormBorderStyle.FixedDialog, "fixed dialog");
Check(form.ClientSize.Width == 449 && form.ClientSize.Height == 308, "DFM dimensions");
Check(form.Controls.OfType<TextBox>().Single().Multiline, "multiline memo");
Check(form.Controls.OfType<TextBox>().Single().ScrollBars == ScrollBars.Vertical, "vertical scrolling");
Check(form.Controls.OfType<Button>().Single().DialogResult == DialogResult.OK, "modal OK button");
Console.WriteLine("uFrmNGItemEdit compatibility checks passed.");

sealed class FakeHost(bool accepted, string editedText) : INGItemEditDialogHost
{
    public string? Initial { get; private set; }
    public (bool Accepted, string EditedText) Edit(string initialText)
    {
        Initial = initialText;
        return (accepted, editedText);
    }
}
