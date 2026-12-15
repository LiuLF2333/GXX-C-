#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LogDataServer.App;

internal sealed partial class LogDataServerForm
{
    private IContainer? components;
    private MenuStrip _mainMenu = null!;
    private ToolStripMenuItem _controlMenu = null!;
    private ToolStripMenuItem _start = null!;
    private ToolStripMenuItem _stop = null!;
    private ToolStripMenuItem _queryMenu = null!;
    private ToolStripMenuItem _remoteSettingsMenu = null!;
    private TextBox _log = null!;
    private StatusStrip _statusBar = null!;
    private ToolStripStatusLabel _status = null!;

    private void InitializeComponent()
    {
        components = new Container();
        _mainMenu = new MenuStrip();
        _controlMenu = new ToolStripMenuItem("控制(&C)");
        _start = new ToolStripMenuItem("启动服务(&S)") { Enabled = true };
        _stop = new ToolStripMenuItem("停止服务(&T)") { Enabled = false };
        _queryMenu = new ToolStripMenuItem("查询日志(&Q)");
        _remoteSettingsMenu = new ToolStripMenuItem("远程查询设置(&S)");
        _log = new TextBox();
        _statusBar = new StatusStrip();
        _status = new ToolStripStatusLabel();
        SuspendLayout();
        _mainMenu.Items.AddRange(new ToolStripItem[] { _controlMenu });
        _controlMenu.DropDownItems.AddRange(new ToolStripItem[] { _start, _stop, new ToolStripSeparator(), _queryMenu, _remoteSettingsMenu });
        _log.BackColor = Color.Black;
        _log.ForeColor = Color.Lime;
        _log.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        _log.Multiline = true;
        _log.ReadOnly = true;
        _log.ScrollBars = ScrollBars.Vertical;
        _log.Dock = DockStyle.Fill;
        _status.Text = "";
        _status.Spring = true;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _statusBar.Items.Add(_status);
        _statusBar.Dock = DockStyle.Bottom;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(348, 155);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.WindowsDefaultLocation;
        Text = "日志服务";
        MainMenuStrip = _mainMenu;
        Controls.Add(_log);
        Controls.Add(_statusBar);
        Controls.Add(_mainMenu);
        ResumeLayout(false);
        PerformLayout();
    }

}
