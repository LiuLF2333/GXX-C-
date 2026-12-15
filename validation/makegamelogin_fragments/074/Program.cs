using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var state = new ResourceState(false);
TFrmMain_CheckBoxPlugIn1Click.Handle(null, state);
Check(state.ResourcesChanged, "click sets shared resources-changed flag");
Check(state.WriteCount == 1, "click performs exactly one global write");

// The source does not inspect Sender or a checked/unchecked value. Every invocation
// writes true; it never clears the flag.
TFrmMain_CheckBoxPlugIn1Click.Handle(new object(), state);
Check(state.ResourcesChanged && state.WriteCount == 2, "repeat click still writes true exactly once");

state.ResourcesChanged = false;
state.WriteCount = 0;
TFrmMain_CheckBoxPlugIn1Click.Handle(new FakeCheckbox { Checked = false }, state);
Check(state.ResourcesChanged && state.WriteCount == 1, "unchecked event still marks resources changed");

try
{
    TFrmMain_CheckBoxPlugIn1Click.Handle(null, null!);
    throw new Exception("null host should throw");
}
catch (ArgumentNullException) { }
Check(state.WriteCount == 1, "null host fails before global mutation");

Console.WriteLine("MakeGameLogin fragment 074 behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class ResourceState(bool initial) : IResourcesChangedHost
{
    private bool _resourcesChanged = initial;
    public int WriteCount { get; set; }
    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set { WriteCount++; _resourcesChanged = value; }
    }
}

sealed class FakeCheckbox { public bool Checked { get; init; } }
