using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new DirtyFlagHost();
TFrmMain_CheckBoxCheckWGListClick.Handle(new object(), host);
Check(host.ResourcesChanged, "click sets the shared dirty flag");
Check(host.Writes.SequenceEqual(new[] { true }), "handler performs exactly one write");

host.Writes.Clear();
TFrmMain_CheckBoxCheckWGListClick.Handle(null, host);
Check(host.ResourcesChanged, "sender is not required");
Check(host.Writes.SequenceEqual(new[] { true }), "already-dirty state is assigned true again");

try
{
    TFrmMain_CheckBoxCheckWGListClick.Handle(null, null!);
    throw new InvalidOperationException("null host should throw");
}
catch (ArgumentNullException) { }
Check(host.Writes.Count == 1, "null host does not cause a write");

Console.WriteLine("MakeGameLogin fragment 073 behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class DirtyFlagHost : ITFrmMainCheckBoxCheckWGListClickHost
{
    private bool _resourcesChanged;
    public List<bool> Writes { get; } = new();

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set
        {
            Writes.Add(value);
            _resourcesChanged = value;
        }
    }
}
