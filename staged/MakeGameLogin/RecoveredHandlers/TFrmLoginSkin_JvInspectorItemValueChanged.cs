namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for TJvDesignSurface.UpdateDesigner.</summary>
public interface ILoginSkinInspectorValueChangedDesignSurface
{
    void UpdateDesigner();
}

/// <summary>Adapter for TJvDesignPanel.Surface.</summary>
public interface ILoginSkinInspectorValueChangedDesignPanel
{
    ILoginSkinInspectorValueChangedDesignSurface Surface { get; }
}

/// <summary>Adapter for TFrmLoginSkin.pnlCtrlsMain.</summary>
public interface ILoginSkinInspectorValueChangedHost
{
    ILoginSkinInspectorValueChangedDesignPanel PnlCtrlsMain { get; }
}

/// <summary>
/// Recovered handler for TJvInspector.OnItemValueChanged. The Delphi body
/// ignores Sender and Item and refreshes the design selector via
/// pnlCtrlsMain.Surface.UpdateDesigner.
/// </summary>
public sealed class TFrmLoginSkin_JvInspectorItemValueChanged
{
    private readonly ILoginSkinInspectorValueChangedHost _host;

    public TFrmLoginSkin_JvInspectorItemValueChanged(ILoginSkinInspectorValueChangedHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>Matches the original two-argument inspector event signature.</summary>
    public void Handle(object? sender, object? item)
    {
        _ = sender;
        _ = item;
        _host.PnlCtrlsMain.Surface.UpdateDesigner();
    }
}
