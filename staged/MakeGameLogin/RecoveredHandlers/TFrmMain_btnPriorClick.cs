namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// UI adapter for Main's UpdateConfigPage(Self) routine. The routine owns all page
/// visibility/control-state refresh behavior; the event fragment does not mutate
/// ActivePageIndex itself.
/// </summary>
public interface IConfigPageRefreshHost
{
    void UpdateConfigPage();
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.btnPriorClick.pas. The recovered
/// Delphi body only forwards once to UpdateConfigPage(Self). It does not change
/// the active page index or apply a previous-page boundary check.
/// </summary>
public static class TFrmMain_btnPriorClick
{
    public static void Handle(object? sender, IConfigPageRefreshHost self)
    {
        ArgumentNullException.ThrowIfNull(self);
        self.UpdateConfigPage();
    }
}
