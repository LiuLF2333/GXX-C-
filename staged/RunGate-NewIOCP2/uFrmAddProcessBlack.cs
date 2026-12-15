using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Managed result corresponding to Delphi PTProcessInfo.</summary>
public sealed record AddedProcessBlacklistEntry(string ProcessName, string ProcessMD5);

/// <summary>
/// Host boundary for GateShare's process blacklist. Callers bracket Add with
/// LockBlacklist/UnlockBlacklist; Add performs the final capacity/duplicate checks
/// and returns null when insertion fails.
/// </summary>
public interface IAddProcessBlacklistHost
{
    int Count { get; }
    void LockBlacklist();
    AddedProcessBlacklistEntry? Add(string processName, string md5);
    void UnlockBlacklist();
    void ShowInformation(string message, string title);
}

/// <summary>Validation rules from uFrmAddProcessBlack.btnOKClick.</summary>
public static class AddProcessBlacklistRules
{
    public const int MaximumCount = 80;

    public static string? Validate(string? processName, string? rawMd5, int count)
    {
        processName ??= string.Empty;
        if (count >= MaximumCount) return "已经达到最多数量，无法添加";
        if (processName.Length == 0) return "进程名不能为空";

        // TProcessBlacklist.Add stores the MD5 as UpperCase(ProcessMD5).
        string md5 = DelphiTrim(rawMd5 ?? string.Empty).ToUpperInvariant();
        if (md5.Length == 0) return "进程MD5不能为空";
        if (md5.Length != 32) return "进程MD5长度不对";
        if (!md5.All(IsAsciiHexDigit)) return "进程MD5包含非法的字符串";
        return null;
    }

    public static bool IsAsciiHexDigit(char c) =>
        c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    /// <summary>
    /// Matches Delphi SysUtils.Trim: remove only leading and trailing UTF-16
    /// code units whose values are at most U+0020. Wider Unicode whitespace
    /// remains part of the input and therefore fails MD5 length/hex validation.
    /// </summary>
    public static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    /// <summary>Attempts insertion and returns the exact Delphi message on failure.</summary>
    public static string? TryAdd(IAddProcessBlacklistHost host, string? processName, string? rawMd5,
        out AddedProcessBlacklistEntry? added)
    {
        ArgumentNullException.ThrowIfNull(host);
        added = null;
        string name = processName ?? string.Empty;
        string md5 = DelphiTrim(rawMd5 ?? string.Empty).ToUpperInvariant();
        string? validation = Validate(name, md5, host.Count);
        if (validation is not null) return validation;

        host.LockBlacklist();
        try
        {
            added = host.Add(name, md5);
        }
        finally
        {
            host.UnlockBlacklist();
        }

        return added is null ? "进程MD5已经存在于黑名单中" : null;
    }
}

/// <summary>WinForms port of the 365x122 modal add-process-blacklist dialog.</summary>
public sealed class TFrmAddProcessBlack : Form
{
    private readonly IAddProcessBlacklistHost _host;
    private readonly TextBox _processName;
    private readonly TextBox _processMd5;

    public AddedProcessBlacklistEntry? ProcessInfo { get; private set; }

    public TFrmAddProcessBlack(IAddProcessBlacklistHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "添加进程黑名单";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(365, 122);
        Font = new Font("SimSun", 9.75f, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "进程信息", Location = new Point(6, 6), Size = new Size(353, 75) };
        group.Controls.Add(new Label { Text = "进程名：", Location = new Point(6, 22), AutoSize = true });
        group.Controls.Add(new Label { Text = "MD5值：", Location = new Point(11, 48), AutoSize = true });
        _processName = new TextBox { Location = new Point(54, 18), Size = new Size(291, 21), TabIndex = 0 };
        _processMd5 = new TextBox { Location = new Point(54, 44), Size = new Size(291, 21), MaxLength = 32, TabIndex = 1 };
        group.Controls.Add(_processName);
        group.Controls.Add(_processMd5);
        Controls.Add(group);

        var ok = new Button { Text = "确定", Location = new Point(200, 88), Size = new Size(75, 25), TabIndex = 2 };
        ok.Click += (_, _) => AcceptEntry();
        var cancel = new Button { Text = "取消", Location = new Point(284, 88), Size = new Size(75, 25), DialogResult = DialogResult.Cancel, TabIndex = 3 };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    public bool TryAccept(string processName, string md5)
    {
        string? error = AddProcessBlacklistRules.TryAdd(_host, processName, md5, out AddedProcessBlacklistEntry? added);
        if (error is not null)
        {
            _host.ShowInformation(error, "提示");
            ProcessInfo = null;
            return false;
        }

        ProcessInfo = added;
        DialogResult = DialogResult.OK;
        return true;
    }

    private void AcceptEntry()
    {
        string? error = AddProcessBlacklistRules.Validate(_processName.Text, _processMd5.Text, _host.Count);
        if (error is not null)
        {
            _host.ShowInformation(error, "提示");
            if (_host.Count >= AddProcessBlacklistRules.MaximumCount || _processName.Text.Length == 0)
                _processName.Focus();
            else
                _processMd5.Focus();
            return;
        }

        if (TryAccept(_processName.Text, _processMd5.Text)) return;

        _processMd5.Focus();
    }

    /// <summary>Creates and displays the modal form, returning an item only on OK.</summary>
    public static bool ShowAddProcessBlack(IWin32Window? owner, IAddProcessBlacklistHost host,
        out AddedProcessBlacklistEntry? processInfo)
    {
        using var form = new TFrmAddProcessBlack(host);
        bool accepted = form.ShowDialog(owner) == DialogResult.OK;
        processInfo = accepted ? form.ProcessInfo : null;
        return accepted;
    }
}
