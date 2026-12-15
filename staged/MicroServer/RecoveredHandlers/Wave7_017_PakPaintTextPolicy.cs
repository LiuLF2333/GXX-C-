namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VirtualTrees/canvas operations for TFrmFileList.vstPakPaintText.</summary>
public interface IPakPaintTextHost
{
    object? GetNodeData(object? sender, object? node);
    byte ReadNodeDataByte(object? nodeData, int offset);
    void SetCanvasFontColor(object? targetCanvas, int delphiColor);
}

/// <summary>
/// Source-faithful paint callback. The Delphi method ignores Column and TextType,
/// fetches node data once, and changes the canvas font color only when password
/// verification byte +$18 is zero. A verified node leaves the current color intact.
/// </summary>
public static class Wave7_017_PakPaintTextPolicy
{
    public const int PasswordVerifiedOffset = 0x18;
    public const int DelphiRed = 0x0000FF;

    public static void Paint(
        IPakPaintTextHost host,
        object? sender,
        object? targetCanvas,
        object? node,
        int column,
        int textType)
    {
        ArgumentNullException.ThrowIfNull(host);

        object? data = host.GetNodeData(sender, node);
        if (host.ReadNodeDataByte(data, PasswordVerifiedOffset) == 0)
            host.SetCanvasFontColor(targetCanvas, DelphiRed);
    }
}
