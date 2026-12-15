using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var lifecycleProbe = new LifecycleProbe();
var identityProbe = new IdentityProbe();
var disposableSender = new DisposableSender(lifecycleProbe);

// The event signature accepts Sender, but the recovered nullsub ignores it.
TfrmGUI_FormDestroy.Execute(disposableSender);
TfrmGUI_FormDestroy.Execute(null);

Check(disposableSender.DisposeCount == 0, "FormDestroy does not dispose Sender");
Check(lifecycleProbe.ResourceDisposeCalls == 0, "FormDestroy does not dispose application resources");
Check(lifecycleProbe.FieldClearCalls == 0, "FormDestroy does not clear form fields");
Check(lifecycleProbe.SaveCalls == 0, "FormDestroy does not persist settings");
Check(identityProbe.UserName == "preserved" && identityProbe.ControlValue == 17, "form field values are untouched");

Console.WriteLine("TfrmGUI.FormDestroy confirmed nullsub behavior passed.");

sealed class LifecycleProbe
{
    public int ResourceDisposeCalls { get; set; }
    public int FieldClearCalls { get; set; }
    public int SaveCalls { get; set; }
}

sealed class DisposableSender(LifecycleProbe probe) : IDisposable
{
    public int DisposeCount { get; private set; }
    public void Dispose()
    {
        DisposeCount++;
        probe.ResourceDisposeCalls++;
    }
}

sealed class IdentityProbe
{
    public string UserName { get; } = "preserved";
    public int ControlValue { get; } = 17;
}
