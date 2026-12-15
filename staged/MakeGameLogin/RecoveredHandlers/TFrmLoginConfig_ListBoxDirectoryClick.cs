namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The VCL members read and written by ListBoxDirectoryClick.</summary>
public interface ITFrmLoginConfigDirectoryClickHost
{
    int DirectoryItemIndex { get; }
    bool DeleteDirectoryEnabled { get; set; }
}

/// <summary>Behavior recovered from TFrmLoginConfig.ListBoxDirectoryClick.</summary>
public static class TFrmLoginConfig_ListBoxDirectoryClick
{
    /// <summary>
    /// Enables the delete button exactly when VCL ItemIndex is nonnegative.
    /// The selected index is read once; no list contents or global directory state are changed.
    /// </summary>
    public static void Execute(ITFrmLoginConfigDirectoryClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int itemIndex = host.DirectoryItemIndex;
        host.DeleteDirectoryEnabled = itemIndex >= 0;
    }
}
