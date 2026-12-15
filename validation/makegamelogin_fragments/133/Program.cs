using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyTheHandlerRefreshesTheMainDesignSurfaceExactlyOnce();
VerifyRepeatedInspectorChangesRefreshCurrentPanelSurface();
Console.WriteLine("MakeGameLogin fragment 133 checks passed.");

static void VerifyTheHandlerRefreshesTheMainDesignSurfaceExactlyOnce()
{
    var events = new List<string>();
    var surface = new FakeSurface(events);
    var panel = new FakePanel(events, surface);
    var host = new FakeHost(events, panel);
    var handler = new TFrmLoginSkin_JvInspectorItemValueChanged(host);

    var sender = new object();
    var item = new object();
    handler.Handle(sender, item);

    Check(events.SequenceEqual(new[] { "get:pnlCtrlsMain", "get:Surface", "UpdateDesigner" }),
        "panel/surface/update ordering");
    Check(surface.UpdateCount == 1, "one inspector notification refreshes once");
}

static void VerifyRepeatedInspectorChangesRefreshCurrentPanelSurface()
{
    var events = new List<string>();
    var firstSurface = new FakeSurface(events);
    var secondSurface = new FakeSurface(events);
    var currentPanel = new FakePanel(events, firstSurface);
    var host = new FakeHost(events, currentPanel);
    var handler = new TFrmLoginSkin_JvInspectorItemValueChanged(host);

    handler.Handle(null, null);
    host.Panel = new FakePanel(events, secondSurface);
    handler.Handle(new object(), new object());

    Check(firstSurface.UpdateCount == 1 && secondSurface.UpdateCount == 1,
        "panel and surface are resolved at event time");
    Check(events.Count(e => e == "UpdateDesigner") == 2, "each event invokes one designer refresh");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeHost(List<string> events, ILoginSkinInspectorValueChangedDesignPanel panel) : ILoginSkinInspectorValueChangedHost
{
    public ILoginSkinInspectorValueChangedDesignPanel Panel { get; set; } = panel;
    public ILoginSkinInspectorValueChangedDesignPanel PnlCtrlsMain { get { events.Add("get:pnlCtrlsMain"); return Panel; } }
}

sealed class FakePanel(List<string> events, ILoginSkinInspectorValueChangedDesignSurface surface) : ILoginSkinInspectorValueChangedDesignPanel
{
    public ILoginSkinInspectorValueChangedDesignSurface Surface { get { events.Add("get:Surface"); return surface; } }
}

sealed class FakeSurface(List<string> events) : ILoginSkinInspectorValueChangedDesignSurface
{
    public int UpdateCount { get; private set; }
    public void UpdateDesigner() { events.Add("UpdateDesigner"); UpdateCount++; }
}
