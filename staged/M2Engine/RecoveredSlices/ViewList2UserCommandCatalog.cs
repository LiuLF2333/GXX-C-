namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Read-only access to the global TUserCmds list used by ViewList2. Accessors are
/// kept indexed because Delphi reads Strings[I] and Objects[I] during each row
/// insertion rather than first copying the collection.
/// </summary>
public interface IViewList2UserCommandSource
{
    int Count { get; }
    string GetString(int index);
    object? GetObject(int index);
}

/// <summary>Adapter for ListBoxUserCommand.Items.Clear/AddObject.</summary>
public interface IViewList2UserCommandListBox
{
    void ClearItems();
    void AddObject(string caption, object? data);
}

/// <summary>
/// Exact refresh behavior of TFrmViewList2.RefUserCommandList: clear the listbox,
/// read the source count once, then append each command and its associated object
/// in source order. It does not sort, filter, deduplicate, or catch host exceptions.
/// </summary>
public sealed class ViewList2UserCommandCatalog
{
    private readonly IViewList2UserCommandSource _source;
    private readonly IViewList2UserCommandListBox _listBox;

    public ViewList2UserCommandCatalog(IViewList2UserCommandSource source,
        IViewList2UserCommandListBox listBox)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _listBox = listBox ?? throw new ArgumentNullException(nameof(listBox));
    }

    public void RefUserCommandList()
    {
        _listBox.ClearItems();
        int count = _source.Count;
        for (int index = 0; index < count; index++)
        {
            string command = _source.GetString(index);
            object? data = _source.GetObject(index);
            _listBox.AddObject(command, data);
        }
    }
}
