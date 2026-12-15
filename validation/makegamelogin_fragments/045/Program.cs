using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

object sender = new();
nint node = (nint)0x1234;

// Only zero-based column 6 assigns the decoded tooltip text. Check the complete
// adjacent range and prove that the incoming text/line style survive elsewhere.
for (int column = -1; column <= 12; column++)
{
    var style = TVTTooltipLineBreakStyle.HlbForceMultiLine;
    string hint = $"preserve-{column}";
    TfrmGUI_vstItemHintGetHint.Handle(sender, node, column, ref style, ref hint);

    Check(style == TVTTooltipLineBreakStyle.HlbForceMultiLine,
        $"line break style should be unchanged for column {column}");
    Check(hint == (column == 6 ? "勾选后将在普通悬浮窗口中显示" : $"preserve-{column}"),
        $"column lookup behavior {column}");
}

// Sender/node are unused by the recovered routine, and all three line-style
// ordinals pass through unchanged for the one column that sets the hint.
foreach (TVTTooltipLineBreakStyle initialStyle in Enum.GetValues<TVTTooltipLineBreakStyle>())
{
    var style = initialStyle;
    string hint = "old";
    TfrmGUI_vstItemHintGetHint.Handle(null, 0, 6, ref style, ref hint);
    Check(hint == TfrmGUI_vstItemHintGetHint.CheckHint, "column 6 tooltip literal");
    Check(style == initialStyle, $"style ordinal {initialStyle} remains untouched");
}

Check(TfrmGUI_vstItemHintGetHint.CheckHint.Length == 14,
    "decoded Unicode tooltip contains 14 UTF-16 characters");

Console.WriteLine("Fragment 045 tree-hint checks passed.");
