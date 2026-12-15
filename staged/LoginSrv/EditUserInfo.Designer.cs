#nullable enable

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

public sealed partial class EditUserInfoForm
{
    private TextBox _edtAccountName = null!;
    private TextBox _edtPassword = null!;
    private TextBox _edtUserName = null!;
    private TextBox _edtIDCard = null!;
    private TextBox _edtBirthday = null!;
    private TextBox _edtQuestions1 = null!;
    private TextBox _edtAnswers1 = null!;
    private TextBox _edtQuestions2 = null!;
    private TextBox _edtAnswers2 = null!;
    private TextBox _edtPhone = null!;
    private TextBox _edtMobilePhone = null!;
    private TextBox _edtMail = null!;
    private TextBox _edtMemo = null!;
    private TextBox _edtL2Password = null!;
    private CheckBox _chkEditAccount = null!;
    private Button _accept = null!;
    private Button _cancel = null!;
    private Button _unlock = null!;

    private void InitializeComponent()
    {
        this._edtAccountName = CreateEdit("edtAccountName", 10, 16, 121);
        this._edtPassword = CreateEdit("edtPassword", 10, 40, 121);
        this._edtUserName = CreateEdit("edtUserName", 20, 64, 121);
        this._edtIDCard = CreateEdit("edtIDCard", 14, 88, 121);
        this._edtBirthday = CreateEdit("edtBirthday", 10, 112, 121);
        this._edtQuestions1 = CreateEdit("edtQuestions1", 20, 136, 200);
        this._edtAnswers1 = CreateEdit("edtAnswers1", 12, 160, 200);
        this._edtQuestions2 = CreateEdit("edtQuestions2", 20, 184, 200);
        this._edtAnswers2 = CreateEdit("edtAnswers2", 12, 208, 200);
        this._edtPhone = CreateEdit("edtPhone", 14, 232, 121);
        this._edtMobilePhone = CreateEdit("edtMobilePhone", 13, 256, 121);
        this._edtMemo = CreateEdit("edtMemo", 20, 280, 200);
        this._edtMail = CreateEdit("edtMail", 40, 304, 200);
        this._edtL2Password = CreateEdit("edtL2Password", 20, 328, 200);
        this._chkEditAccount = new CheckBox
        {
            Name = "chkEditAccount", Text = "编辑账户资料", Location = new Point(222, 14),
            Size = new Size(78, 17), AutoSize = false, TabIndex = 16
        };
        this._accept = new Button
        {
            Name = "Button1", Text = "确定(&O)", Location = new Point(153, 356),
            Size = new Size(66, 25), TabIndex = 14, UseVisualStyleBackColor = true
        };
        this._cancel = new Button
        {
            Name = "Button2", Text = "取消(&C)", Location = new Point(224, 356),
            Size = new Size(66, 25), TabIndex = 15, DialogResult = DialogResult.Cancel,
            UseVisualStyleBackColor = true
        };
        this._unlock = new Button
        {
            Name = "Button3", Text = "解锁(&U)", Location = new Point(228, 107),
            Size = new Size(69, 25), TabIndex = 17, DialogResult = DialogResult.Cancel,
            UseVisualStyleBackColor = true
        };

        AddLabel("Label1", "帐户名称:", 12, 20, 60, 12);
        AddLabel("Label2", "密码:", 24, 44, 48, 12);
        AddLabel("Label3", "用户名:", 12, 68, 60, 12);
        AddLabel("Label9", "身份证:", 8, 92, 64, 12);
        AddLabel("Label4", "生日:", 24, 116, 48, 12);
        AddLabel("Label6", "安全问题一:", 8, 140, 64, 12);
        AddLabel("Label7", "安全答案一:", 8, 164, 64, 12);
        AddLabel("Label10", "安全问题二:", 8, 188, 64, 12);
        AddLabel("Label11", "安全答案二:", 8, 212, 64, 12);
        AddLabel("Label5", "电话:", 24, 236, 48, 12);
        AddLabel("Label12", "移动电话:", 8, 260, 64, 12);
        AddLabel("Label13", "备注:", 24, 284, 48, 12);
        AddLabel("Label8", "邮箱:", 24, 308, 48, 12);
        AddLabel("Label14", "二级密码:", 8, 332, 64, 12);

        this.Name = "FrmUserInfoEdit";
        this.Text = "账户信息编辑";
        this.StartPosition = FormStartPosition.CenterParent;
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MinimizeBox = true;
        this.MaximizeBox = false;
        this.ShowInTaskbar = false;
        this.ClientSize = new Size(305, 387);
        this.AutoScaleMode = AutoScaleMode.None;
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.Controls.AddRange(new Control[]
        {
            _edtAccountName, _edtPassword, _edtUserName, _edtIDCard, _edtBirthday,
            _edtQuestions1, _edtAnswers1, _edtQuestions2, _edtAnswers2, _edtPhone,
            _edtMobilePhone, _edtMail, _edtMemo, _edtL2Password, _chkEditAccount,
            _accept, _cancel, _unlock
        });
        this.AcceptButton = this._accept;
        this.CancelButton = this._cancel;
    }

    private static TextBox CreateEdit(string name, int maxLength, int top, int width) => new()
    {
        Name = name,
        Location = new Point(78, top),
        Size = new Size(width, 20),
        MaxLength = maxLength,
        TabStop = true
    };

    private void AddLabel(string name, string text, int left, int top, int width, int height)
    {
        Controls.Add(new Label
        {
            Name = name,
            Text = text,
            Location = new Point(left, top),
            Size = new Size(width, height),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight
        });
    }
}
