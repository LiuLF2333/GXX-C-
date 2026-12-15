using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost { VisibleRight = 500, VirtualTop = 100, ActivePageIndex = 2 };
var tabs = new TSerialWindowsStateTabs(host);

tabs.ChangeStateClick(x: 492, y: 100 + 45 * 0 + 1);
Check(host.ActivePageIndex == 2, "rightmost eight pixels are not a tab target");

tabs.ChangeStateClick(x: 491, y: 100 + 45 * 0 + 1);
Check(host.ActivePageIndex == 0, "left edge selects first tab");
tabs.ChangeStateClick(x: 100, y: 100 + 45 * 1);
Check(host.ActivePageIndex == 1, "45-pixel boundary advances to next tab");
tabs.ChangeStateClick(x: 100, y: 100 + 45 * 3 + 44);
Check(host.ActivePageIndex == 3, "last visible page before combat tab");

host.ActivePageIndex = 1;
host.HideCombatTab = true;
tabs.ChangeStateClick(x: 100, y: 100 + 45 * 4 + 10);
Check(host.ActivePageIndex == 1, "hidden combat tab click is ignored");

host.HideCombatTab = false;
tabs.ChangeStateClick(x: 100, y: 100 + 45 * 4 + 10);
Check(host.ActivePageIndex == 4, "combat tab is selectable when visible");

// Delphi integer div truncates toward zero; keep that behavior for clicks just
// above the control's virtual top rather than silently clamping to page zero.
tabs.ChangeStateClick(x: 100, y: 100 - 1);
Check(host.ActivePageIndex == 0, "negative one pixel offset truncates to page zero");
tabs.ChangeStateClick(x: 100, y: 100 - 46);
Check(host.ActivePageIndex == -1, "negative offset retains Delphi div mapping");

Console.WriteLine("SerialWindows state-tab checks passed.");

sealed class TestHost : ISerialWindowsStateTabsHost
{
    public int VisibleRight { get; set; }
    public int VirtualTop { get; set; }
    public int ActivePageIndex { get; set; }
    public bool HideCombatTab { get; set; }
}
