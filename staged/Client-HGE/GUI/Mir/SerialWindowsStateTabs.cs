namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>Host boundary for the tab rail inside SerialWindows' equipment/state window.</summary>
public interface ISerialWindowsStateTabsHost
{
    int VisibleRight { get; }
    int VirtualTop { get; }
    int ActivePageIndex { get; set; }
    bool HideCombatTab { get; }
}

/// <summary>
/// Behavior slice for TSerialWindows.DChangeStateClick. Painting, texture hit
/// testing, and the backing page controls remain with the client host.
/// </summary>
public sealed class TSerialWindowsStateTabs
{
    private readonly ISerialWindowsStateTabsHost _host;

    public TSerialWindowsStateTabs(ISerialWindowsStateTabsHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>
    /// Maps the click's virtual Y coordinate to a 45-pixel tab. The final tab
    /// is rejected when Delphi's boHideTabSheet7 option hides the combat page.
    /// The rightmost eight pixels are outside the selectable tab area.
    /// </summary>
    public void ChangeStateClick(int x, int y)
    {
        if (x >= _host.VisibleRight - 8)
            return;

        int pageIndex = (y - _host.VirtualTop) / 45;
        if (pageIndex == 4 && _host.HideCombatTab)
            return;

        _host.ActivePageIndex = pageIndex;
    }
}
