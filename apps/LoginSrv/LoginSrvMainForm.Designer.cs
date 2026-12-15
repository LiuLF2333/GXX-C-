#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv.App;

[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class LoginSrvMainForm
{
    private IContainer? components = null;
    private MenuStrip MainMenu = null!;
    private ToolStripMenuItem MENU_CONTROL = null!;
    private ToolStripMenuItem MENU_CONTROL_EXIT = null!;
    private ToolStripMenuItem MENU_VIEW = null!;
    private ToolStripMenuItem MENU_VIEW_SESSION = null!;
    private ToolStripMenuItem MENU_OPTION = null!;
    private ToolStripMenuItem MENU_OPTION_GENERAL = null!;
    private ToolStripMenuItem MENU_OPTION_ROUTE = null!;
    private ToolStripMenuItem MENU_TOOLS = null!;
    private ToolStripMenuItem N1 = null!;
    private ToolStripMenuItem MENU_HELP = null!;
    private ToolStripMenuItem MENU_HELP_VERSION = null!;
    private ToolStripMenuItem test1 = null!;
    private Panel Panel1 = null!;
    private Panel Panel2 = null!;
    private Label Label1 = null!;
    private Label LbMasCount = null!;
    private Button BtnDump = null!;
    private Button SpeedButton1 = null!;
    private Button BtnView = null!;
    private Button BtnShowServerUsers = null!;
    private Button SpeedButton2 = null!;
    private CheckBox CkLogin = null!;
    private CheckBox CbViewLog = null!;
    private DataGridView MonitorGrid = null!;
    private TextBox Memo1 = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this.MainMenu = new MenuStrip();
        this.MENU_CONTROL = new ToolStripMenuItem();
        this.MENU_CONTROL_EXIT = new ToolStripMenuItem();
        this.MENU_VIEW = new ToolStripMenuItem();
        this.MENU_VIEW_SESSION = new ToolStripMenuItem();
        this.MENU_OPTION = new ToolStripMenuItem();
        this.MENU_OPTION_GENERAL = new ToolStripMenuItem();
        this.MENU_OPTION_ROUTE = new ToolStripMenuItem();
        this.MENU_TOOLS = new ToolStripMenuItem();
        this.N1 = new ToolStripMenuItem();
        this.MENU_HELP = new ToolStripMenuItem();
        this.MENU_HELP_VERSION = new ToolStripMenuItem();
        this.test1 = new ToolStripMenuItem();
        this.Panel1 = new Panel();
        this.MonitorGrid = new DataGridView();
        this.Panel2 = new Panel();
        this.Label1 = new Label();
        this.LbMasCount = new Label();
        this.BtnDump = new Button();
        this.SpeedButton1 = new Button();
        this.BtnView = new Button();
        this.BtnShowServerUsers = new Button();
        this.SpeedButton2 = new Button();
        this.CkLogin = new CheckBox();
        this.CbViewLog = new CheckBox();
        this.Memo1 = new TextBox();
        ((ISupportInitialize)this.MonitorGrid).BeginInit();
        this.Panel1.SuspendLayout();
        ((ISupportInitialize)this.MonitorGrid).BeginInit();
        this.Panel2.SuspendLayout();
        this.SuspendLayout();

        this.MainMenu.Items.AddRange(new ToolStripItem[] {
            this.MENU_CONTROL, this.MENU_VIEW, this.MENU_OPTION, this.MENU_TOOLS, this.MENU_HELP });
        this.MainMenu.Location = new Point(0, 0);
        this.MainMenu.Name = "MainMenu";
        this.MainMenu.Size = new Size(457, 24);
        this.MainMenu.TabIndex = 0;
        this.MainMenu.Text = "MainMenu";
        this.MENU_CONTROL.Name = "MENU_CONTROL";
        this.MENU_CONTROL.Text = "控制(&C)";
        this.MENU_CONTROL.DropDownItems.Add(this.MENU_CONTROL_EXIT);
        this.MENU_CONTROL_EXIT.Name = "MENU_CONTROL_EXIT";
        this.MENU_CONTROL_EXIT.Text = "退出(&X)";
        this.MENU_CONTROL_EXIT.Click += (_, _) => this.Close();
        this.MENU_VIEW.Name = "MENU_VIEW";
        this.MENU_VIEW.Text = "查看(&V)";
        this.MENU_VIEW.DropDownItems.Add(this.MENU_VIEW_SESSION);
        this.MENU_VIEW_SESSION.Name = "MENU_VIEW_SESSION";
        this.MENU_VIEW_SESSION.Text = "全局会话(&G)";
        this.MENU_OPTION.Name = "MENU_OPTION";
        this.MENU_OPTION.Text = "选项(&O)";
        this.MENU_OPTION.DropDownItems.AddRange(new ToolStripItem[] { this.MENU_OPTION_GENERAL, this.MENU_OPTION_ROUTE });
        this.MENU_OPTION_GENERAL.Name = "MENU_OPTION_GENERAL";
        this.MENU_OPTION_GENERAL.Text = "基本设置(&G)";
        this.MENU_OPTION_ROUTE.Name = "MENU_OPTION_ROUTE";
        this.MENU_OPTION_ROUTE.Text = "网关设置(&R)";
        this.MENU_TOOLS.Name = "MENU_TOOLS";
        this.MENU_TOOLS.Text = "工具(&T)";
        this.MENU_TOOLS.DropDownItems.Add(this.N1);
        this.N1.Name = "N1";
        this.N1.Text = "批量禁用账号";
        this.MENU_HELP.Name = "MENU_HELP";
        this.MENU_HELP.Text = "帮助(&H)";
        this.MENU_HELP.DropDownItems.Add(this.MENU_HELP_VERSION);
        this.MENU_HELP_VERSION.Name = "MENU_HELP_VERSION";
        this.MENU_HELP_VERSION.Text = "关于(&A)";
        this.test1.Name = "test1";
        this.test1.Text = "test";
        this.test1.Visible = false;

        this.Panel1.BackColor = Color.Teal;
        this.Panel1.Controls.Add(this.MonitorGrid);
        this.Panel1.Controls.Add(this.Panel2);
        this.Panel1.Dock = DockStyle.Fill;
        this.Panel1.Location = new Point(0, 154);
        this.Panel1.Name = "Panel1";
        this.Panel1.Size = new Size(457, 168);
        this.Panel1.TabIndex = 0;

        this.MonitorGrid.AllowUserToAddRows = false;
        this.MonitorGrid.AllowUserToDeleteRows = false;
        this.MonitorGrid.AllowUserToResizeRows = false;
        this.MonitorGrid.BackgroundColor = SystemColors.Window;
        this.MonitorGrid.BorderStyle = BorderStyle.Fixed3D;
        this.MonitorGrid.ColumnHeadersHeight = 17;
        this.MonitorGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        this.MonitorGrid.Columns.AddRange(new DataGridViewColumn[] {
            new DataGridViewTextBoxColumn { Name = "ServerName1", HeaderText = "服务器名", Width = 107, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "UserCount1", HeaderText = "用户数", Width = 40, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "State1", HeaderText = "状态", Width = 39, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "ServerName2", HeaderText = "服务器名", Width = 109, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "UserCount2", HeaderText = "用户数", Width = 40, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "State2", HeaderText = "状态", Width = 36, SortMode = DataGridViewColumnSortMode.NotSortable }
        });
        this.MonitorGrid.Dock = DockStyle.Fill;
        this.MonitorGrid.EditMode = DataGridViewEditMode.EditProgrammatically;
        this.MonitorGrid.Location = new Point(0, 39);
        this.MonitorGrid.MultiSelect = false;
        this.MonitorGrid.Name = "MonitorGrid";
        this.MonitorGrid.RowHeadersVisible = false;
        this.MonitorGrid.RowTemplate.Height = 17;
        this.MonitorGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        this.MonitorGrid.Size = new Size(457, 129);
        this.MonitorGrid.TabIndex = 0;

        this.Panel2.BackColor = SystemColors.Control;
        this.Panel2.Controls.Add(this.Label1);
        this.Panel2.Controls.Add(this.LbMasCount);
        this.Panel2.Controls.Add(this.BtnDump);
        this.Panel2.Controls.Add(this.SpeedButton1);
        this.Panel2.Controls.Add(this.BtnView);
        this.Panel2.Controls.Add(this.BtnShowServerUsers);
        this.Panel2.Controls.Add(this.SpeedButton2);
        this.Panel2.Controls.Add(this.CkLogin);
        this.Panel2.Controls.Add(this.CbViewLog);
        this.Panel2.Dock = DockStyle.Top;
        this.Panel2.Location = new Point(0, 0);
        this.Panel2.Name = "Panel2";
        this.Panel2.Size = new Size(457, 39);
        this.Panel2.TabIndex = 1;
        this.Panel2.DoubleClick += (_, _) => { };

        this.Label1.Location = new Point(8, 24);
        this.Label1.Name = "Label1";
        this.Label1.Size = new Size(12, 12);
        this.Label1.TabIndex = 0;
        this.Label1.Text = "00";
        this.Label1.TextAlign = ContentAlignment.MiddleLeft;
        this.LbMasCount.Location = new Point(131, 24);
        this.LbMasCount.Name = "LbMasCount";
        this.LbMasCount.Size = new Size(60, 12);
        this.LbMasCount.TabIndex = 1;
        this.LbMasCount.Text = "0/0";

        this.BtnDump.Location = new Point(332, 2);
        this.BtnDump.Name = "BtnDump";
        this.BtnDump.Size = new Size(57, 17);
        this.BtnDump.TabIndex = 0;
        this.BtnDump.Text = "Dump";
        this.BtnDump.UseVisualStyleBackColor = true;
        this.SpeedButton1.FlatStyle = FlatStyle.Flat;
        this.SpeedButton1.FlatAppearance.BorderSize = 0;
        this.SpeedButton1.Location = new Point(99, 2);
        this.SpeedButton1.Name = "SpeedButton1";
        this.SpeedButton1.Size = new Size(62, 17);
        this.SpeedButton1.TabIndex = 0;
        this.SpeedButton1.Text = "账号管理";
        this.SpeedButton1.UseVisualStyleBackColor = true;
        this.BtnView.FlatStyle = FlatStyle.Flat;
        this.BtnView.FlatAppearance.BorderSize = 0;
        this.BtnView.Location = new Point(165, 2);
        this.BtnView.Name = "BtnView";
        this.BtnView.Size = new Size(65, 17);
        this.BtnView.TabIndex = 0;
        this.BtnView.Text = "充值记录";
        this.BtnView.UseVisualStyleBackColor = true;
        this.BtnShowServerUsers.FlatStyle = FlatStyle.Flat;
        this.BtnShowServerUsers.FlatAppearance.BorderSize = 0;
        this.BtnShowServerUsers.Location = new Point(232, 2);
        this.BtnShowServerUsers.Name = "BtnShowServerUsers";
        this.BtnShowServerUsers.Size = new Size(65, 17);
        this.BtnShowServerUsers.TabIndex = 0;
        this.BtnShowServerUsers.Text = "人数限制";
        this.BtnShowServerUsers.UseVisualStyleBackColor = true;
        this.SpeedButton2.FlatStyle = FlatStyle.Flat;
        this.SpeedButton2.FlatAppearance.BorderSize = 0;
        this.SpeedButton2.Location = new Point(81, 2);
        this.SpeedButton2.Name = "SpeedButton2";
        this.SpeedButton2.Size = new Size(15, 17);
        this.SpeedButton2.TabIndex = 0;
        this.SpeedButton2.Text = "#";
        this.SpeedButton2.UseVisualStyleBackColor = true;
        this.CkLogin.AutoSize = false;
        this.CkLogin.Enabled = false;
        this.CkLogin.Location = new Point(8, 1);
        this.CkLogin.Name = "CkLogin";
        this.CkLogin.Size = new Size(65, 17);
        this.CkLogin.TabIndex = 0;
        this.CkLogin.Text = "连接 (0)";
        this.CkLogin.UseVisualStyleBackColor = true;
        this.CbViewLog.AutoSize = false;
        this.CbViewLog.Location = new Point(56, 22);
        this.CbViewLog.Name = "CbViewLog";
        this.CbViewLog.Size = new Size(73, 17);
        this.CbViewLog.TabIndex = 1;
        this.CbViewLog.Text = "显示信息";
        this.CbViewLog.UseVisualStyleBackColor = true;

        this.Memo1.AcceptsReturn = true;
        this.Memo1.BackColor = Color.Black;
        this.Memo1.Dock = DockStyle.Top;
        this.Memo1.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.Memo1.ForeColor = Color.Lime;
        this.Memo1.Location = new Point(0, 24);
        this.Memo1.Multiline = true;
        this.Memo1.Name = "Memo1";
        this.Memo1.ReadOnly = true;
        this.Memo1.ScrollBars = ScrollBars.Vertical;
        this.Memo1.Size = new Size(457, 130);
        this.Memo1.TabIndex = 1;

        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = SystemColors.Control;
        // VCL's MainMenu does not consume ClientHeight; WinForms MenuStrip does.
        // Add the menu band so the visible Delphi content area remains 457x298.
        this.ClientSize = new Size(457, 322);
        this.Controls.Add(this.Panel1);
        this.Controls.Add(this.Memo1);
        this.Controls.Add(this.MainMenu);
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MainMenuStrip = this.MainMenu;
        this.MaximizeBox = false;
        this.MinimizeBox = true;
        this.Name = "FrmMain";
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Text = "LoginSrv";
        this.components.Add(this.MainMenu);
        ((ISupportInitialize)this.MonitorGrid).EndInit();
        this.Panel2.ResumeLayout(false);
        this.Panel2.PerformLayout();
        this.Panel1.ResumeLayout(false);
        ((ISupportInitialize)this.MonitorGrid).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
