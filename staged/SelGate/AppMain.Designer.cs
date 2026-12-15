#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.SelGate;

[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class TFrmMain
{
    private ToolStripMenuItem MENU_CONTROL = null!;
    private ToolStripMenuItem MENU_OPTION = null!;
    private ToolStripMenuItem MENU_VIEW_HELP = null!;
    private ToolStripMenuItem MENU_CONTROL_LINE2 = null!;
    private ToolStripMenuItem MENU_CONTROL_START = null!;
    private ToolStripMenuItem MENU_CONTROL_STOP = null!;
    private ToolStripMenuItem MENU_CONTROL_RELOADCONFIG = null!;
    private ToolStripMenuItem MENU_CONTROL_CLEAELOG = null!;
    private ToolStripMenuItem MENU_OPTION_GENERAL = null!;
    private ToolStripMenuItem MENU_OPTION_IPFILTER = null!;
    private ToolStripMenuItem MENU_VIEW_HELP_ABOUT = null!;
    private ToolStripMenuItem MENU_CONTROL_EXIT = null!;
    private System.Windows.Forms.SplitContainer _contentSplit = null!;
    private ToolStripStatusLabel _connectionStatus = null!;
    private DataGridViewTextBoxColumn gridIp = null!;
    private DataGridViewTextBoxColumn gridPort = null!;
    private DataGridViewTextBoxColumn gridStatus = null!;
    private DataGridViewTextBoxColumn gridTraffic = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this._menu = new MenuStrip();
        this.MENU_CONTROL = new ToolStripMenuItem();
        this.MENU_CONTROL_START = new ToolStripMenuItem();
        this.MENU_CONTROL_STOP = new ToolStripMenuItem();
        this.MENU_CONTROL_LINE2 = new ToolStripMenuItem();
        this.MENU_CONTROL_RELOADCONFIG = new ToolStripMenuItem();
        this.MENU_CONTROL_CLEAELOG = new ToolStripMenuItem();
        this.MENU_CONTROL_EXIT = new ToolStripMenuItem();
        this.MENU_OPTION = new ToolStripMenuItem();
        this.MENU_OPTION_GENERAL = new ToolStripMenuItem();
        this.MENU_OPTION_IPFILTER = new ToolStripMenuItem();
        this._logDataItem = new ToolStripMenuItem();
        this.MENU_VIEW_HELP = new ToolStripMenuItem();
        this.MENU_VIEW_HELP_ABOUT = new ToolStripMenuItem();
        this._status = new StatusStrip();
        this._connectionStatus = new ToolStripStatusLabel();
        this._contentSplit = new System.Windows.Forms.SplitContainer();
        this._logBox = new TextBox();
        this._grid = new DataGridView();
        this.gridIp = new DataGridViewTextBoxColumn();
        this.gridPort = new DataGridViewTextBoxColumn();
        this.gridStatus = new DataGridViewTextBoxColumn();
        this.gridTraffic = new DataGridViewTextBoxColumn();

        this.SuspendLayout();
        this._contentSplit.Panel1.SuspendLayout();
        this._contentSplit.Panel2.SuspendLayout();
        ((ISupportInitialize)this._contentSplit).BeginInit();
        this._contentSplit.SuspendLayout();
        ((ISupportInitialize)this._grid).BeginInit();

        this._menu.Items.AddRange(new ToolStripItem[] { this.MENU_CONTROL, this.MENU_OPTION, this.MENU_VIEW_HELP });
        this._menu.Location = new Point(0, 0);
        this._menu.Name = "MainMenu";
        this._menu.Size = new Size(362, 24);
        this._menu.TabIndex = 0;
        this._menu.Text = "MainMenu";
        this._menu.Dock = DockStyle.Top;

        this.MENU_CONTROL.DropDownItems.AddRange(new ToolStripItem[]
        {
            this.MENU_CONTROL_START, this.MENU_CONTROL_STOP, this.MENU_CONTROL_LINE2,
            this.MENU_CONTROL_RELOADCONFIG, this.MENU_CONTROL_CLEAELOG, this.MENU_CONTROL_EXIT
        });
        this.MENU_CONTROL.Name = "MENU_CONTROL";
        this.MENU_CONTROL.Size = new Size(68, 20);
        this.MENU_CONTROL.Text = "控制(&C)";
        this.MENU_CONTROL_START.Name = "MENU_CONTROL_START";
        this.MENU_CONTROL_START.Size = new Size(160, 22);
        this.MENU_CONTROL_START.Text = "启动服务(&S)";
        this.MENU_CONTROL_STOP.Name = "MENU_CONTROL_STOP";
        this.MENU_CONTROL_STOP.Size = new Size(160, 22);
        this.MENU_CONTROL_STOP.Text = "停止服务(&T)";
        this.MENU_CONTROL_STOP.Enabled = false;
        this.MENU_CONTROL_LINE2.Name = "MENU_CONTROL_LINE2";
        this.MENU_CONTROL_LINE2.Size = new Size(157, 6);
        this.MENU_CONTROL_LINE2.Text = "-";
        this.MENU_CONTROL_LINE2.Enabled = false;
        this.MENU_CONTROL_RELOADCONFIG.Name = "MENU_CONTROL_RELOADCONFIG";
        this.MENU_CONTROL_RELOADCONFIG.Size = new Size(160, 22);
        this.MENU_CONTROL_RELOADCONFIG.Text = "重加载配置(&C)";
        this.MENU_CONTROL_CLEAELOG.Name = "MENU_CONTROL_CLEAELOG";
        this.MENU_CONTROL_CLEAELOG.Size = new Size(160, 22);
        this.MENU_CONTROL_CLEAELOG.Text = "清除日志(&C)";
        this.MENU_CONTROL_EXIT.Name = "MENU_CONTROL_EXIT";
        this.MENU_CONTROL_EXIT.Size = new Size(160, 22);
        this.MENU_CONTROL_EXIT.Text = "退出(&E)";

        this.MENU_OPTION.DropDownItems.AddRange(new ToolStripItem[]
        {
            this.MENU_OPTION_GENERAL, this.MENU_OPTION_IPFILTER, this._logDataItem
        });
        this.MENU_OPTION.Name = "MENU_OPTION";
        this.MENU_OPTION.Size = new Size(68, 20);
        this.MENU_OPTION.Text = "选项(&O)";
        this.MENU_OPTION_GENERAL.Name = "MENU_OPTION_GENERAL";
        this.MENU_OPTION_GENERAL.Size = new Size(160, 22);
        this.MENU_OPTION_GENERAL.Text = "基本参数(&G)";
        this.MENU_OPTION_IPFILTER.Name = "MENU_OPTION_IPFILTER";
        this.MENU_OPTION_IPFILTER.Size = new Size(160, 22);
        this.MENU_OPTION_IPFILTER.Text = "安全过滤(&S)";
        this._logDataItem.Name = "mmiLogData";
        this._logDataItem.Size = new Size(160, 22);
        this._logDataItem.Text = "记录日志(&L)";
        this._logDataItem.CheckOnClick = false;

        this.MENU_VIEW_HELP.DropDownItems.AddRange(new ToolStripItem[] { this.MENU_VIEW_HELP_ABOUT });
        this.MENU_VIEW_HELP.Name = "MENU_VIEW_HELP";
        this.MENU_VIEW_HELP.Size = new Size(68, 20);
        this.MENU_VIEW_HELP.Text = "帮助(&H)";
        this.MENU_VIEW_HELP_ABOUT.Name = "MENU_VIEW_HELP_ABOUT";
        this.MENU_VIEW_HELP_ABOUT.Size = new Size(160, 22);
        this.MENU_VIEW_HELP_ABOUT.Text = "关于(&A)";

        this._status.Items.AddRange(new ToolStripItem[] { this._connectionStatus });
        this._status.Dock = DockStyle.Bottom;
        this._status.Name = "StatusBar";
        this._status.ShowItemToolTips = false;
        this._status.SizingGrip = false;
        this._status.Size = new Size(362, 19);
        this._status.TabIndex = 3;
        this._connectionStatus.Name = "StatusPanel0";
        this._connectionStatus.AutoSize = false;
        this._connectionStatus.Size = new Size(50, 14);
        this._connectionStatus.Text = "";
        this._connectionStatus.TextAlign = ContentAlignment.MiddleCenter;

        this._contentSplit.Dock = DockStyle.Fill;
        this._contentSplit.Location = new Point(0, 24);
        this._contentSplit.Name = "Splitter";
        this._contentSplit.Orientation = Orientation.Horizontal;
        this._contentSplit.SplitterWidth = 3;
        this._contentSplit.IsSplitterFixed = false;
        this._contentSplit.Panel1MinSize = 0;
        this._contentSplit.Panel2MinSize = 0;
        this._contentSplit.Size = new Size(362, 232);
        this._contentSplit.SplitterDistance = 146;
        this._contentSplit.TabIndex = 1;

        this._logBox.AcceptsReturn = true;
        this._logBox.AcceptsTab = true;
        this._logBox.BackColor = Color.Black;
        this._logBox.BorderStyle = BorderStyle.None;
        this._logBox.Dock = DockStyle.Fill;
        this._logBox.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this._logBox.ForeColor = Color.Lime;
        this._logBox.Multiline = true;
        this._logBox.Name = "MemoLog";
        this._logBox.ReadOnly = true;
        this._logBox.ScrollBars = ScrollBars.None;
        this._logBox.Size = new Size(362, 146);
        this._logBox.TabIndex = 2;
        this._logBox.WordWrap = true;

        this._grid.AllowUserToAddRows = false;
        this._grid.AllowUserToDeleteRows = false;
        this._grid.AllowUserToOrderColumns = false;
        this._grid.AllowUserToResizeColumns = false;
        this._grid.AllowUserToResizeRows = false;
        this._grid.BackgroundColor = SystemColors.Window;
        this._grid.BorderStyle = BorderStyle.Fixed3D;
        this._grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        this._grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        this._grid.ColumnHeadersHeight = 20;
        this._grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        this._grid.Columns.AddRange(new DataGridViewColumn[] { this.gridIp, this.gridPort, this.gridStatus, this.gridTraffic });
        this._grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        this._grid.DefaultCellStyle.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this._grid.Dock = DockStyle.Fill;
        this._grid.EditMode = DataGridViewEditMode.EditProgrammatically;
        this._grid.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this._grid.MultiSelect = false;
        this._grid.Name = "GridSocketInfo";
        this._grid.ReadOnly = true;
        this._grid.RowHeadersVisible = false;
        this._grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        this._grid.RowTemplate.Height = 15;
        this._grid.ScrollBars = ScrollBars.None;
        this._grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        this._grid.Size = new Size(362, 83);
        this._grid.TabIndex = 0;
        this._grid.Rows.Add(8);

        this.gridIp.HeaderText = "网关地址";
        this.gridIp.Name = "ip";
        this.gridIp.ReadOnly = true;
        this.gridIp.Width = 107;
        this.gridPort.HeaderText = "端口";
        this.gridPort.Name = "port";
        this.gridPort.ReadOnly = true;
        this.gridPort.Width = 42;
        this.gridStatus.HeaderText = "连接状态";
        this.gridStatus.Name = "state";
        this.gridStatus.ReadOnly = true;
        this.gridStatus.Width = 53;
        this.gridTraffic.HeaderText = "通讯";
        this.gridTraffic.Name = "traffic";
        this.gridTraffic.ReadOnly = true;
        this.gridTraffic.Width = 105;

        this._contentSplit.Panel1.Controls.Add(this._logBox);
        this._contentSplit.Panel2.Controls.Add(this._grid);
        this.Controls.Add(this._contentSplit);
        this.Controls.Add(this._status);
        this.Controls.Add(this._menu);
        this.MainMenuStrip = this._menu;
        this.AutoScaleMode = AutoScaleMode.None;
        // VCL's MainMenu does not consume ClientHeight; WinForms MenuStrip does.
        // Add the menu band so the visible Delphi content area remains 362x251.
        this.ClientSize = new Size(362, 275);
        this.Controls.SetChildIndex(this._menu, 0);
        this.Controls.SetChildIndex(this._status, 1);
        this.Controls.SetChildIndex(this._contentSplit, 2);
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.FormBorderStyle = FormBorderStyle.Sizable;
        this.Location = new Point(459, 336);
        this.MainMenuStrip = this._menu;
        this.MaximizeBox = false;
        this.MinimizeBox = true;
        this.Name = "FrmMain";
        this.StartPosition = FormStartPosition.Manual;
        this.Text = "SelGate";
        this._contentSplit.Panel1.ResumeLayout(false);
        this._contentSplit.Panel1.PerformLayout();
        this._contentSplit.Panel2.ResumeLayout(false);
        ((ISupportInitialize)this._contentSplit).EndInit();
        this._contentSplit.ResumeLayout(false);
        ((ISupportInitialize)this._grid).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
