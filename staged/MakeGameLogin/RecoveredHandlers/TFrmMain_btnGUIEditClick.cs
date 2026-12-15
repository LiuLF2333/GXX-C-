using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the GUI editor action. The MakeGameLogin Delphi handler does not
/// create or release the editor; it delegates to the Main unit's ShowGuiEditDlg routine.
/// </summary>
public interface IGuiEditDialogHost
{
    void ShowGuiEditDialog();
}

/// <summary>Recovered TFrmMain button handlers backed by explicit application hosts.</summary>
public static class TFrmMainRecoveredHandlers
{
    /// <summary>
    /// Ports TFrmMain.btnGUIEditClick: the source body consists solely of a call to
    /// ShowGuiEditDlg. Dialog-slot creation, modal display, and lifetime are owned by the
    /// Main/GuiEdit host routine, not by this button event.
    /// </summary>
    public static void BtnGUIEditClick(IGuiEditDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ShowGuiEditDialog();
    }
}
