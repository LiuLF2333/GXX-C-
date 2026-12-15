namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host projection of the VCL TListBox used by the delete-directory event.
/// DeleteSelected must remove all currently selected entries while preserving the
/// order of entries that remain, matching VCL TListBox.DeleteSelected.
/// </summary>
public interface ILoginConfigDirectoryListBox
{
    void DeleteSelected();
    IReadOnlyList<string> Items { get; }
}

/// <summary>Host projection of Delphi's shared gDirectoryList TStringList.</summary>
public interface ILoginConfigDirectoryStrings
{
    void Clear();
    void AddStrings(IReadOnlyList<string> source);
}

/// <summary>Services touched by TFrmLoginConfig.ButtonDelDirectoryClick.</summary>
public interface ITFrmLoginConfigDeleteDirectoryHost
{
    ILoginConfigDirectoryListBox ListBoxDirectory { get; }
    ILoginConfigDirectoryStrings DirectoryList { get; }
    bool ResourcesChanged { set; }
}

/// <summary>Recovered port of TFrmLoginConfig.ButtonDelDirectoryClick (VA 0x005DF3B0).</summary>
public static class TFrmLoginConfig_ButtonDelDirectoryClick
{
    /// <summary>
    /// Preserves the original sequence exactly: DeleteSelected, clear shared list,
    /// copy the remaining list-box entries, then mark shared resources changed.
    /// There is no confirmation prompt in the source handler. Any host exception is
    /// propagated and prevents the subsequent operations, as in the Delphi method.
    /// </summary>
    public static void Execute(ITFrmLoginConfigDeleteDirectoryHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        ILoginConfigDirectoryListBox listBox = host.ListBoxDirectory;
        listBox.DeleteSelected();
        host.DirectoryList.Clear();
        host.DirectoryList.AddStrings(listBox.Items);
        host.ResourcesChanged = true;
    }
}
