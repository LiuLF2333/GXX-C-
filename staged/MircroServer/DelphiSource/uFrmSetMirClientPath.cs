using System;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>
/// Adapter for the folder-selection and error-message calls owned by the original VCL host.
/// Implement <see cref="SelectDirectory"/> with a Windows folder picker configured for the
/// supplied legacy option mask. The Delphi call uses mask 0x0C (share browsing and new UI).
/// </summary>
public interface IMirClientPathDialogHost
{
    bool SelectDirectory(IWin32Window? owner, string caption, string initialDirectory,
        int legacyOptions, out string selectedDirectory);

    void ShowValidationError(IWin32Window? owner, string message, string caption, int legacyFlags);
}

/// <summary>
/// C# WinForms port of uFrmSetMirClientPath. Validation deliberately performs the source's
/// literal <c>path + "Data"</c> check: it does not normalize or add a trailing separator.
/// </summary>
public sealed class FrmSetMirClientPath : Form
{
    public const int BrowseDialogOptions = 0x0C;
    public const int ErrorMessageFlags = 0x10;

    private readonly IMirClientPathDialogHost _dialogHost;
    private readonly GroupBox _grbMirClientPath;
    private readonly Label _lblPath;
    private readonly TextBox _edtMirClientPath;
    private readonly Button _btnBrowser;
    private readonly Button _btnOK;

    public FrmSetMirClientPath(IMirClientPathDialogHost dialogHost)
    {
        _dialogHost = dialogHost ?? throw new ArgumentNullException(nameof(dialogHost));

        Text = "设置游戏客户端路径";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new System.Drawing.Size(473, 117);
        Font = new System.Drawing.Font("宋体", 9F);

        _grbMirClientPath = new GroupBox
        {
            Name = "grbMirClientPath",
            Text = "指定客户端目录",
            Left = 14,
            Top = 14,
            Width = 449,
            Height = 62,
            TabStop = false
        };

        _lblPath = new Label
        {
            Name = "lblPath",
            Text = "目录：",
            Left = 9,
            Top = 28,
            Width = 36,
            Height = 18,
            AutoSize = false
        };

        _edtMirClientPath = new TextBox
        {
            Name = "edtMirClientPath",
            Left = 45,
            Top = 25,
            Width = 336,
            Height = 20,
            TabIndex = 0
        };

        _btnBrowser = new Button
        {
            Name = "btnBrowser",
            Text = "浏览...",
            Left = 387,
            Top = 23,
            Width = 55,
            Height = 25,
            TabIndex = 1
        };
        _btnBrowser.Click += btnBrowserClick;

        _grbMirClientPath.Controls.Add(_lblPath);
        _grbMirClientPath.Controls.Add(_edtMirClientPath);
        _grbMirClientPath.Controls.Add(_btnBrowser);

        _btnOK = new Button
        {
            Name = "btnOK",
            Text = "确定(&O)",
            Left = 388,
            Top = 84,
            Width = 75,
            Height = 25,
            TabIndex = 1
        };
        _btnOK.Click += btnOKClick;

        Controls.Add(_grbMirClientPath);
        Controls.Add(_btnOK);
        AcceptButton = _btnOK;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [Browsable(false)]
    public string ClientPath
    {
        get => _edtMirClientPath.Text;
        set => _edtMirClientPath.Text = value ?? string.Empty;
    }

    public GroupBox PathGroup => _grbMirClientPath;
    public Label PathLabel => _lblPath;
    public TextBox PathEditor => _edtMirClientPath;
    public Button BrowseButton => _btnBrowser;
    public Button OkButton => _btnOK;

    private void btnBrowserClick(object? sender, EventArgs e)
    {
        // The Delphi wrapper initializes both local strings to empty and only changes the edit
        // when SelectDirectory returns true. Cancellation or an invalid chosen folder leaves it
        // untouched; SelectDirectory itself rejects non-existent initial/result paths.
        if (_dialogHost.SelectDirectory(this, "指定游戏客户端路径", string.Empty,
                BrowseDialogOptions, out string selectedDirectory))
        {
            // Delphi's SelectDirectory wrapper returns false unless its selected
            // directory exists, even if the underlying picker reports acceptance.
            if (Directory.Exists(selectedDirectory))
                _edtMirClientPath.Text = selectedDirectory;
        }
    }

    private void btnOKClick(object? sender, EventArgs e)
    {
        string directory = _edtMirClientPath.Text;
        if (!Directory.Exists(directory))
        {
            _dialogHost.ShowValidationError(this, "指定的目录不存在", "目录不存在", ErrorMessageFlags);
            _edtMirClientPath.Focus();
            return;
        }

        // Preserve the source's raw concatenation rather than Path.Combine or path normalization.
        if (!Directory.Exists(directory + "Data"))
        {
            _dialogHost.ShowValidationError(this, "指定的目录错误", "目录错误", ErrorMessageFlags);
            _edtMirClientPath.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
    }

    /// <summary>Runs the modal chooser and writes back the path only when the user accepts.</summary>
    public static bool TryChooseClientPath(IWin32Window? owner, string caption, ref string path,
        IMirClientPathDialogHost dialogHost)
    {
        using var dialog = new FrmSetMirClientPath(dialogHost)
        {
            Text = caption ?? string.Empty,
            ClientPath = path
        };

        if (dialog.ShowDialog(owner) != DialogResult.OK)
            return false;

        path = dialog.ClientPath;
        return true;
    }
}
