using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var state = new TestResourceLoadState();
TFrmFilesDlg_rgLoadResourcesClick.Execute(sender: null, state);
if (!state.ResourcesChanged || state.WriteCount != 1)
    throw new InvalidOperationException("The handler must set the global resource-changed flag to true exactly once.");

TFrmFilesDlg_rgLoadResourcesClick.Execute(new object(), state);
if (!state.ResourcesChanged || state.WriteCount != 2)
    throw new InvalidOperationException("The handler must assign true on each click, including when already true.");

bool nullHostRejected = false;
try
{
    TFrmFilesDlg_rgLoadResourcesClick.Execute(null, null!);
}
catch (ArgumentNullException)
{
    nullHostRejected = true;
}
if (!nullHostRejected)
    throw new InvalidOperationException("A missing host state must be rejected rather than silently ignored.");

Console.WriteLine("Fragment 013 resource-load flag checks passed.");

sealed class TestResourceLoadState : ITFrmFilesDlgResourceLoadState
{
    private bool _resourcesChanged;

    public TestResourceLoadState() => _resourcesChanged = false;

    public int WriteCount { get; private set; }

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set
        {
            _resourcesChanged = value;
            WriteCount++;
        }
    }
}
