using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost();
var renderer = new FakeRenderer();
var edit = new TDxImageEdit(host, renderer) { Width = 80 };
edit.SetText("ab{icon/42}cd");
Assert(edit.Text == "ab{icon/42}cd", "serialized item survives token parse");
Assert(edit.DisplayText == "abiconcd", "display text removes item syntax");
Assert(edit.SelectionPosToRealPos(2) == 2, "visible offset before item maps to serialized boundary");
Assert(edit.SelectionPosToRealPos(6) == 11, "visible offset after item maps to serialized boundary");

edit.SetCaretForTest(2);
edit.MoveRight();
Assert(edit.Selection.EndPos == 6, "right arrow skips complete image token");
edit.MoveLeft();
Assert(edit.Selection.EndPos == 2, "left arrow skips complete image token");
edit.SetCaretForTest(6);
edit.Backspace();
Assert(edit.Text == "abcd" && edit.Selection.EndPos == 2, "backspace removes previous image token as a unit");

edit.SetText("ab{icon/42}cd");
edit.SetSelectionForTest(2, 6);
Assert(edit.SelText == "icon", "selection text uses visible text");
edit.CutText();
Assert(edit.Text == "abcd" && host.Clipboard == "icon", "cut removes serialized token and copies its display label");

edit.SetText("123");
edit.ValueKind = DxImageEditValueKind.Integer;
edit.SetCaretForTest(3);
edit.TypeCharacter('\t');
Assert(host.TabTransitions == 1 && host.LastTabSelectAll, "tab navigation delegates visible sibling ordering to host");
edit.TypeCharacter('x');
Assert(edit.Text == "123", "integer typing rejects non-digits");
host.Clipboard = "x7中";
edit.AllowPaste = true;
edit.PasteText();
Assert(edit.Text == "123x7", "paste retains source behavior: integer mode is not digit-filtered and >255 chars are stripped");

edit.SetText("a");
edit.MaxLength = 2;
edit.TypeCharacter('b');
edit.TypeCharacter('c');
Assert(edit.Text.Length <= 2, "maximum visible length bounds subsequent text");

edit.MaxLength = 0;
for (int i = 0; i < 110; i++) edit.SetText(i.ToString());
Assert(edit.HistoryCount <= 100, "history remains capped at 100 entries");
edit.Undo();
Assert(edit.Text == "108", "undo restores serialized text from newest history snapshot");

edit.SetText("ab");
edit.AllowSelect = true;
edit.SelectAll();
edit.SetFocused(true);
edit.DragSelectFromMouse(100, 40);
Assert(edit.ViewPos > 0, "dragging beyond the right edge scrolls view");

Console.WriteLine("DxImageEdit interaction checks passed.");

static class EditTestExtensions
{
    public static void SetCaretForTest(this TDxImageEdit edit, int position)
    {
        edit.SetSelectionRange(position, position);
    }

    public static void SetSelectionForTest(this TDxImageEdit edit, int start, int end)
    {
        edit.SetSelectionRange(start, end);
    }
}

sealed class FakeRenderer : IDxImageEditRenderer
{
    public int TextWidth(string text) => text.Length * 8;
    public void Invalidate() { }
}

sealed class FakeHost : IDxImageEditHost
{
    public string Clipboard { get; set; } = string.Empty;
    public int TabTransitions { get; private set; }
    public bool LastTabSelectAll { get; private set; }
    public IReadOnlyList<DxImageEditToken> ParseTokens(string serializedText) => DxImageEditTokenParser.Parse(serializedText);
    public string ReadClipboardText() => Clipboard;
    public void WriteClipboardText(string text) => Clipboard = text;
    public void OnChange(TDxImageEdit edit) { }
    public void Focus(TDxImageEdit edit) { }
    public bool FocusNextEdit(TDxImageEdit edit, bool selectAllNext)
    {
        TabTransitions++;
        LastTabSelectAll = selectAllNext;
        return true;
    }
}
