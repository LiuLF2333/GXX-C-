// Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.vstItemHintBeforeItemErase.pas.
// The native handler only reads Node.Index; Sender, TargetCanvas, and ItemRect are untouched.
namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter exposing the virtual-tree node index used by this VCL callback.</summary>
public interface ITfrmGUIItemHintNode
{
    int Index { get; }
}

/// <summary>The event uses TItemEraseAction.eaColor, which is ordinal zero in VirtualTrees.</summary>
public enum TItemEraseAction : byte
{
    EaColor = 0
}

/// <summary>VCL TRect-compatible value passed to the event (unused by the recovered code).</summary>
public readonly record struct TItemEraseRect(int Left, int Top, int Right, int Bottom);

/// <summary>
/// Alternating-row erase callback. Odd-index rows use color $00FBFBFB and eaColor;
/// even rows leave both caller-provided var arguments unchanged. Canvas drawing is performed
/// by VirtualTree after this callback interprets EraseAction and ItemColor.
/// </summary>
public static class TfrmGUI_vstItemHintBeforeItemErase
{
    public const uint AlternateRowColor = 0x00FBFBFB;

    public static void Execute(object? sender, object? targetCanvas, ITfrmGUIItemHintNode node,
        TItemEraseRect itemRect, ref uint itemColor, ref TItemEraseAction eraseAction)
    {
        // The source does not inspect sender, canvas, or rectangle. Keep these parameters in
        // the signature so a real VCL/tree adapter can invoke the port without reordering args.
        _ = sender;
        _ = targetCanvas;
        _ = itemRect;

        ArgumentNullException.ThrowIfNull(node);
        if ((node.Index & 1) != 0)
        {
            // Preserve Delphi assignment order: color first, then request eaColor erasure.
            itemColor = AlternateRowColor;
            eraseAction = TItemEraseAction.EaColor;
        }
    }
}
