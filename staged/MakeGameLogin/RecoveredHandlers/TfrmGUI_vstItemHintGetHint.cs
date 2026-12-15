namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>VirtualTrees 6.7 tooltip line-break modes (Delphi ordinal values).</summary>
public enum TVTTooltipLineBreakStyle : byte
{
    HlbDefault = 0,
    HlbForceSingleLine = 1,
    HlbForceMultiLine = 2
}

/// <summary>
/// Recovered handler for the vstItemHint tooltip event. The original tree callback
/// only checks the zero-based column: column 6 replaces HintText; every other
/// column leaves both var parameters exactly as supplied by VirtualTrees.
/// </summary>
public static class TfrmGUI_vstItemHintGetHint
{
    public const int HintColumn = 6;
    public const string CheckHint = "勾选后将在普通悬浮窗口中显示";

    public static void Handle(
        object? sender,
        nint node,
        int column,
        ref TVTTooltipLineBreakStyle lineBreakStyle,
        ref string hintText)
    {
        // The native implementation does not dereference Sender or Node.
        _ = sender;
        _ = node;

        if (column == HintColumn)
            hintText = CheckHint;
    }
}
