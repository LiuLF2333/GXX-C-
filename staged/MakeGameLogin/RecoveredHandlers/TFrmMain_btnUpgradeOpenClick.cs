using System.Security.Cryptography;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The open-dialog portion of TFrmMain.btnUpgradeOpenClick.</summary>
public interface IUpgradeOpenFileDialog
{
    string Filter { get; set; }
    string FileName { get; }
    bool Execute();
}

/// <summary>UI boundary for the two edits and the Delphi EM_SETSEL post-processing call.</summary>
public interface IUpgradeOpenClickHost
{
    IUpgradeOpenFileDialog OpenDialog { get; }
    string FileMd5Text { get; set; }
    string FileNameText { get; set; }
    void PostProcessMd5Edit();
}

/// <summary>WinForms adapter for the source TOpenDialog.</summary>
public sealed class WinFormsUpgradeOpenFileDialog : IUpgradeOpenFileDialog
{
    private readonly OpenFileDialog _dialog;

    public WinFormsUpgradeOpenFileDialog(OpenFileDialog dialog) =>
        _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));

    public string Filter
    {
        get => _dialog.Filter;
        set => _dialog.Filter = value;
    }

    public string FileName => _dialog.FileName;
    public bool Execute() => _dialog.ShowDialog() == DialogResult.OK;
}

/// <summary>WinForms adapter for TFrmMain.edtFileMD5/edtFileName and PostProcessEdit.</summary>
public sealed class WinFormsUpgradeOpenClickHost : IUpgradeOpenClickHost
{
    private readonly TextBox _fileMd5;
    private readonly TextBox _fileName;

    public WinFormsUpgradeOpenClickHost(IUpgradeOpenFileDialog openDialog, TextBox fileMd5, TextBox fileName)
    {
        OpenDialog = openDialog ?? throw new ArgumentNullException(nameof(openDialog));
        _fileMd5 = fileMd5 ?? throw new ArgumentNullException(nameof(fileMd5));
        _fileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
    }

    public IUpgradeOpenFileDialog OpenDialog { get; }
    public string FileMd5Text { get => _fileMd5.Text; set => _fileMd5.Text = value; }
    public string FileNameText { get => _fileName.Text; set => _fileName.Text = value; }
    public void PostProcessMd5Edit() => _fileMd5.SelectAll();
}

/// <summary>
/// Recovered behavior of MakeGameLogin/ports/Main/TFrmMain.btnUpgradeOpenClick.pas.
/// The file digest is computed before either edit is changed, matching the original assignment
/// order and preserving the prior controls if opening/reading the selected file fails.
/// </summary>
public static class TFrmMain_btnUpgradeOpenClick
{
    public const string AllFilesFilter = "*.*|*.*";

    /// <returns>false when the user cancels, true after the selected-file fields are updated.</returns>
    public static bool Handle(IUpgradeOpenClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IUpgradeOpenFileDialog dialog = host.OpenDialog ?? throw new InvalidOperationException("OpenDialog adapter is required.");
        dialog.Filter = AllFilesFilter;
        if (!dialog.Execute()) return false;

        string filePath = dialog.FileName;
        string md5 = PickedFileFieldValue(filePath);
        string fileName = ExtractWindowsFileName(filePath);
        host.FileMd5Text = md5;
        host.FileNameText = fileName;
        host.PostProcessMd5Edit();
        return true;
    }

    /// <summary>Matches THashMD5.GetHashStringFromFile: lowercase 32-character hexadecimal.</summary>
    public static string PickedFileFieldValue(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        using FileStream stream = File.OpenRead(fileName);
        return Convert.ToHexString(MD5.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>Windows ExtractFileName semantics for both slash forms, independent of host OS.</summary>
    public static string ExtractWindowsFileName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        // SysUtils.ExtractFileName also treats the drive delimiter as a path
        // boundary (unlike the URL helper ExtractLastPathSegment in Main.pas).
        int separator = Math.Max(Math.Max(fileName.LastIndexOf('\\'), fileName.LastIndexOf('/')),
            fileName.LastIndexOf(':'));
        return separator < 0 ? fileName : fileName[(separator + 1)..];
    }
}
