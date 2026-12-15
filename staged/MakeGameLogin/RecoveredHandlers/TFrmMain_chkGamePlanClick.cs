namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the recovered Delphi TFrmMain.chkGamePlanClick event.
/// Implementations should bind GamePlanChecked to chkGamePlan.Checked,
/// SetGamePlanEditEnabled to edtGamePlan.Enabled, and ShowMessage to the
/// application's UpdatePatchMode/MessageBox helper.
/// </summary>
public interface IGamePlanClickHost
{
    bool GamePlanChecked { get; }
    void SetGamePlanEditEnabled(bool enabled);
    void ShowMessage(string text, string caption, uint messageBoxFlags);
}

/// <summary>Preserves the original control-update and warning order.</summary>
public static class TFrmMain_chkGamePlanClick
{
    public const uint MbIconAsterisk = 0x00000040;
    public const string WarningText = "你没有集成系统必备补丁，缺少该补丁登录器不能正常启动！";
    public const string WarningCaption = "提示";

    public static void Handle(IGamePlanClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The Delphi machine code reads Checked, sets edtGamePlan.Enabled, then reads
        // Checked again before deciding whether to show the warning. Keep that order.
        bool checkedForEnabled = host.GamePlanChecked;
        host.SetGamePlanEditEnabled(checkedForEnabled);

        bool checkedForWarning = host.GamePlanChecked;
        if (!checkedForWarning)
            host.ShowMessage(WarningText, WarningCaption, MbIconAsterisk);
    }
}
