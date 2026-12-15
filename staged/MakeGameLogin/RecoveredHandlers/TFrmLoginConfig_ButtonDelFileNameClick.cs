namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Adapter for the controls and shared globals read or mutated by the recovered
/// delete-file-name button handler. The Add step must copy the ListBox's current
/// Items after the preceding delete and global-list clear have completed.
/// </summary>
public interface ITFrmLoginConfigButtonDelFileNameClickHost
{
    /// <summary>Equivalent to ListBoxFileName.DeleteSelected().</summary>
    void DeleteSelectedListBoxFileNames();

    /// <summary>Equivalent to gFileNameList.Clear().</summary>
    void ClearGlobalFileNameList();

    /// <summary>Equivalent to gFileNameList.AddStrings(ListBoxFileName.Items).</summary>
    void AddRemainingListBoxFileNamesToGlobalList();

    /// <summary>Sets the shared gResourcesChanged flag to True.</summary>
    void MarkResourcesChanged();
}

/// <summary>
/// Port of uFrmLoginConfig.TFrmLoginConfig.ButtonDelFileNameClick.
/// Calls are deliberately not caught or reordered; a failure stops subsequent
/// calls at the same point as the Delphi handler.
/// </summary>
public static class TFrmLoginConfig_ButtonDelFileNameClick
{
    public static void Execute(ITFrmLoginConfigButtonDelFileNameClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.DeleteSelectedListBoxFileNames();
        host.ClearGlobalFileNameList();
        host.AddRemainingListBoxFileNamesToGlobalList();
        host.MarkResourcesChanged();
    }
}
