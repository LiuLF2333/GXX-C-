#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginGate;

public sealed partial class AppMain
{
    private IContainer? components = null;
    private MenuStrip mainMenu = null!;
    private ToolStripMenuItem MENU_CONTROL = null!;
    private ToolStripMenuItem MENU_CONTROL_START = null!;
    private ToolStripMenuItem MENU_CONTROL_STOP = null!;
    private ToolStripSeparator MENU_CONTROL_LINE2 = null!;
    private ToolStripMenuItem MENU_CONTROL_RELOADCONFIG = null!;
    private ToolStripMenuItem MENU_CONTROL_CLEAELOG = null!;
    private ToolStripMenuItem MENU_CONTROL_EXIT = null!;
    private ToolStripMenuItem MENU_OPTION = null!;
    private ToolStripMenuItem MENU_OPTION_GENERAL = null!;
    private ToolStripMenuItem MENU_OPTION_IPFILTER = null!;
    private ToolStripMenuItem MENU_VIEW_HELP = null!;
    private ToolStripMenuItem MENU_VIEW_HELP_ABOUT = null!;
    private TextBox memoLog = null!;
    private DataGridView socketGrid = null!;
    private DataGridViewTextBoxColumn SocketIpColumn = null!;
    private DataGridViewTextBoxColumn SocketPortColumn = null!;
    private DataGridViewTextBoxColumn ConnectionStatusColumn = null!;
    private DataGridViewTextBoxColumn OnlineUsersColumn = null!;
    private Splitter splitter = null!;
    private StatusStrip statusBar = null!;
    private ToolStripStatusLabel statusLabel = null!;
    private System.Windows.Forms.Timer verifyTimer = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this.mainMenu = new MenuStrip();
        this.MENU_CONTROL = new ToolStripMenuItem();
        this.MENU_CONTROL_START = new ToolStripMenuItem();
        this.MENU_CONTROL_STOP = new ToolStripMenuItem();
        this.MENU_CONTROL_LINE2 = new ToolStripSeparator();
        this.MENU_CONTROL_RELOADCONFIG = new ToolStripMenuItem();
        this.MENU_CONTROL_CLEAELOG = new ToolStripMenuItem();
        this.MENU_CONTROL_EXIT = new ToolStripMenuItem();
        this.MENU_OPTION = new ToolStripMenuItem();
        this.MENU_OPTION_GENERAL = new ToolStripMenuItem();
        this.MENU_OPTION_IPFILTER = new ToolStripMenuItem();
        this.MENU_VIEW_HELP = new ToolStripMenuItem();
        this.MENU_VIEW_HELP_ABOUT = new ToolStripMenuItem();
        this.memoLog = new TextBox();
        this.socketGrid = new DataGridView();
        this.SocketIpColumn = new DataGridViewTextBoxColumn();
        this.SocketPortColumn = new DataGridViewTextBoxColumn();
        this.ConnectionStatusColumn = new DataGridViewTextBoxColumn();
        this.OnlineUsersColumn = new DataGridViewTextBoxColumn();
        this.splitter = new Splitter();
        this.statusBar = new StatusStrip();
        this.statusLabel = new ToolStripStatusLabel();
        this.verifyTimer = new System.Windows.Forms.Timer(this.components);
        ((ISupportInitialize)this.socketGrid).BeginInit();
        this.SuspendLayout();

        this.mainMenu.Dock = DockStyle.Top;
        this.mainMenu.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.mainMenu.Name = "MainMenu";
        this.mainMenu.Size = new Size(397, 24);
        this.mainMenu.Items.AddRange(new ToolStripItem[]
        {
            this.MENU_CONTROL,
            this.MENU_OPTION,
            this.MENU_VIEW_HELP
        });

