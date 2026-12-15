namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the Win32 ShellExecute call used by the recovered handler.</summary>
public interface IShellExecuteHost
{
    void ShellExecute(nint ownerWindow, string operation, string file, string? parameters,
        string? workingDirectory, int showCommand);
}

/// <summary>
/// Recovered TFrmMain.htmlbl1LinkClick behavior. The source handler ignores both Sender and
/// Link and always asks the Windows shell to open the fixed GameOfGeeM2 website.
/// </summary>
public sealed class TFrmMainHtmlbl1LinkClick
{
    public const string Website = "www.gxxm2.com";
    public const int ShowNormal = 1; // SW_SHOWNORMAL

    private readonly IShellExecuteHost _shell;

    public TFrmMainHtmlbl1LinkClick(IShellExecuteHost shell) =>
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));

    /// <summary>Matches THtmlLabel.OnLinkClick(Sender, const Link); Link is intentionally ignored.</summary>
    public void OnLinkClick(object? sender, string link)
    {
        _shell.ShellExecute(0, "open", Website, null, null, ShowNormal);
    }
}
