namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host surface required by the recovered RadioPackersClick handler.</summary>
public interface IRadioPackersClickHost
{
    bool RadioPackersChecked { get; }
    void ShowPatchModeNotice(string text);
}

/// <summary>
/// Recovered from MakeGameLogin/ports/Main/TFrmMain.RadioPackersClick.pas.
/// The checked gate is preserved exactly: unchecked clicks have no side effects.
/// </summary>
public static class TFrmMainRadioPackersClick
{
    public const string NoticeText = "登录器预设免杀加壳的版本，如若报毒可选择无壳版";

    public static void Execute(IRadioPackersClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.RadioPackersChecked)
            host.ShowPatchModeNotice(NoticeText);
    }
}
