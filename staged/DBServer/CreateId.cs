using System;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// WinForms port of DBServer/CreateId.pas. The Delphi unit and DFM define only a modal
/// Id/password dialog: OK and Cancel use the standard modal results and FormShow focuses EdId.
/// They contain no identifier allocation, database write, concurrency, retry, or persistence
/// code. Those operations must be owned by the caller that shows this dialog.
/// </summary>
public sealed class CreateIdDialog : Form
{
    private readonly Label _idLabel;
    private readonly Label _passwordLabel;
    private readonly Button _okButton;
    private readonly Button _cancelButton;

    public CreateIdDialog()
    {
        Text = "新建帐号";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(237, 135);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        _idLabel = new Label
        {
            Name = "Label1",
            AutoSize = true,
            Location = new Point(23, 26),
            Text = "帐号:"
        };
        IdTextBox = new TextBox
        {
            Name = "EdId",
            AutoSize = false,
            Location = new Point(60, 22),
            Size = new Size(149, 20),
            TabIndex = 0
        };

        _passwordLabel = new Label
        {
            Name = "Label2",
            AutoSize = true,
            Location = new Point(23, 56),
            Text = "密码:"
        };
        PasswordTextBox = new TextBox
        {
            Name = "EdPasswd",
            AutoSize = false,
            Location = new Point(60, 51),
            Size = new Size(149, 20),
            TabIndex = 1
        };

        _okButton = new Button
        {
            Name = "BitBtn1",
            Location = new Point(19, 88),
            Size = new Size(92, 27),
            Text = "确定(&O)",
            DialogResult = DialogResult.OK,
            TabIndex = 2
        };
        _cancelButton = new Button
        {
            Name = "BitBtn2",
            Location = new Point(124, 88),
            Size = new Size(92, 27),
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            TabIndex = 3
        };

        AcceptButton = _okButton;
        CancelButton = _cancelButton;
        Controls.AddRange(new Control[]
        {
            _idLabel, IdTextBox, _passwordLabel, PasswordTextBox, _okButton, _cancelButton
        });

        Shown += FormShow;
    }

    public TextBox IdTextBox { get; }
    public TextBox PasswordTextBox { get; }

    /// <summary>Equivalent to Delphi TFrmCreateId.FormShow.</summary>
    public void FormShow(object? sender, EventArgs e) => IdTextBox.Focus();
}
