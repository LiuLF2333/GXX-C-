using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new GuiEditHostProbe();
TFrmMainRecoveredHandlers.BtnGUIEditClick(host);
Require(host.ShowCount == 1, "button click delegates to ShowGuiEditDlg exactly once");
Require(host.LastModalResult == 2, "button event does not reinterpret modal result");

TFrmMainRecoveredHandlers.BtnGUIEditClick(host);
Require(host.ShowCount == 2, "each click delegates once, without creating a new form in the handler");

try
{
    TFrmMainRecoveredHandlers.BtnGUIEditClick(null!);
    throw new InvalidOperationException("null host should be rejected at the adapter boundary");
}
catch (ArgumentNullException)
{
}

Console.WriteLine("MakeGameLogin fragment 056 checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class GuiEditHostProbe : IGuiEditDialogHost
{
    public int ShowCount { get; private set; }
    public int LastModalResult { get; private set; }

    public void ShowGuiEditDialog()
    {
        ShowCount++;
        LastModalResult = 2; // modal result is ignored by the source button event
    }
}
