using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Host boundary for the VCL modal dialog and its message box.</summary>
public interface ICreateChrHost
{
    DialogResult ShowModal(Form form);
    void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption);
}

/// <summary>Default Windows host; a caller can inject a test or application-owned host.</summary>
public sealed class WinFormsCreateChrHost : ICreateChrHost
{
    public DialogResult ShowModal(Form form) => form.ShowDialog();

    public void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption) =>
        MessageBox.Show(owner, message, caption, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
}

/// <summary>
/// Port of DBServer/CreateChr.pas. The Delphi unit is a modal data-entry form only;
/// account/database creation happens in its caller. The misspelled source method name
/// <see cref="IncputChrInfo"/> is retained for source compatibility.
/// </summary>
public sealed class TFrmCreateChr : Form
{
    private readonly ICreateChrHost _host;
    private readonly TextBox _edUserId = new() { Name = "EdUserId", TabIndex = 0 };
    private readonly TextBox _edChrName = new() { Name = "EdChrName", TabIndex = 1 };
    private readonly TextBox _editSelectId = new() { Name = "EditSelectID", TabIndex = 4, Text = "0" };

    public TFrmCreateChr(ICreateChrHost? host = null)
    {
        _host = host ?? new WinFormsCreateChrHost();
        InitializeFromDfm();
        Shown += (_, _) => _edUserId.Focus();
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string sUserId { get; set; } = string.Empty;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string sChrName { get; set; } = string.Empty;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int nSelectID { get; set; }

    // Exposed as read-only references so an owning UI/tests can configure the same fields.
    public TextBox EdUserId => _edUserId;
    public TextBox EdChrName => _edChrName;
    public TextBox EditSelectID => _editSelectId;

    /// <summary>Collects the information using the original modal/validation sequence.</summary>
    public bool IncputChrInfo()
    {
        sUserId = string.Empty;
        sChrName = string.Empty;
        return GetInputInfo();
    }

    private bool GetInputInfo()
    {
        _edUserId.Text = sUserId;
        _edChrName.Text = sChrName;
        if (_host.ShowModal(this) != DialogResult.OK)
            return false;

        sUserId = Wave9_003_CreateChrInputPolicy.Trim(_edUserId.Text);
        sChrName = Wave9_003_CreateChrInputPolicy.Trim(_edChrName.Text);
        nSelectID = ParseDelphiInt32OrDefault(Wave9_003_CreateChrInputPolicy.Trim(_editSelectId.Text), -1);
        if (nSelectID < 0)
        {
            _host.ShowInvalidSelectionId(this, "选择ID输入不正确！！！", "确认信息");
            return false;
        }
        return true;
    }

    /// <summary>Delphi SysUtils.StrToIntDef-compatible decimal/hex parsing and fallback.</summary>
    internal static int ParseDelphiInt32OrDefault(string text, int fallback)
    {
        ReadOnlySpan<char> value = (text ?? string.Empty).AsSpan();
        while (!value.IsEmpty && value[0] == ' ') value = value[1..];
        if (value.IsEmpty) return fallback;

        bool negative = false;
        if (value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.IsEmpty || value[0] is '+' or '-') return fallback;
        }

        bool hexadecimal = false;
        if (value[0] == '$')
        {
            hexadecimal = true;
            value = value[1..];
        }
        else if (value.Length >= 2 && value[0] == '0' && value[1] is 'x' or 'X')
        {
            hexadecimal = true;
            value = value[2..];
        }
        else if (value[0] is 'x' or 'X')
        {
            hexadecimal = true;
            value = value[1..];
        }

        if (value.IsEmpty) return fallback;
        if (hexadecimal)
        {
            if (!uint.TryParse(value, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return fallback;
            int signed = unchecked((int)raw);
            return negative ? unchecked(-signed) : signed;
        }

        if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude))
            return fallback;
        if (negative)
            return magnitude <= 0x80000000u ? unchecked((int)-(long)magnitude) : fallback;
        return magnitude <= int.MaxValue ? (int)magnitude : fallback;
    }

    private void InitializeFromDfm()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(250, 130);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "创建人物信息";
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);

        Controls.Add(new Label { Left = 18, Top = 18, Width = 54, Height = 16, Text = "用户ID：" });
        Controls.Add(new Label { Left = 18, Top = 42, Width = 54, Height = 16, Text = "人物名：" });
        Controls.Add(new Label { Left = 18, Top = 66, Width = 42, Height = 16, Text = "选择ID:" });

        ConfigureEdit(_edUserId, 14);
        ConfigureEdit(_edChrName, 37);
        ConfigureEdit(_editSelectId, 61);
        Controls.Add(_edUserId);
        Controls.Add(_edChrName);
        Controls.Add(_editSelectId);

        var ok = new Button
        {
            Name = "BitBtnOK", Left = 23, Top = 90, Width = 93, Height = 31,
            Text = "确定(&O)", DialogResult = DialogResult.OK, TabIndex = 2
        };
        var cancel = new Button
        {
            Name = "BitBtnCancel", Left = 137, Top = 90, Width = 92, Height = 31,
            Text = "取消(&C)", DialogResult = DialogResult.Cancel, TabIndex = 3
        };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
        ResumeLayout(false);
    }

    private static void ConfigureEdit(TextBox edit, int top)
    {
        edit.Left = 80;
        edit.Top = top;
        edit.Width = 149;
        edit.Height = 20;
    }
}
