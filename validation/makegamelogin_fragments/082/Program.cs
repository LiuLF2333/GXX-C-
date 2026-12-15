using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var state = new RecordingState { ResourcesChanged = false };
int callsBeforeEvent = state.SetterCalls;
TFrmMainEdtLinkNameChange.Execute(sender: null, state);
Check(state.ResourcesChanged, "The event sets the shared resource-changed flag.");
Check(state.SetterCalls == callsBeforeEvent + 1, "The Delphi body performs exactly one assignment.");

state.ResourcesChanged = false;
callsBeforeEvent = state.SetterCalls;
TFrmMainEdtLinkNameChange.Execute(new object(), state);
Check(state.ResourcesChanged, "Sender identity does not affect the result.");
Check(state.SetterCalls == callsBeforeEvent + 1, "Each Change event writes true exactly once.");

state.ResourcesChanged = true;
callsBeforeEvent = state.SetterCalls;
TFrmMainEdtLinkNameChange.Execute(sender: null, state);
Check(state.ResourcesChanged && state.SetterCalls == callsBeforeEvent + 1,
    "Already-true state still receives the source assignment.");

Console.WriteLine("TFrmMain.edtLinkNameChange fragment checks passed.");

sealed class RecordingState : IMainResourceChangeState
{
    private bool _resourcesChanged;
    public int SetterCalls { get; private set; }

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set
        {
            SetterCalls++;
            _resourcesChanged = value;
        }
    }
}
