using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Boundary to the ClientConfigDlg unit's modal entry point. That entry creates the dialog,
/// displays it modally, frees it, and returns true only for mrOK.
/// </summary>
public interface IClientConfigDialogRouter
{
    bool ShowClientConfigDlg();
}

/// <summary>
/// Port of TFrmMain.ButtonClientConfigDlgClick. The Delphi event is a procedure whose entire
/// body forwards to ShowClientConfigDlg; the Boolean modal result is intentionally discarded.
/// </summary>
public static class TFrmMain_ButtonClientConfigDlgClick
{
    public static void Execute(IClientConfigDialogRouter router)
    {
        ArgumentNullException.ThrowIfNull(router);
        _ = router.ShowClientConfigDlg();
    }
}
