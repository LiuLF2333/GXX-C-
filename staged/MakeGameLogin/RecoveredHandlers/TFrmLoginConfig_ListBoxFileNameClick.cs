namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Control state touched by TFrmLoginConfig.ListBoxFileNameClick.</summary>
public interface ITFrmLoginConfigListBoxFileNameClickHost
{
    int FileNameListBoxItemIndex { get; }
    bool DeleteFileNameButtonEnabled { get; set; }
}

/// <summary>
/// Recovered translation of TFrmLoginConfig.ListBoxFileNameClick. The VCL list
/// selection index is -1 when nothing is selected; the delete button is enabled
/// for every nonnegative selected index.
/// </summary>
public static class TFrmLoginConfig_ListBoxFileNameClick
{
    public static void Execute(ITFrmLoginConfigListBoxFileNameClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int selectedIndex = host.FileNameListBoxItemIndex;
        host.DeleteFileNameButtonEnabled = selectedIndex >= 0;
    }
}
