// Focused behavior port from MakeGameLogin/ports/Main/TFrmMain.TreeViewGameListClick.pas.
// Delphi tree-node data, global selection, and VCL controls are explicit host boundaries.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Adapter for the Selected.Data pointer and the exact controls/globals touched by
/// TreeViewGameListClick. Property writes are intentionally exposed individually so
/// a VCL/WinForms shell can preserve and observe the original assignment order.
/// </summary>
public interface ITreeViewGameListClickHost
{
    TGameZone? SelectedNodeData { get; }
    TGameZone? GameZoneSelected { get; set; }

    bool ChangeServerCaptionEnabled { get; set; }
    bool DeleteServerCaptionEnabled { get; set; }
    bool ChangeGameEnabled { get; set; }
    bool DeleteGameEnabled { get; set; }
    bool AddGameEnabled { get; set; }
    bool ExpandEnabled { get; set; }
    bool ExpandChecked { get; set; }

    string GroupCaption { get; set; }
    string GroupCaption1 { get; set; }
    string GameName { get; set; }
    string GameAddress { get; set; }
    string GamePort { get; set; }
    string UpdateAddress { get; set; }
    string UpdatePort { get; set; }
    string FirewallPort { get; set; }
}

/// <summary>Equivalent to the recovered Delphi TFrmMain.TreeViewGameListClick event.</summary>
public static class TFrmMainTreeViewGameListClick
{
    public static void Execute(ITreeViewGameListClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Initial reset order is observable and matches the original VCL handler.
        host.ChangeServerCaptionEnabled = false;
        host.DeleteServerCaptionEnabled = false;
        host.ChangeGameEnabled = false;
        host.DeleteGameEnabled = false;
        host.AddGameEnabled = false;
        host.ExpandEnabled = false;
        host.GameZoneSelected = null;

        TGameZone? zone = host.SelectedNodeData;
        if (zone is null)
            return;

        host.GameZoneSelected = zone;
        if (zone.GameName.Length == 0)
        {
            host.GroupCaption = zone.GroupCaption;
            host.GroupCaption1 = zone.GroupCaption;
            host.ExpandChecked = zone.Checked;
            host.ChangeServerCaptionEnabled = true;
            host.DeleteServerCaptionEnabled = true;
            host.AddGameEnabled = true;
            host.ExpandEnabled = true;
            return;
        }

        // These text fields are not cleared when Parent is nil in the source.
        if (zone.Parent is not null)
            host.GroupCaption1 = zone.Parent.GroupCaption;

        host.GameName = zone.GameName;
        host.GameAddress = zone.GameAddr;
        host.GamePort = zone.GamePort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        host.UpdateAddress = zone.UpdateAddr;
        host.UpdatePort = zone.UpdatePort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        host.FirewallPort = zone.FireWallPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        host.ChangeGameEnabled = true;
        host.DeleteGameEnabled = true;
    }
}
