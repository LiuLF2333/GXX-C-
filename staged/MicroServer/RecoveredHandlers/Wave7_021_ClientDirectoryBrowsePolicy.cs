namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL directory-picker and form operations for TFrmMain.btnBrowserClick.</summary>
public interface IClientDirectoryBrowseHost
{
    object BrowserOwner { get; }
    bool SelectDirectory(string caption, string rootDirectory, ref string directory, byte options, object owner);
    void SetClientDirectoryText(string value);
    void SetSettingsButtonEnabled(bool enabled);
}

/// <summary>
/// Ports the proven btnBrowserClick sequence: SelectDirectory with options 12, then
/// IncludeTrailingPathDelimiter, text assignment, and enable the settings button.
/// </summary>
public static class ClientDirectoryBrowsePolicy
{
    public const string Caption = "指定游戏客户端路径";
    public const byte DirectoryOptions = 12; // sdShowShares | sdNewUI

    public static bool Execute(IClientDirectoryBrowseHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string selectedDirectory = string.Empty;
        object owner = host.BrowserOwner;
        if (!host.SelectDirectory(Caption, string.Empty, ref selectedDirectory, DirectoryOptions, owner))
            return false;

        string path = IncludeTrailingPathDelimiter(selectedDirectory);
        host.SetClientDirectoryText(path);
        host.SetSettingsButtonEnabled(true);
        return true;
    }

    /// <summary>Windows Delphi IncludeTrailingPathDelimiter semantics for this directory picker.</summary>
    public static string IncludeTrailingPathDelimiter(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (directory.Length == 0) return "\\";
        char last = directory[^1];
        return last is '\\' or '/' ? directory : directory + "\\";
    }
}
