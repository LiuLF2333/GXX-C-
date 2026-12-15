namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host adapter for the RadioOrdinary control and shared patch-mode prompt.</summary>
public interface IRadioOrdinaryClickHost
{
    bool RadioOrdinaryChecked { get; }
    void ShowMessage(string text, string caption, uint messageBoxFlags);
}

/// <summary>
/// Recovered from TFrmMain.RadioOrdinaryClick (VA 0x006032DC). The original
/// handler reads RadioOrdinary.Checked once and, only when checked, invokes
/// UpdatePatchMode with the ordinary/no-wrapper informational message.
/// </summary>
public static class TFrmMain_RadioOrdinaryClick
{
    public const uint MessageBoxIconAsterisk = 0x00000040;
    public const string PromptCaption = "提示";
    public const string PromptText = "不加壳登录器，可自行加其他壳做免杀";

    public static void Handle(IRadioOrdinaryClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.RadioOrdinaryChecked)
            host.ShowMessage(PromptText, PromptCaption, MessageBoxIconAsterisk);
    }
}
