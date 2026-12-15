namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Only the two fields consumed by the recovered Virtual Treeview callback.</summary>
public readonly record struct GuiItemHintHitInfo(nint HitNode, int HitColumn);

/// <summary>Required host operations used by TfrmGUI.vstItemHintNodeClick.</summary>
public interface IGuiItemHintNodeClickHost
{
    object ItemHintTree { get; }
    object? Sender { get; }
    byte[]? GetNodeData(object? sender, nint node);
    nint Handle { get; }
    void NotifyUiEditClick(nint windowHandle, int message, nint node, int column);
    void InvalidateNode(object? sender, nint node);
    bool SaveHintTextEnabled { set; }
}

/// <summary>
/// Source-faithful behavior of TfrmGUI.vstItemHintNodeClick. Tree identity is checked
/// before the corresponding GetNodeData call; column gates and side-effect order match
/// the Delphi event body.
/// </summary>
public static class GuiItemHintNodeClickPolicy
{
    public static void Handle(GuiItemHintHitInfo hitInfo, IGuiItemHintNodeClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        nint node = hitInfo.HitNode;
        int column = hitInfo.HitColumn;
        if (node == 0)
            return;

        object? sender = host.Sender;
        if (ReferenceEquals(sender, host.ItemHintTree))
        {
            byte[]? data = host.GetNodeData(sender, node);
            if (data is null)
                return;

            if ((column >= 3 && column <= 5) || column == 7)
            {
                host.NotifyUiEditClick(host.Handle, 1804, node, column);
            }
            else if (column == 6)
            {
                data[4] ^= 1;
                host.InvalidateNode(sender, node);
                host.SaveHintTextEnabled = true;
            }
        }
        else
        {
            byte[]? data = host.GetNodeData(sender, node);
            if (data is null)
                return;

            if (column is 3 or 4)
                host.NotifyUiEditClick(host.Handle, 1805, node, column);
        }
    }
}