        this.MENU_CONTROL.Name = "MENU_CONTROL";
        this.MENU_CONTROL.Text = "控制(&C)";
        this.MENU_CONTROL.DropDownItems.AddRange(new ToolStripItem[]
        {
            this.MENU_CONTROL_START,
            this.MENU_CONTROL_STOP,
            this.MENU_CONTROL_LINE2,
            this.MENU_CONTROL_RELOADCONFIG,
            this.MENU_CONTROL_CLEAELOG,
            this.MENU_CONTROL_EXIT
        });
        this.MENU_CONTROL_START.Name = "MENU_CONTROL_START";
        this.MENU_CONTROL_START.Text = "启动服务(&S)";
        this.MENU_CONTROL_START.Click += MENU_CONTROL_STARTClick;
        this.MENU_CONTROL_STOP.Name = "MENU_CONTROL_STOP";
        this.MENU_CONTROL_STOP.Text = "停止服务(&T)";
        this.MENU_CONTROL_STOP.Click += MENU_CONTROL_STOPClick;
        this.MENU_CONTROL_LINE2.Name = "MENU_CONTROL_LINE2";
        this.MENU_CONTROL_RELOADCONFIG.Name = "MENU_CONTROL_RELOADCONFIG";
        this.MENU_CONTROL_RELOADCONFIG.Text = "重加载配置(&C)";
        this.MENU_CONTROL_RELOADCONFIG.Click += MENU_CONTROL_RELOADCONFIGClick;
        this.MENU_CONTROL_CLEAELOG.Name = "MENU_CONTROL_CLEAELOG";
        this.MENU_CONTROL_CLEAELOG.Text = "清除日志(&C)";
        this.MENU_CONTROL_CLEAELOG.Click += MENU_CONTROL_CLEAELOGClick;
        this.MENU_CONTROL_EXIT.Name = "MENU_CONTROL_EXIT";
        this.MENU_CONTROL_EXIT.Text = "退出(&E)";
        this.MENU_CONTROL_EXIT.Click += MENU_CONTROL_EXITClick;

        this.MENU_OPTION.Name = "MENU_OPTION";
        this.MENU_OPTION.Text = "选项(&O)";
        this.MENU_OPTION.DropDownItems.AddRange(new ToolStripItem[]
        {
            this.MENU_OPTION_GENERAL,
            this.MENU_OPTION_IPFILTER
        });
        this.MENU_OPTION_GENERAL.Name = "MENU_OPTION_GENERAL";
        this.MENU_OPTION_GENERAL.Text = "基本参数(&G)";
        this.MENU_OPTION_GENERAL.Click += MENU_OPTION_GENERALClick;
        this.MENU_OPTION_IPFILTER.Name = "MENU_OPTION_IPFILTER";
        this.MENU_OPTION_IPFILTER.Text = "安全过滤(&S)";
        this.MENU_OPTION_IPFILTER.Click += MENU_OPTION_IPFILTERClick;

        this.MENU_VIEW_HELP.Name = "MENU_VIEW_HELP";
        this.MENU_VIEW_HELP.Text = "帮助(&H)";
        this.MENU_VIEW_HELP.DropDownItems.Add(this.MENU_VIEW_HELP_ABOUT);
        this.MENU_VIEW_HELP_ABOUT.Name = "MENU_VIEW_HELP_ABOUT";
        this.MENU_VIEW_HELP_ABOUT.Text = "关于(&A)";
        this.MENU_VIEW_HELP_ABOUT.Click += MENU_VIEW_HELP_ABOUTClick;

        this.memoLog.AcceptsReturn = true;
        this.memoLog.AcceptsTab = true;
        this.memoLog.BackColor = Color.Black;
        this.memoLog.BorderStyle = BorderStyle.Fixed3D;
        this.memoLog.Dock = DockStyle.Fill;
        this.memoLog.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.memoLog.ForeColor = Color.Lime;
        this.memoLog.Multiline = true;
        this.memoLog.Name = "MemoLog";
        this.memoLog.ReadOnly = true;
        this.memoLog.ScrollBars = ScrollBars.None;
        this.memoLog.TabIndex = 1;
        this.memoLog.WordWrap = true;
        this.memoLog.DoubleClick += MemoLogDblClick;

