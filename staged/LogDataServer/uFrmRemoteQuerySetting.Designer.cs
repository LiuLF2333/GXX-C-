#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LogDataServer;

public sealed partial class RemoteQuerySettingsForm
{
    private IContainer? components = null;
    private Label _portHint = null!;
    private Label _ipHint = null!;
    private NumericUpDown _port = null!;
    private TextBox _password = null!;
    private ListBox _allowedIps = null!;
    private Button _okButton = null!;
    private ContextMenuStrip _ipMenu = null!;
    private ToolStripMenuItem _addIpItem = null!;
    private ToolStripMenuItem _deleteIpItem = null!;
    private ToolStripMenuItem _clearIpItem = null!;
    private GroupBox _settingsGroup = null!;
    private GroupBox _allowedGroup = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this._portHint = new Label();
        this._ipHint = new Label();
        this._settingsGroup = new GroupBox();
        var portLabel = new Label();
        var passwordLabel = new Label();
        this._password = new TextBox();
        this._port = new NumericUpDown();
        this._allowedGroup = new GroupBox();
        this._allowedIps = new ListBox();
        this._okButton = new Button();
        this._ipMenu = new ContextMenuStrip(this.components);
        this._addIpItem = new ToolStripMenuItem();
        this._deleteIpItem = new ToolStripMenuItem();
        this._clearIpItem = new ToolStripMenuItem();
        ((ISupportInitialize)this._port).BeginInit();
        this._settingsGroup.SuspendLayout();
        this._allowedGroup.SuspendLayout();
        this.SuspendLayout();

        this._portHint.AutoSize = false;
        this._portHint.Location = new Point(213, 87);
        this._portHint.Name = "lbl1";
        this._portHint.Size = new Size(138, 12);
        this._portHint.TabIndex = 0;
        this._portHint.Text = "端口为0关闭远程管理功能";
        this._portHint.ForeColor = Color.Blue;
        this._portHint.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        this._ipHint.AutoSize = false;
        this._ipHint.Location = new Point(213, 106);
        this._ipHint.Name = "lbl2";
        this._ipHint.Size = new Size(180, 12);
        this._ipHint.TabIndex = 1;
        this._ipHint.Text = "无连接IP限制时，可以任意IP连接";
        this._ipHint.ForeColor = Color.Blue;
        this._ipHint.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        this._settingsGroup.Controls.Add(portLabel);
        this._settingsGroup.Controls.Add(passwordLabel);
        this._settingsGroup.Controls.Add(this._password);
        this._settingsGroup.Controls.Add(this._port);
        this._settingsGroup.Location = new Point(214, 6);
        this._settingsGroup.Name = "grp2";
        this._settingsGroup.Size = new Size(180, 77);
        this._settingsGroup.TabIndex = 0;
        this._settingsGroup.TabStop = false;
        this._settingsGroup.Text = "远程查询设置";

        portLabel.Location = new Point(9, 21);
        portLabel.Name = "lbl3";
        portLabel.Size = new Size(52, 13);
        portLabel.TabIndex = 0;
        portLabel.Text = "查询端口:";
        passwordLabel.Location = new Point(9, 47);
        passwordLabel.Name = "lbl4";
        passwordLabel.Size = new Size(52, 13);
        passwordLabel.TabIndex = 1;
        passwordLabel.Text = "查询密码:";

        this._password.Location = new Point(65, 43);
        this._password.Name = "edtPassword";
        this._password.Size = new Size(105, 21);
        this._password.MaxLength = 30;
        this._password.TabIndex = 0;
        this._port.Location = new Point(64, 16);
        this._port.Name = "sePort";
        this._port.Size = new Size(105, 22);
        this._port.Minimum = 0;
        this._port.Maximum = 65535;
        this._port.TabIndex = 1;

        this._allowedGroup.Controls.Add(this._allowedIps);
        this._allowedGroup.Location = new Point(6, 6);
        this._allowedGroup.Name = "grp1";
        this._allowedGroup.Size = new Size(195, 214);
        this._allowedGroup.TabIndex = 1;
        this._allowedGroup.TabStop = false;
        this._allowedGroup.Text = "允许连接IP";
        this._allowedIps.ContextMenuStrip = this._ipMenu;
        this._allowedIps.IntegralHeight = true;
        this._allowedIps.ItemHeight = 13;
        this._allowedIps.Location = new Point(8, 16);
        this._allowedIps.Name = "lstControlIPList";
        this._allowedIps.Size = new Size(178, 191);
        this._allowedIps.TabIndex = 0;

        this._ipMenu.Items.AddRange(new ToolStripItem[] { this._addIpItem, this._deleteIpItem, this._clearIpItem });
        this._addIpItem.Name = "mniIPAdd";
        this._addIpItem.Text = "增加(&A)";
        this._deleteIpItem.Name = "mniIPDelete";
        this._deleteIpItem.Text = "删除(&D)";
        this._clearIpItem.Name = "mniIPClear";
        this._clearIpItem.Text = "清空(&C)";

        this._okButton.Location = new Point(319, 195);
        this._okButton.Name = "btnOK";
        this._okButton.Size = new Size(75, 25);
        this._okButton.TabIndex = 2;
        this._okButton.Text = "确定";
        this._okButton.UseVisualStyleBackColor = true;

        this.AutoScaleDimensions = new SizeF(6F, 13F);
        this.AutoScaleMode = AutoScaleMode.Font;
        this.ClientSize = new Size(403, 227);
        this.Controls.Add(this._portHint);
        this.Controls.Add(this._ipHint);
        this.Controls.Add(this._settingsGroup);
        this.Controls.Add(this._allowedGroup);
        this.Controls.Add(this._okButton);
        this.Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.Name = "FrmRemoteQuerySetting";
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "远程查询设置";
        this.AcceptButton = this._okButton;
        this._allowedGroup.ResumeLayout(false);
        this._settingsGroup.ResumeLayout(false);
        this._settingsGroup.PerformLayout();
        ((ISupportInitialize)this._port).EndInit();
        this.ResumeLayout(false);
    }
}
