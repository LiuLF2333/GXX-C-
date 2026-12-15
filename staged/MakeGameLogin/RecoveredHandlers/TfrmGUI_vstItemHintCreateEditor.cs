namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Managed boundary for VirtualTrees' IVTEditLink.</summary>
public interface IVirtualTreeEditLink
{
}

/// <summary>
/// Supplies the two editor implementations instantiated by GuiEdit's original class references.
/// Their editing protocols belong to the VirtualTrees/UI host and are intentionally not invented here.
/// </summary>
public interface IItemHintEditorHost
{
    object ItemHintTree { get; }
    IVirtualTreeEditLink CreateItemHintEditLink();
    IVirtualTreeEditLink CreateItemHintTextEditLink();
}

/// <summary>
/// Port of TfrmGUI.vstItemHintCreateEditor. The recovered handler clears the out interface first,
/// then compares Sender by object identity: vstItemHint selects TItemHintEditLink; every other
/// sender selects TItemHintTextEditLink. Node and Column are unused by the original routine.
/// </summary>
public static class TfrmGUI_vstItemHintCreateEditor
{
    public static void Execute(
        IItemHintEditorHost host,
        object? sender,
        object? node,
        int column,
        out IVirtualTreeEditLink? editLink)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Delphi's IntfClear happens before either class-construction branch.
        editLink = null;
        if (ReferenceEquals(sender, host.ItemHintTree))
            editLink = host.CreateItemHintEditLink();
        else
            editLink = host.CreateItemHintTextEditLink();
    }
}
