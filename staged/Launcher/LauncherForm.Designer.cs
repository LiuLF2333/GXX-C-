#nullable enable

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.Launcher;

public sealed partial class LauncherForm
{
    private Label _serverLabel = null!;
    private Label _portLabel = null!;
    private Label _screenLabel = null!;
    private Label _multiLabel = null!;
    private Label _versionLabel = null!;
    private Label _clientLabel = null!;
    private TextBox _hostBox = null!;
    private TextBox _portBox = null!;
    private ComboBox _screenBox = null!;
    private TextBox _multiBox = null!;
    private ComboBox _versionBox = null!;
    private CheckBox _windowCheck = null!;
    private CheckBox _vsyncCheck = null!;
    private TextBox _clientBox = null!;
    private Button _browseButton = null!;
    private Button _launchButton = null!;
    private TextBox _log = null!;

    private void InitializeComponent()
    {
        this._serverLabel = new Label();
        this._portLabel = new Label();
        this._screenLabel = new Label();
        this._multiLabel = new Label();
        this._versionLabel = new Label();
        this._clientLabel = new Label();
        this._hostBox = new TextBox();
        this._portBox = new TextBox();
        this._screenBox = new ComboBox();
        this._multiBox = new TextBox();
        this._versionBox = new ComboBox();
        this._windowCheck = new CheckBox();
        this._vsyncCheck = new CheckBox();
        this._clientBox = new TextBox();
        this._browseButton = new Button();
        this._launchButton = new Button();
        this._log = new TextBox();
        this.SuspendLayout();

        this._serverLabel.AutoSize = false;
        this._serverLabel.Location = new Point(14, 17);
        this._serverLabel.Name = "ServerAddressLabel";
        this._serverLabel.Size = new Size(66, 18);
        this._serverLabel.Text = "服务器地址";
        this._serverLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._portLabel.AutoSize = false;
        this._portLabel.Location = new Point(250, 17);
        this._portLabel.Name = "LoginPortLabel";
        this._portLabel.Size = new Size(55, 18);
        this._portLabel.Text = "登录端口";
        this._portLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._screenLabel.AutoSize = false;
        this._screenLabel.Location = new Point(14, 47);
        this._screenLabel.Name = "ScreenModeLabel";
        this._screenLabel.Size = new Size(66, 18);
        this._screenLabel.Text = "游戏分辨率";
        this._screenLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._multiLabel.AutoSize = false;
        this._multiLabel.Location = new Point(250, 47);
        this._multiLabel.Name = "MultiClientLabel";
        this._multiLabel.Size = new Size(55, 18);
        this._multiLabel.Text = "多开数量";
        this._multiLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._versionLabel.AutoSize = false;
        this._versionLabel.Location = new Point(14, 77);
        this._versionLabel.Name = "ClientVersionLabel";
        this._versionLabel.Size = new Size(66, 18);
        this._versionLabel.Text = "客户端版本";
        this._versionLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._clientLabel.AutoSize = false;
        this._clientLabel.Location = new Point(14, 109);
        this._clientLabel.Name = "ClientPathLabel";
        this._clientLabel.Size = new Size(66, 18);
        this._clientLabel.Text = "客户端路径";
        this._clientLabel.TextAlign = ContentAlignment.MiddleLeft;

        this._hostBox.Location = new Point(82, 14);
        this._hostBox.Name = "HostEdit";
        this._hostBox.Size = new Size(150, 23);
        this._hostBox.Text = "127.0.0.1";

        this._portBox.Location = new Point(310, 14);
        this._portBox.MaxLength = 5;
        this._portBox.Name = "PortEdit";
        this._portBox.Size = new Size(60, 23);
        this._portBox.Text = "7000";

        this._screenBox.DropDownStyle = ComboBoxStyle.DropDownList;
        this._screenBox.FormattingEnabled = true;
        this._screenBox.Items.AddRange(ScreenModes);
        this._screenBox.Location = new Point(82, 44);
        this._screenBox.Name = "ScreenModeCombo";
        this._screenBox.Size = new Size(150, 23);
        this._screenBox.SelectedIndex = 1;

        this._multiBox.Location = new Point(310, 44);
        this._multiBox.MaxLength = 2;
        this._multiBox.Name = "MultiClientEdit";
        this._multiBox.Size = new Size(60, 23);
        this._multiBox.Text = "3";

        this._versionBox.DropDownStyle = ComboBoxStyle.DropDownList;
        this._versionBox.FormattingEnabled = true;
        this._versionBox.Items.AddRange(VersionNames);
        this._versionBox.Location = new Point(82, 74);
        this._versionBox.Name = "ClientVersionCombo";
        this._versionBox.Size = new Size(150, 23);
        this._versionBox.SelectedIndex = 3;

        this._windowCheck.AutoSize = false;
        this._windowCheck.Location = new Point(250, 76);
        this._windowCheck.Name = "WindowModeCheck";
        this._windowCheck.Size = new Size(100, 20);
        this._windowCheck.Text = "窗口模式";
        this._windowCheck.Checked = true;
        this._windowCheck.UseVisualStyleBackColor = true;

        this._vsyncCheck.AutoSize = false;
        this._vsyncCheck.Location = new Point(360, 76);
        this._vsyncCheck.Name = "VSyncCheck";
        this._vsyncCheck.Size = new Size(100, 20);
        this._vsyncCheck.Text = "垂直同步";
        this._vsyncCheck.Checked = true;
        this._vsyncCheck.UseVisualStyleBackColor = true;

        this._clientBox.Location = new Point(82, 106);
        this._clientBox.Name = "ClientPathEdit";
        this._clientBox.Size = new Size(290, 23);
        this._clientBox.Text = System.IO.Path.Combine(AppContext.BaseDirectory, "Client.exe");

        this._browseButton.Location = new Point(380, 105);
        this._browseButton.Name = "BrowseButton";
        this._browseButton.Size = new Size(76, 25);
        this._browseButton.Text = "浏览...";
        this._browseButton.UseVisualStyleBackColor = true;

        this._launchButton.Location = new Point(14, 140);
        this._launchButton.Name = "LaunchButton";
        this._launchButton.Size = new Size(110, 30);
        this._launchButton.Text = "启动游戏";
        this._launchButton.UseVisualStyleBackColor = true;

        this._log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        this._log.Location = new Point(14, 178);
        this._log.Multiline = true;
        this._log.Name = "LauncherLog";
        this._log.ReadOnly = true;
        this._log.ScrollBars = ScrollBars.Vertical;
        this._log.Size = new Size(442, 108);
        this._log.WordWrap = true;

        this.AcceptButton = this._launchButton;
        this.AutoScaleMode = AutoScaleMode.Font;
        this.ClientSize = new Size(470, 300);
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
        this.Controls.Add(this._serverLabel);
        this.Controls.Add(this._portLabel);
        this.Controls.Add(this._screenLabel);
        this.Controls.Add(this._multiLabel);
        this.Controls.Add(this._versionLabel);
        this.Controls.Add(this._clientLabel);
        this.Controls.Add(this._hostBox);
        this.Controls.Add(this._portBox);
        this.Controls.Add(this._screenBox);
        this.Controls.Add(this._multiBox);
        this.Controls.Add(this._versionBox);
        this.Controls.Add(this._windowCheck);
        this.Controls.Add(this._vsyncCheck);
        this.Controls.Add(this._clientBox);
        this.Controls.Add(this._browseButton);
        this.Controls.Add(this._launchButton);
        this.Controls.Add(this._log);
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
        this.Name = "LauncherForm";
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Text = "Client.exe 启动器";
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
