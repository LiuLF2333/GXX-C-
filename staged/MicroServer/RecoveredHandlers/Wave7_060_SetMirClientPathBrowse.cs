namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Required adapter for the recovered uSetMirClientPath directory-picker helper.
/// The legacy helper name/signature is kept explicit because its internal API is
/// reconstructed from the Delphi call site rather than a public VCL declaration.
/// </summary>
public interface ISetMirClientPathBrowseHost
{
    object FormInstance { get; }

    bool InvokeDirectoryPicker749340(
        string caption,
        string? rootDirectory,
        ref string selectedDirectory,
        byte options,
        object owner);

    void SetClientPathText(string text);
}

/// <summary>Ports TFrmSetMirClientPath.btnBrowserClick as recovered from its call site.</summary>
public static class SetMirClientPathBrowseHandler
{
    public const string Caption = "指定游戏客户端路径";
    public const byte PickerOptions = 0x0C;

    public static bool Execute(ISetMirClientPathBrowseHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string newText = string.Empty;
        string selectedDirectory = string.Empty;
        if (!host.InvokeDirectoryPicker749340(
                Caption,
                null,
                ref selectedDirectory,
                PickerOptions,
                host.FormInstance))
        {
            return false;
        }

        newText = selectedDirectory;
        host.SetClientPathText(newText);
        return true;
    }
}