        this.socketGrid.AllowUserToAddRows = false;
        this.socketGrid.AllowUserToDeleteRows = false;
        this.socketGrid.AllowUserToResizeColumns = false;
        this.socketGrid.AllowUserToResizeRows = false;
        this.socketGrid.BackgroundColor = SystemColors.Window;
        this.socketGrid.BorderStyle = BorderStyle.Fixed3D;
        this.socketGrid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        this.socketGrid.ColumnHeadersVisible = false;
        this.socketGrid.Columns.AddRange(new DataGridViewColumn[]
        {
            this.SocketIpColumn,
            this.SocketPortColumn,
            this.ConnectionStatusColumn,
            this.OnlineUsersColumn
        });
        this.socketGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        this.socketGrid.DefaultCellStyle.BackColor = SystemColors.Window;
        this.socketGrid.DefaultCellStyle.ForeColor = SystemColors.WindowText;
        this.socketGrid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
        this.socketGrid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
        this.socketGrid.Dock = DockStyle.Bottom;
        this.socketGrid.GridColor = SystemColors.ControlDark;
        this.socketGrid.MultiSelect = false;
        this.socketGrid.Name = "GridSocketInfo";
        this.socketGrid.ReadOnly = true;
        this.socketGrid.RowHeadersVisible = false;
        this.socketGrid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        this.socketGrid.RowTemplate.Height = 15;
        this.socketGrid.ScrollBars = ScrollBars.None;
        this.socketGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        this.socketGrid.Size = new Size(397, 83);
        this.socketGrid.TabIndex = 0;
        this.socketGrid.RowCount = 9;
        this.SocketIpColumn.HeaderText = "";
        this.SocketIpColumn.Name = "SocketIpColumn";
        this.SocketIpColumn.ReadOnly = true;
        this.SocketIpColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
        this.SocketIpColumn.Width = 107;
        this.SocketPortColumn.HeaderText = "";
        this.SocketPortColumn.Name = "SocketPortColumn";
        this.SocketPortColumn.ReadOnly = true;
        this.SocketPortColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
        this.SocketPortColumn.Width = 42;
        this.ConnectionStatusColumn.HeaderText = "";
        this.ConnectionStatusColumn.Name = "ConnectionStatusColumn";
        this.ConnectionStatusColumn.ReadOnly = true;
        this.ConnectionStatusColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
        this.ConnectionStatusColumn.Width = 53;
        this.OnlineUsersColumn.HeaderText = "";
        this.OnlineUsersColumn.Name = "OnlineUsersColumn";
        this.OnlineUsersColumn.ReadOnly = true;
        this.OnlineUsersColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
        this.OnlineUsersColumn.Width = 105;
        this.socketGrid.Rows[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        this.socketGrid.Rows[0].DefaultCellStyle.BackColor = SystemColors.Control;
        this.socketGrid.Rows[0].DefaultCellStyle.Font = new Font("宋体", 9F, FontStyle.Bold, GraphicsUnit.Point);
        this.socketGrid.Rows[0].Frozen = true;
        this.socketGrid.CellPainting += GridSocketInfoDrawCell;

        this.splitter.BackColor = SystemColors.Control;
        this.splitter.Cursor = Cursors.SizeNS;
        this.splitter.Dock = DockStyle.Bottom;
        this.splitter.Height = 5;
        this.splitter.Name = "Splitter";
        this.splitter.TabStop = false;

        this.statusBar.Dock = DockStyle.Bottom;
        this.statusBar.GripStyle = ToolStripGripStyle.Hidden;
        this.statusBar.Name = "StatusBar";
        this.statusBar.SizingGrip = false;
        this.statusBar.Size = new Size(397, 19);
        this.statusBar.Items.Add(this.statusLabel);
        this.statusLabel.Name = "StatusPanel";
        this.statusLabel.AutoSize = false;
        this.statusLabel.Width = 50;
        this.statusLabel.TextAlign = ContentAlignment.MiddleCenter;

        this.verifyTimer.Enabled = false;
        this.verifyTimer.Interval = 1000;
        this.verifyTimer.Tick += TmrVerifyTimer;

        this.AutoScaleMode = AutoScaleMode.None;
        // VCL's MainMenu does not consume ClientHeight; WinForms MenuStrip does.
        // Add the menu band so the visible Delphi content area remains 397x252.
        this.ClientSize = new Size(397, 276);
        this.Controls.Add(this.socketGrid);
        this.Controls.Add(this.splitter);
        this.Controls.Add(this.statusBar);
        this.Controls.Add(this.memoLog);
        this.Controls.Add(this.mainMenu);
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
        this.MinimizeBox = true;
        this.Name = "FormMain";
        this.StartPosition = FormStartPosition.Manual;
        this.Text = "LoginGate";
        this.MainMenuStrip = this.mainMenu;
        ((ISupportInitialize)this.socketGrid).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
