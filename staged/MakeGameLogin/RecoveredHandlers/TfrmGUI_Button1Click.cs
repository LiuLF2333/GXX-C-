namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for services referenced by the recovered TfrmGUI.Button1Click
/// fragment. Implementations should delegate to the shared GUI configuration
/// writer and the external JSY designer rather than emulate them here.
/// </summary>
public interface ITfrmGUIButton1ClickHost
{
    /// <summary>Equivalent to SaveGuiConfig(Self).</summary>
    void SaveGuiConfig();

    /// <summary>Equivalent to the off_62ED44 interface's first method (0x600F30).</summary>
    ulong DesignerState { get; }

    /// <summary>Equivalent to SysUtils.FileExists for the supplied Windows path.</summary>
    bool FileExists(string path);

    /// <summary>Equivalent to the off_62ED44 interface's second method (0x4223A8).</summary>
    void DesignerOpenFile(string path);

    /// <summary>Equivalent to uFrmJSYDesign refresh entry point 0x5FB500.</summary>
    void DesignerRefresh();

    /// <summary>Application.ExeName, including its executable file name.</summary>
    string ExecutablePath { get; }
}

/// <summary>
/// Port of MakeGameLogin/ports/GuiEdit/TfrmGUI.Button1Click.pas.
/// Calls are deliberately not caught: an exception stops the handler at the
/// same point as the Delphi procedure, so a failed open does not refresh.
/// </summary>
public static class TfrmGUI_Button1Click
{
    public const string DesignerFileRelativePath = "NewUI\\JSY.ini";

    public static void Execute(ITfrmGUIButton1ClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The original saves before even querying the designer's state.
        host.SaveGuiConfig();

        if (host.DesignerState == 0)
        {
            string path = ExtractFilePath(host.ExecutablePath) + DesignerFileRelativePath;
            if (host.FileExists(path))
                host.DesignerOpenFile(path);
        }

        // Refresh is unconditional after the state/file branch completes.
        host.DesignerRefresh();
    }

    /// <summary>Delphi ExtractFilePath: return the path prefix through the last separator.</summary>
    public static string ExtractFilePath(string executablePath)
    {
        ArgumentNullException.ThrowIfNull(executablePath);
        int slash = executablePath.LastIndexOf('\\');
        int forwardSlash = executablePath.LastIndexOf('/');
        int separator = Math.Max(slash, forwardSlash);
        return separator < 0 ? string.Empty : executablePath[..(separator + 1)];
    }
}
