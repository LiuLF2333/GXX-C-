using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Adapter for the VirtualStringTree sender's node-data lookup. Implementations return the
/// node's live data pointer; VirtualStringTree invokes its FreeNode callback before releasing it.
/// </summary>
public interface IItemHintNodeDataHost
{
    nint GetNodeDataPointer(nint node);
}

/// <summary>
/// Port of TfrmGUI.vstItemHintFreeNode. The recovered Delphi handler clears byte 12 of the
/// node's data record when the node is freed; the byte is the flag immediately before its text
/// buffer. Clearing only this byte preserves the remaining record contents and mirrors the
/// callback's position in the tree-node cleanup lifecycle.
/// </summary>
public static class TfrmGUI_vstItemHintFreeNode
{
    public const int FlagOffset = 12;

    public static void Handle(IItemHintNodeDataHost sender, nint node)
    {
        ArgumentNullException.ThrowIfNull(sender);
        nint data = sender.GetNodeDataPointer(node);
        Marshal.WriteByte(data, FlagOffset, 0);
    }
}
