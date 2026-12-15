using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var calls = 0;
var adapter = new FilesConfigDialogHostAdapter(() => calls++);
TFrmMain_Button1Click.Execute(adapter);
if (calls != 1) throw new Exception($"expected one ShowFilesDlg call, saw {calls}");

var sentinel = new InvalidOperationException("FilesConfig shared context is not initialized");
var throwingAdapter = new FilesConfigDialogHostAdapter(() => throw sentinel);
try
{
    TFrmMain_Button1Click.Execute(throwingAdapter);
    throw new Exception("handler must propagate ShowFilesDlg errors");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, sentinel))
{
}

try
{
    TFrmMain_Button1Click.Execute(null!);
    throw new Exception("null host must fail before invoking a dialog");
}
catch (ArgumentNullException)
{
}

Console.WriteLine("TFrmMain.Button1Click checks passed.");
