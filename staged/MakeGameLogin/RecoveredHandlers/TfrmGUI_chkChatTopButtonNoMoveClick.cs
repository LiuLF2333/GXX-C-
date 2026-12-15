namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host-owned shared resource/configuration dirty flag.</summary>
public interface IGuiResourceChangeHost
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Recovered behavior for TfrmGUI.chkChatTopButtonNoMoveClick: the original
/// handler only sets the shared gResourcesChanged flag to true. The checkbox
/// value and sender are intentionally not inspected.
/// </summary>
public sealed class TfrmGUIChatTopButtonNoMoveHandler
{
    private readonly IGuiResourceChangeHost _host;

    public TfrmGUIChatTopButtonNoMoveHandler(IGuiResourceChangeHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public void chkChatTopButtonNoMoveClick(object? sender) => _host.ResourcesChanged = true;
}
