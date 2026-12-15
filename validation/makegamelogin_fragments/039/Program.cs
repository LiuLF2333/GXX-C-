using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var canvas = new object();
var rect = new TItemEraseRect(11, 12, 91, 42);

uint color = 0x00112233;
var action = (TItemEraseAction)7; // Verify non-target rows preserve the caller's original value.
TfrmGUI_vstItemHintBeforeItemErase.Execute(new object(), canvas, new Node(0), rect, ref color, ref action);
Check(color == 0x00112233, "even row leaves ItemColor unchanged");
Check((byte)action == 7, "even row leaves EraseAction unchanged");

color = 0x00ABCDEF;
action = (TItemEraseAction)7;
TfrmGUI_vstItemHintBeforeItemErase.Execute(null, null, new Node(1), default, ref color, ref action);
Check(color == TfrmGUI_vstItemHintBeforeItemErase.AlternateRowColor, "odd row receives exact light-gray color");
Check(action == TItemEraseAction.EaColor && (byte)action == 0, "odd row requests ordinal-zero eaColor");

color = 0x00887766;
action = TItemEraseAction.EaColor;
TfrmGUI_vstItemHintBeforeItemErase.Execute(null, null, new Node(3), rect, ref color, ref action);
Check(color == 0x00FBFBFB && action == TItemEraseAction.EaColor, "all odd rows share the same erase policy");

Console.WriteLine("MakeGameLogin fragment 039 event checks passed.");

sealed class Node(int index) : ITfrmGUIItemHintNode
{
    public int Index { get; } = index;
}
