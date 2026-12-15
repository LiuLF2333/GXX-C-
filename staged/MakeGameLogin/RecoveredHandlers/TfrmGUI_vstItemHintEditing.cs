namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Supplies the identity token for the form's primary item-hint virtual tree.
/// The editor host passes the same object used as the event's Sender.
/// </summary>
public interface IItemHintEditingHost
{
    object ItemHintTreeIdentity { get; }
}

/// <summary>
/// Recovered TfrmGUI.vstItemHintEditing behavior. Delphi columns are zero-based:
/// the primary item-hint tree permits columns 3, 4, 5, and 7; every other tree
/// permits columns 3 and 4. A node must exist in either case.
/// </summary>
public static class TfrmGUI_vstItemHintEditing
{
    public static void Handle(
        IItemHintEditingHost host,
        object? sender,
        nint node,
        int column,
        ref bool allowed)
    {
        ArgumentNullException.ThrowIfNull(host);

        bool hasNode = node != 0;
        bool isPrimaryTree = ReferenceEquals(sender, host.ItemHintTreeIdentity);
        allowed = hasNode && (isPrimaryTree
            ? (column >= 3 && column <= 5) || column == 7
            : column >= 3 && column <= 4);
    }
}
