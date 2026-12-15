using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

using var form = new TfrmTXTEditor();
var editor = form.ScriptEditor;
var menu = editor.ContextMenuStrip ?? throw new InvalidOperationException("Editor context menu was not created.");

editor.Text = "; already commented";
editor.Modified = false;
editor.Select(0, editor.TextLength);
menu.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "注释选中行").PerformClick();
Check(editor.Text == "; already commented" && !editor.Modified,
    "commenting an already commented line does not mark the document modified");

editor.Text = ";";
editor.Modified = false;
editor.Select(0, editor.TextLength);
menu.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "取消注释").PerformClick();
Check(editor.Text == ";" && !editor.Modified,
    "uncommenting a line containing only comment whitespace leaves document unmodified");

editor.Text = "command";
editor.Modified = false;
editor.Select(0, editor.TextLength);
menu.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "注释选中行").PerformClick();
Check(editor.Text == "; command" && editor.Modified,
    "commenting a script command changes the text and marks it modified");

editor.Text = "; command";
editor.Modified = false;
editor.Select(0, editor.TextLength);
menu.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "取消注释").PerformClick();
Check(editor.Text == "command" && editor.Modified,
    "uncommenting a script command changes the text and marks it modified");

Console.WriteLine("fTxtEditor note modified-state checks passed.");
