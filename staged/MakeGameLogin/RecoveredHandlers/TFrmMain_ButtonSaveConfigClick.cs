namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for Main.SaveAllConfig and the VCL application message box.
/// SaveAllConfig owns all configuration writes and clears the shared dirty flag
/// only after those writes complete, as in the Delphi Main unit.
/// </summary>
public interface ITFrmMainButtonSaveConfigClickHost
{
    void SaveAllConfig();
    void ShowMessageBox(string text, string caption, uint flags);
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.ButtonSaveConfigClick.pas.
/// Saving is synchronous; its exception propagates and suppresses the success
/// dialog. The event itself does not read or mutate the dirty flag.
/// </summary>
public static class TFrmMain_ButtonSaveConfigClick
{
    public const uint MB_ICONQUESTION = 0x20;
    public const string SuccessText = "配置信息保存成功！！！";
    public const string SuccessCaption = "提示信息";

    public static void Handle(object? sender, ITFrmMainButtonSaveConfigClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SaveAllConfig();
        host.ShowMessageBox(SuccessText, SuccessCaption, MB_ICONQUESTION);
    }
}
