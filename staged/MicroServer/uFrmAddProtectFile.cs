using System.Drawing;
using System.ComponentModel;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MicroServer;

public interface IAddProtectFileDialogHost
{
    DialogResult ShowModal(Form dialog);
    void ShowValidationMessage(string message, string caption);
}

public sealed class WinFormsAddProtectFileDialogHost : IAddProtectFileDialogHost
{
    private readonly IWin32Window? _owner;

    public WinFormsAddProtectFileDialogHost(IWin32Window? owner = null) => _owner = owner;

    public DialogResult ShowModal(Form dialog) => dialog.ShowDialog(_owner);

    public void ShowValidationMessage(string message, string caption) =>
        MessageBox.Show(_owner, message, caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
}

public static class ProtectFileNameValidation
{
    /// <summary>
    /// Matches the recovered Delphi handler: validate Trim(text), but leave the
    /// edit's original text untouched so the caller receives the untrimmed value.
    /// </summary>
    public static bool TryValidate(string? text, out string errorMessage)
    {
        var trimmed = TrimDelphi(text ?? string.Empty);
        if (trimmed.Length == 0)
        {
            errorMessage = "文件名不能为空";
            return false;
        }

        var extension = ExtractDelphiFileExtension(trimmed);
        if (extension.Length == 0)
        {
            errorMessage = "未指定文件扩展名";
            return false;
        }

        if (!extension.Equals(".pak", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".wzl", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = "文件扩展名必须是.pak或.wzl";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private static string TrimDelphi(string value)
    {
        static bool IsDelphiWhitespace(char c) => c <= '\u0020';
        var start = 0;
        var end = value.Length;
        while (start < end && IsDelphiWhitespace(value[start])) start++;
        while (end > start && IsDelphiWhitespace(value[end - 1])) end--;
        return value.Substring(start, end - start);
    }

    private static string ExtractDelphiFileExtension(string value)
    {
        var separator = Math.Max(value.LastIndexOf('/'), value.LastIndexOf('\\'));
        var dot = value.LastIndexOf('.');
        return dot > separator ? value[dot..] : string.Empty;
    }
}

/// <summary>Recovered TFrmAddProtectFile modal input form.</summary>
public sealed class AddProtectFileForm : Form
{
    private readonly IAddProtectFileDialogHost _host;
    private readonly Label _captionLabel = new();
    private readonly Label _hintLabel = new();
    private readonly TextBox _fileName = new();
    private readonly Button _ok = new();
    private readonly Button _cancel = new();

    public AddProtectFileForm(IAddProtectFileDialogHost host, string initialFileName = "")
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "添加黑名单文件";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(343, 128);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        _captionLabel.AutoSize = true;
        _captionLabel.Location = new Point(15, 10);
        _captionLabel.Text = "请输入要加入到黑名单的文件名";

        _hintLabel.AutoSize = true;
        _hintLabel.Location = new Point(15, 29);
        _hintLabel.ForeColor = SystemColors.GrayText;
        _hintLabel.Text = "(文件名不包含路径，只要文件名和扩展名；如NewopUI.pak)";

        _fileName.Location = new Point(15, 56);
        _fileName.Size = new Size(313, 21);
        _fileName.Text = initialFileName;

        _ok.Location = new Point(162, 90);
        _ok.Size = new Size(75, 25);
        _ok.Text = "确定";
        _ok.DialogResult = DialogResult.None;
        _ok.Click += OkClick;

        _cancel.Location = new Point(253, 90);
        _cancel.Size = new Size(75, 25);
        _cancel.Text = "取消";
        _cancel.DialogResult = DialogResult.Cancel;

        AcceptButton = _ok;
        CancelButton = _cancel;
        Controls.AddRange([_captionLabel, _hintLabel, _fileName, _ok, _cancel]);
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string FileNameText
    {
        get => _fileName.Text;
        set => _fileName.Text = value;
    }

    public Button OkButton => _ok;
    public Button CancelButtonControl => _cancel;

    /// <summary>Runs the same modal wrapper behavior as the Delphi unit helper.</summary>
    public static bool TryPrompt(ref string fileName, IAddProtectFileDialogHost host)
    {
        using var dialog = new AddProtectFileForm(host, fileName);
        if (host.ShowModal(dialog) != DialogResult.OK) return false;
        fileName = dialog.FileNameText;
        return true;
    }

    public bool TryAcceptInput()
    {
        if (!ProtectFileNameValidation.TryValidate(_fileName.Text, out var error))
        {
            _host.ShowValidationMessage(error, "提示");
            return false;
        }

        DialogResult = DialogResult.OK;
        return true;
    }

    private void OkClick(object? sender, EventArgs e) => TryAcceptInput();
}
