using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var calls = new List<string>();
var surface = new Surface(calls);
var panel = new Panel(calls, surface);
var sender = new ThrowingSender();

TFrmJSYDesign_JvDesignPanelChange.Execute(panel, sender);
Check(calls.SequenceEqual(new[] { "get:surface", "call:update-designer" }), "surface is fetched once before UpdateDesigner");
Check(surface.UpdateCalls == 1, "UpdateDesigner called once");

var surfaceFailure = new MarkerException("surface getter");
var failedPanel = new Panel(new List<string>(), surface) { SurfaceFailure = surfaceFailure };
var observedSurfaceFailure = Throws<MarkerException>(() =>
    TFrmJSYDesign_JvDesignPanelChange.Execute(failedPanel, sender));
Check(ReferenceEquals(observedSurfaceFailure, surfaceFailure), "surface getter exception propagates unchanged");
Check(surface.UpdateCalls == 1, "update is not called when surface access fails");

var updateFailure = new MarkerException("update method");
var failingSurface = new Surface(new List<string>()) { UpdateFailure = updateFailure };
var observedUpdateFailure = Throws<MarkerException>(() =>
    TFrmJSYDesign_JvDesignPanelChange.Execute(new Panel(new List<string>(), failingSurface), sender));
Check(ReferenceEquals(observedUpdateFailure, updateFailure), "UpdateDesigner exception propagates unchanged");
Check(failingSurface.UpdateCalls == 1, "failing UpdateDesigner is still called exactly once");

var nullSurfacePanel = new Panel(new List<string>(), null!);
Throws<NullReferenceException>(() => TFrmJSYDesign_JvDesignPanelChange.Execute(nullSurfacePanel, sender));
Console.WriteLine("TFrmJSYDesign.JvDesignPanelChange behavior checks passed");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + name);
}

static T Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T exception) { return exception; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

sealed class MarkerException(string message) : Exception(message);
sealed class ThrowingSender : object
{
    public override string ToString() => throw new InvalidOperationException("Sender should never be inspected");
}

sealed class Panel(List<string> calls, IJsyDesignSurfaceForPanelChange surface) : IJsyDesignPanelForChange
{
    public Exception? SurfaceFailure { get; init; }
    public IJsyDesignSurfaceForPanelChange Surface
    {
        get
        {
            calls.Add("get:surface");
            if (SurfaceFailure is not null) throw SurfaceFailure;
            return surface;
        }
    }
}

sealed class Surface(List<string> calls) : IJsyDesignSurfaceForPanelChange
{
    public int UpdateCalls { get; private set; }
    public Exception? UpdateFailure { get; init; }
    public void UpdateDesigner()
    {
        calls.Add("call:update-designer");
        UpdateCalls++;
        if (UpdateFailure is not null) throw UpdateFailure;
    }
}
