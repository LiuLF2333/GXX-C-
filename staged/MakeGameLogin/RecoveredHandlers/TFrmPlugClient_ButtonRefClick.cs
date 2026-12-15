namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Operations observed in the original TFrmPlugClient.ButtonRefClick handler.</summary>
public interface ITFrmPlugClientButtonRefClickHost
{
    /// <summary>Reloads the shared gPluginList from the configured plugin folder.</summary>
    void ReloadPlugInList();

    /// <summary>Clears ListBoxPlugin itself.</summary>
    void ClearListBoxPlugin();

    /// <summary>Calls ListBoxPlugin.Items.AddStrings(gPluginList).</summary>
    void AddGlobalPluginListToListBox();
}

/// <summary>
/// Concrete adapter for an application's shared plugin-path list and list-box item store.
/// The reload operation is required because folder scanning belongs to another handler/helper.
/// </summary>
public sealed class PlugClientButtonRefClickHostAdapter : ITFrmPlugClientButtonRefClickHost
{
    private readonly Action _reloadPlugInList;
    private readonly IList<string> _globalPluginList;
    private readonly IList<string> _listBoxPluginItems;

    public PlugClientButtonRefClickHostAdapter(
        Action reloadPlugInList,
        IList<string> globalPluginList,
        IList<string> listBoxPluginItems)
    {
        _reloadPlugInList = reloadPlugInList ?? throw new ArgumentNullException(nameof(reloadPlugInList));
        _globalPluginList = globalPluginList ?? throw new ArgumentNullException(nameof(globalPluginList));
        _listBoxPluginItems = listBoxPluginItems ?? throw new ArgumentNullException(nameof(listBoxPluginItems));
    }

    public void ReloadPlugInList() => _reloadPlugInList();

    public void ClearListBoxPlugin() => _listBoxPluginItems.Clear();

    public void AddGlobalPluginListToListBox()
    {
        // TStringList.AddStrings appends each source item in order and preserves duplicates.
        for (int index = 0; index < _globalPluginList.Count; index++)
            _listBoxPluginItems.Add(_globalPluginList[index]);
    }
}

/// <summary>Port of the three operations in TFrmPlugClient.ButtonRefClick.</summary>
public static class TFrmPlugClient_ButtonRefClick
{
    public static void Handle(object? sender, ITFrmPlugClientButtonRefClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ReloadPlugInList();
        host.ClearListBoxPlugin();
        host.AddGlobalPluginListToListBox();
    }
}
