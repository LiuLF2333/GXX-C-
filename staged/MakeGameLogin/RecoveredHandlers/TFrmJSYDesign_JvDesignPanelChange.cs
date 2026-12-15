namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The JVCL design surface operation used by this event handler.</summary>
public interface IJsyDesignSurfaceForPanelChange
{
    void UpdateDesigner();
}

/// <summary>Host view of TFrmJSYDesign.JvDesignPanel.Surface.</summary>
public interface IJsyDesignPanelForChange
{
    IJsyDesignSurfaceForPanelChange Surface { get; }
}

/// <summary>
/// Recovered TFrmJSYDesign.JvDesignPanelChange event. The original handler
/// ignores Sender and performs exactly one chained property/method access:
/// JvDesignPanel.Surface.UpdateDesigner(). Exceptions from either property
/// access or UpdateDesigner are allowed to propagate to the caller.
/// </summary>
public static class TFrmJSYDesign_JvDesignPanelChange
{
    public static void Execute(IJsyDesignPanelForChange jvDesignPanel, object? sender)
    {
        _ = sender;
        jvDesignPanel.Surface.UpdateDesigner();
    }
}
