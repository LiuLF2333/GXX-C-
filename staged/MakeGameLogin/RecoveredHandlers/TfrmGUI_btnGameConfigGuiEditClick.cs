namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the recovered game-configuration UI edit button. SaveGuiConfig
/// owns the GUI_Config.ini writes; OpenUiInDesigner owns document-stream selection,
/// NewUI/resource loading, and the external designer UI. This handler only preserves
/// the original event's call order and arguments.
/// </summary>
public interface ITfrmGuiGameConfigGuiEditClickHost
{
    /// <summary>Reads cbbClientVersion.ItemIndex from the live GuiEdit form.</summary>
    int ClientVersionItemIndex { get; }

    /// <summary>Equivalent to SaveGuiConfig(Self), including its INI side effects.</summary>
    void SaveGuiConfig();

    /// <summary>Equivalent to OpenUiInDesigner(index, is205), including stream/file/UI work.</summary>
    void OpenUiInDesigner(int index, bool is205);
}

/// <summary>
/// Translation of TfrmGUI.btnGameConfigGuiEditClick (VA 0x00600228).
/// It deliberately does not clamp the combo index or catch host exceptions.
/// </summary>
public static class TfrmGUI_btnGameConfigGuiEditClick
{
    public const int GameConfigInterfaceIndex = 1;

    public static void Execute(ITfrmGuiGameConfigGuiEditClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SaveGuiConfig();
        bool is205 = host.ClientVersionItemIndex == 1;
        host.OpenUiInDesigner(GameConfigInterfaceIndex, is205);
    }
}
