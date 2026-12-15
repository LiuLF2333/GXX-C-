namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host operations referenced by the recovered Delphi Main.FormCloseQuery fragment.
/// The host owns the shared gResourcesChanged storage and the existing message/save routines.
/// </summary>
public interface IFormCloseQueryHost
{
    bool ResourcesChanged { get; set; }

    /// <summary>
    /// Shows the legacy MB_YESNO | MB_ICONQUESTION prompt and returns the native dialog result
    /// (IDYES=6, IDNO=7).
    /// </summary>
    int AskSaveOnClose();

    /// <summary>Runs Main.SaveAllConfig.</summary>
    void SaveAllConfig();
}

/// <summary>
/// Recovered behavior for TFrmMain.FormCloseQuery. If resources are dirty, ask first, save only
/// on IDYES, then clear the shared dirty flag regardless of the answer. The Delphi handler does
/// not assign its var CanClose parameter, so this method deliberately leaves <paramref name="canClose"/>
/// untouched.
/// </summary>
public static class TFrmMainFormCloseQuery
{
    public const int IdYes = 6;
    public const int IdNo = 7;
    public const int MessageBoxYesNoQuestion = 0x24;
    public const string PromptCaption = "确认信息";
    public const string PromptText = "配置信息已经被修改，是否要重新保存配置信息？";

    public static void Handle(IFormCloseQueryHost host, ref bool canClose)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (!host.ResourcesChanged)
            return;

        if (host.AskSaveOnClose() == IdYes)
            host.SaveAllConfig();

        host.ResourcesChanged = false;
    }
}
