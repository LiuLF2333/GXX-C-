using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var dialog = new FakeDialog { NextResult = false, FileName = "C:\\new\\cursor.ani" };
var handler = new TFrmMainEdtGameDefCursorButtonClick(dialog);
var target = new FakeTarget { Text = "old.cur" };

handler.Handle(target);
Check(dialog.Filter == "光标文件(*.ani; *.cur)|*.ani;*.cur", "exact filter is installed");
Check(dialog.ExecuteCount == 1 && target.Text == "old.cur", "cancel leaves the sender text unchanged");

dialog.NextResult = true;
handler.Handle(target);
Check(target.Text == "C:\\new\\cursor.ani", "success assigns selected dialog path to sender");
Check(dialog.FilterSetCount == 2 && dialog.ExecuteCount == 2, "filter is set before each execution");

dialog.NextResult = false;
handler.Handle(new object());
Check(dialog.ExecuteCount == 3, "cancel does not cast or reject a non-target sender");

dialog.NextResult = true;
bool castFailed = false;
try { handler.Handle(new object()); }
catch (InvalidCastException) { castFailed = true; }
Check(castFailed, "successful selection preserves Delphi as-cast failure for wrong sender");

Console.WriteLine("Cursor button handler behavior checks passed.");

sealed class FakeDialog : ICursorFileDialog
{
    private string _filter = string.Empty;
    public string Filter { get => _filter; set { _filter = value; FilterSetCount++; } }
    public string FileName { get; set; } = string.Empty;
    public bool NextResult { get; set; }
    public int FilterSetCount { get; private set; }
    public int ExecuteCount { get; private set; }
    public bool Execute() { ExecuteCount++; return NextResult; }
}

sealed class FakeTarget : IButtonEditTextTarget
{
    public string Text { get; set; } = string.Empty;
}
