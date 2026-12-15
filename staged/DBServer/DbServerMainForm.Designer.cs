#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class DbServerMainForm
{
    private IContainer? components = null;
    private RichTextBox _memoLog = null!;
    private Panel _counterPanel = null!;
    private DataGridView _moduleGrid = null!;
    private Label _status = null!;
    private Label _workStatus = null!;
    private Label LabelCreateHum = null!;
    private Label LabelDeleteHum = null!;
    private Label LabelLoadHumRcd = null!;
    private Label LabelSaveHumRcd = null!;
    private Label LabelCreateHero = null!;
    private Label LabelDeleteHero = null!;
    private Label LabelLoadHeroRcd = null!;
    private Label LabelSaveHeroRcd = null!;
    private MenuStrip MainMenu = null!;
    private ToolStripMenuItem MenuControl = null!;
    private ToolStripMenuItem _startItem = null!;
    private ToolStripMenuItem _stopItem = null!;
    private ToolStripMenuItem MenuReload = null!;
    private ToolStripMenuItem MenuReloadGate = null!;
    private ToolStripMenuItem MenuReloadFilter = null!;
    private ToolStripMenuItem _exitItem = null!;
    private ToolStripMenuItem MenuOptions = null!;
    private ToolStripMenuItem MenuGeneralSettings = null!;
    private ToolStripMenuItem MenuGameGate = null!;
    private ToolStripMenuItem _showLogItem = null!;
    private ToolStripMenuItem _queryLogItem = null!;
    private ToolStripMenuItem MenuManage = null!;
    private ToolStripMenuItem MenuDataManager = null!;
    private ToolStripMenuItem MenuHumanExport = null!;
    private ToolStripMenuItem MenuRanking = null!;
    private ToolStripMenuItem MenuTest = null!;
    private ToolStripMenuItem MenuSelectGateTest = null!;
    private ToolStripMenuItem MenuHelp = null!;
    private ToolStripMenuItem MenuVersion = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this._memoLog = new RichTextBox();
        this._counterPanel = new Panel();
        this._moduleGrid = new DataGridView();
        this._status = new Label();
        this._workStatus = new Label();
        this.LabelCreateHum = new Label();
        this.LabelDeleteHum = new Label();
        this.LabelLoadHumRcd = new Label();
        this.LabelSaveHumRcd = new Label();
        this.LabelCreateHero = new Label();
        this.LabelDeleteHero = new Label();
        this.LabelLoadHeroRcd = new Label();
        this.LabelSaveHeroRcd = new Label();
        this.MainMenu = new MenuStrip();
        this.MenuControl = new ToolStripMenuItem();
        this._startItem = new ToolStripMenuItem();
        this._stopItem = new ToolStripMenuItem();
        this.MenuReload = new ToolStripMenuItem();
        this.MenuReloadGate = new ToolStripMenuItem();
        this.MenuReloadFilter = new ToolStripMenuItem();
        this._exitItem = new ToolStripMenuItem();
        this.MenuOptions = new ToolStripMenuItem();
        this.MenuGeneralSettings = new ToolStripMenuItem();
        this.MenuGameGate = new ToolStripMenuItem();
        this._showLogItem = new ToolStripMenuItem();
        this._queryLogItem = new ToolStripMenuItem();
        this.MenuManage = new ToolStripMenuItem();
        this.MenuDataManager = new ToolStripMenuItem();
        this.MenuHumanExport = new ToolStripMenuItem();
        this.MenuRanking = new ToolStripMenuItem();
        this.MenuTest = new ToolStripMenuItem();
        this.MenuSelectGateTest = new ToolStripMenuItem();
        this.MenuHelp = new ToolStripMenuItem();
        this.MenuVersion = new ToolStripMenuItem();
        ((ISupportInitialize)this._moduleGrid).BeginInit();
        this.SuspendLayout();
        this.MainMenu.SuspendLayout();

        this._memoLog.Name = "MemoLog";
        this._memoLog.Dock = DockStyle.Top;
        this._memoLog.Height = 153;
        this._memoLog.BackColor = Color.Black;
        this._memoLog.ForeColor = Color.Lime;
        this._memoLog.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this._memoLog.ReadOnly = true;
        this._memoLog.WordWrap = false;
        this._memoLog.ScrollBars = RichTextBoxScrollBars.Vertical;
        this._memoLog.BorderStyle = BorderStyle.Fixed3D;
        this._memoLog.TabIndex = 0;

        this._counterPanel.Name = "Panel";
        this._counterPanel.Dock = DockStyle.Top;
        this._counterPanel.Height = 59;
        this._counterPanel.TabIndex = 1;
        ConfigureCounter(this.LabelCreateHum, "LabelCreateHum", "创建人物:0", 8, 8, 48);
        ConfigureCounter(this.LabelDeleteHum, "LabelDeleteHum", "删除人物:0", 8, 32, 48);
        ConfigureCounter(this.LabelCreateHero, "LabelCreateHero", "创建英雄:0", 192, 8, 72);
        ConfigureCounter(this.LabelDeleteHero, "LabelDeleteHero", "删除英雄:0", 192, 32, 72);
        ConfigureCounter(this.LabelLoadHumRcd, "LabelLoadHumRcd", "读取人物数据:0", 88, 8, 96);
        ConfigureCounter(this.LabelSaveHumRcd, "LabelSaveHumRcd", "保存人物数据:0", 88, 32, 96);
        ConfigureCounter(this.LabelLoadHeroRcd, "LabelLoadHeroRcd", "读取英雄数据:0", 272, 8, 96);
        ConfigureCounter(this.LabelSaveHeroRcd, "LabelSaveHeroRcd", "保存英雄数据:0", 272, 32, 96);
        ConfigureStatus(this._status, "LabelStatus", "就绪", 376, 8, 66, Color.Black);
        ConfigureStatus(this._workStatus, "LabelWorkStatus", "空闲", 376, 32, 90, Color.Green);
        this._counterPanel.Controls.AddRange(new Control[]
        {
            this.LabelCreateHum, this.LabelDeleteHum, this.LabelCreateHero, this.LabelDeleteHero,
            this.LabelLoadHumRcd, this.LabelSaveHumRcd, this.LabelLoadHeroRcd, this.LabelSaveHeroRcd,
            this._status, this._workStatus
        });

        this._moduleGrid.Name = "ModuleGrid";
        this._moduleGrid.Dock = DockStyle.Fill;
        this._moduleGrid.AllowUserToAddRows = false;
        this._moduleGrid.AllowUserToDeleteRows = false;
        this._moduleGrid.AllowUserToResizeRows = false;
        this._moduleGrid.ReadOnly = true;
        this._moduleGrid.RowHeadersVisible = false;
        this._moduleGrid.ColumnHeadersVisible = false;
        this._moduleGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        this._moduleGrid.MultiSelect = true;
        this._moduleGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        this._moduleGrid.BackgroundColor = SystemColors.Window;
        this._moduleGrid.BorderStyle = BorderStyle.Fixed3D;
        this._moduleGrid.GridColor = SystemColors.ControlDark;
        this._moduleGrid.RowTemplate.Height = 14;
        this._moduleGrid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
        this._moduleGrid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
        this._moduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Module", Width = 168, SortMode = DataGridViewColumnSortMode.NotSortable });
        this._moduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Address", Width = 162, SortMode = DataGridViewColumnSortMode.NotSortable });
        this._moduleGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Buffer", Width = 150, SortMode = DataGridViewColumnSortMode.NotSortable });
        this._moduleGrid.Rows.Add("模块名称", "连接地址", "数据通讯");
        this._moduleGrid.TabIndex = 2;

        SetCaption(this._startItem, "启动服务(&S)");
        SetCaption(this._stopItem, "停止服务(&T)");
        SetCaption(this.MenuReloadGate, "网关设置(&G)");
        SetCaption(this.MenuReloadFilter, "角色过滤列表(&C)");
        SetCaption(this.MenuReload, "重新加载");
        SetCaption(this._exitItem, "退出(&X)");
        SetCaption(this.MenuControl, "控制(&C)");
        this.MenuControl.DropDownItems.AddRange(new ToolStripItem[]
            { this._startItem, this._stopItem, new ToolStripSeparator(), this.MenuReload, this._exitItem });
        this.MenuReload.DropDownItems.AddRange(new ToolStripItem[] { this.MenuReloadGate, this.MenuReloadFilter });

        SetCaption(this.MenuGeneralSettings, "基本设置(&G)");
        SetCaption(this.MenuGameGate, "网关设置(&R)");
        SetCaption(this._showLogItem, "显示日志");
        SetCaption(this._queryLogItem, "显示查询角色日志");
        SetCaption(this.MenuOptions, "选项(&O)");
        this.MenuOptions.DropDownItems.AddRange(new ToolStripItem[]
            { this.MenuGeneralSettings, this.MenuGameGate, new ToolStripSeparator(), this._showLogItem, this._queryLogItem });

        SetCaption(this.MenuDataManager, "数据管理(&D)");
        SetCaption(this.MenuHumanExport, "数据导出(&O)");
        SetCaption(this.MenuRanking, "排行榜管理(&R)");
        SetCaption(this.MenuManage, "管理(&M)");
        this.MenuManage.DropDownItems.AddRange(new ToolStripItem[] { this.MenuDataManager, this.MenuHumanExport, this.MenuRanking });
        SetCaption(this.MenuSelectGateTest, "选择网关(&S)");
        SetCaption(this.MenuTest, "测试(&T)");
        this.MenuTest.DropDownItems.Add(this.MenuSelectGateTest);
        SetCaption(this.MenuVersion, "关于(&A)");
        SetCaption(this.MenuHelp, "帮助(&H)");
        this.MenuHelp.DropDownItems.Add(this.MenuVersion);
        this.MainMenu.Name = "MainMenu";
        this.MainMenu.Items.AddRange(new ToolStripItem[]
            { this.MenuControl, this.MenuOptions, this.MenuManage, this.MenuTest, this.MenuHelp });
        this.MainMenu.TabIndex = 3;

        this.Controls.Add(this._moduleGrid);
        this.Controls.Add(this._counterPanel);
        this.Controls.Add(this._memoLog);
        this.Controls.Add(this.MainMenu);
        this.MainMenuStrip = this.MainMenu;
        this.Name = "FrmMain";
        this.Text = "数据库服务器";
        this.StartPosition = FormStartPosition.Manual;
        this.Location = new Point(583, 317);
        this.ClientSize = new Size(549, 383);
        this.FormBorderStyle = FormBorderStyle.Sizable;
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.AutoScaleMode = AutoScaleMode.None;
        this.MainMenu.ResumeLayout(false);
        this.MainMenu.PerformLayout();
        ((ISupportInitialize)this._moduleGrid).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }

    private static void ConfigureCounter(Label label, string name, string text, int left, int top, int width)
    {
        label.Name = name;
        label.Text = text;
        label.Location = new Point(left, top);
        label.Size = new Size(width, 12);
        label.AutoSize = true;
    }

    private static void ConfigureStatus(Label label, string name, string text, int left, int top, int width, Color color)
    {
        ConfigureCounter(label, name, text, left, top, width);
        label.ForeColor = color;
    }

    private static void SetCaption(ToolStripMenuItem item, string text)
    {
        item.Name = text.Replace("&", string.Empty, StringComparison.Ordinal);
        item.Text = text;
    }
}
