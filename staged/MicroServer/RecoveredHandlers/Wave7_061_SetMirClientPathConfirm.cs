namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL/Win32 operations used by TFrmSetMirClientPath.btnOKClick.</summary>
public interface ISetMirClientPathConfirmHost
{
    string ReadMirClientPathText();
    nint WindowHandle { get; }
    bool DirectoryExists(string path, bool followLinks);
    void ShowMessage(nint owner, string message, string caption, int flags);
    void FocusMirClientPathEdit();
    void SetModalResult(int result);
}

/// <summary>Exact behavior recovered from TFrmSetMirClientPath.btnOKClick.</summary>
public static class SetMirClientPathConfirmHandler
{
    public const int ErrorIconFlag = 0x10;
    public const int ModalResultOk = 1;

    public const string MissingDirectoryMessage = "指定的目录不存在";
    public const string MissingDirectoryCaption = "目录不存在";
    public const string InvalidClientDirectoryMessage = "指定的目录错误";
    public const string InvalidClientDirectoryCaption = "目录错误";

    /// <summary>
    /// Returns true only when the source handler sets mrOk. The second check deliberately
    /// concatenates "Data" directly, without inserting a path separator.
    /// </summary>
    public static bool Execute(ISetMirClientPathConfirmHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string text = host.ReadMirClientPathText();
        string directory = text;

        if (!host.DirectoryExists(directory, followLinks: true))
        {
            host.ShowMessage(host.WindowHandle, MissingDirectoryMessage,
                MissingDirectoryCaption, ErrorIconFlag);
            host.FocusMirClientPathEdit();
            return false;
        }

        if (!host.DirectoryExists(directory + "Data", followLinks: true))
        {
            host.ShowMessage(host.WindowHandle, InvalidClientDirectoryMessage,
                InvalidClientDirectoryCaption, ErrorIconFlag);
            host.FocusMirClientPathEdit();
            return false;
        }

        host.SetModalResult(ModalResultOk);
        return true;
    }
}
