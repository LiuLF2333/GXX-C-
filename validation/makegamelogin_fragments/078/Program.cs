using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost(initial: false);
var handler = new TFrmMainChkShowVersionClick(host);

// The click event only marks the shared generated-config state dirty.
handler.ChkShowVersionClick(sender: null);
Assert(host.CurrentValue, "handler must set gResourcesChanged true");
Assert(host.WriteCount == 1, "handler must perform one flag write");
Assert(host.ReadCount == 0, "handler must not read the current flag");

// The checkbox's checked value is not passed into or consulted by the original body.
var uncheckedBox = new object();
handler.ChkShowVersionClick(uncheckedBox);
Assert(host.CurrentValue && host.WriteCount == 2, "every click must set the flag true, regardless of checkbox state");
Assert(host.ReadCount == 0, "handler must not inspect sender or flag state");

// Repeated clicks remain explicit true assignments, even when already true.
handler.ChkShowVersionClick(sender: null);
Assert(host.WriteCount == 3 && host.CurrentValue, "already-dirty flag must still receive a true assignment");
Assert(host.ReadCount == 0, "no unrelated read side effect is allowed");

Console.WriteLine("Main ShowVersion click dirty-flag checks passed.");

sealed class FakeHost(bool initial) : IShowVersionClickHost
{
    private bool _resourcesChanged = initial;
    public int ReadCount { get; private set; }
    public int WriteCount { get; private set; }
    public bool CurrentValue => _resourcesChanged;

    public bool ResourcesChanged
    {
        get { ReadCount++; return _resourcesChanged; }
        set { WriteCount++; _resourcesChanged = value; }
    }
}
