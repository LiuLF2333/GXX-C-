#nullable enable
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginGate;

public sealed partial class LoginGateIpFilterForm
{
    private IContainer? components = null;
    private TabControl pcProcessPack = null!;
    private TabPage TabSheet2 = null!;
    private TabPage TabSheet3 = null!;
    private Label Label11 = null!;
    private Label Label13 = null!;
    private Label Label9 = null!;
    private Label LabelTempList = null!;
    private Label Label10 = null!;
    private Label Label23 = null!;
    private ListBox ListBoxActiveList = null!;
    private ListBox ListBoxTempList = null!;
    private ListBox ListBoxBlockList = null!;
    private ListBox ListBoxIPAreaFilter = null!;
    private GroupBox GroupBox1 = null!;
    private Label Label12 = null!;
    private Label Label14 = null!;
    private NumericUpDown etMaxConnectOfIP = null!;
    private NumericUpDown etClientTimeOutTime = null!;
    private CheckBox cbDefenceCC = null!;
    private CheckBox cbCheckNullConnect = null!;
    private GroupBox GroupBoxNullConnect = null!;
    private Label Label17 = null!;
    private Label Label18 = null!;
    private NumericUpDown etMaxClientMsgCount = null!;
    private NumericUpDown etNomClientPacketSize = null!;
    private GroupBox GroupBox7 = null!;
    private RadioButton rdAddBlockList = null!;
    private RadioButton rdAddTempList = null!;
    private RadioButton rdDisConnect = null!;
    private CheckBox cbKickOverPacketSize = null!;
    private Panel Bevel1 = null!;
    private Label Label5 = null!;
    private CheckBox cbCheckNewIDOfIP = null!;
    private TrackBar TrackBarIDLimitLevel = null!;
    private Button btnSave = null!;
    private Button btnClose = null!;
    private ContextMenuStrip ActiveListPopupMenu = null!;
    private ContextMenuStrip TempBlockListPopupMenu = null!;
    private ContextMenuStrip BlockListPopupMenu = null!;
    private ContextMenuStrip PopupMenu_IPAreaFilter = null!;
    private ToolTip toolTips = null!;

    private void InitializeComponent()
    {
        components = new Container();
        pcProcessPack = new TabControl(); TabSheet2 = new TabPage(); TabSheet3 = new TabPage();
        Label11 = new Label(); Label13 = new Label(); Label9 = new Label(); LabelTempList = new Label(); Label10 = new Label(); Label23 = new Label();
        ListBoxActiveList = new ListBox(); ListBoxTempList = new ListBox(); ListBoxBlockList = new ListBox(); ListBoxIPAreaFilter = new ListBox();
        GroupBox1 = new GroupBox(); Label12 = new Label(); Label14 = new Label(); etMaxConnectOfIP = new NumericUpDown(); etClientTimeOutTime = new NumericUpDown(); cbDefenceCC = new CheckBox(); cbCheckNullConnect = new CheckBox();
        GroupBoxNullConnect = new GroupBox(); Label17 = new Label(); Label18 = new Label(); etMaxClientMsgCount = new NumericUpDown(); etNomClientPacketSize = new NumericUpDown(); GroupBox7 = new GroupBox();
        rdAddBlockList = new RadioButton(); rdAddTempList = new RadioButton(); rdDisConnect = new RadioButton(); cbKickOverPacketSize = new CheckBox(); Bevel1 = new Panel(); Label5 = new Label(); cbCheckNewIDOfIP = new CheckBox(); TrackBarIDLimitLevel = new TrackBar();
        btnSave = new Button(); btnClose = new Button();
        ActiveListPopupMenu = new ContextMenuStrip(components); TempBlockListPopupMenu = new ContextMenuStrip(components); BlockListPopupMenu = new ContextMenuStrip(components); PopupMenu_IPAreaFilter = new ContextMenuStrip(components); toolTips = new ToolTip(components);
        ((ISupportInitialize)etMaxConnectOfIP).BeginInit(); ((ISupportInitialize)etClientTimeOutTime).BeginInit(); ((ISupportInitialize)etMaxClientMsgCount).BeginInit(); ((ISupportInitialize)etNomClientPacketSize).BeginInit(); ((ISupportInitialize)TrackBarIDLimitLevel).BeginInit();
        GroupBox1.SuspendLayout(); GroupBoxNullConnect.SuspendLayout(); GroupBox7.SuspendLayout(); pcProcessPack.SuspendLayout(); TabSheet2.SuspendLayout(); TabSheet3.SuspendLayout(); SuspendLayout();

        pcProcessPack.Location = new Point(0, 0); pcProcessPack.Name = "pcProcessPack"; pcProcessPack.Size = new Size(612, 313); pcProcessPack.Appearance = TabAppearance.FlatButtons;
        pcProcessPack.Controls.Add(TabSheet2); pcProcessPack.Controls.Add(TabSheet3); pcProcessPack.SelectedTab = TabSheet2; pcProcessPack.TabIndex = 0;
        TabSheet2.Name = "TabSheet2"; TabSheet2.Text = "连接列表"; TabSheet2.UseVisualStyleBackColor = true;
        TabSheet3.Name = "TabSheet3"; TabSheet3.Text = "新建账号过滤"; TabSheet3.UseVisualStyleBackColor = true;

        PlaceLabel(Label9, "Label9", "当前在线:", 10, 4, 54, 12, TabSheet2);
        PlaceLabel(LabelTempList, "LabelTempList", "动态过滤IP:", 150, 5, 66, 12, TabSheet2);
        PlaceLabel(Label10, "Label10", "永久过滤IP:", 291, 5, 66, 12, TabSheet2);
        PlaceLabel(Label23, "Label23", "IP段过滤 (右键编辑)", 150, 192, 150, 12, TabSheet2);
        PlaceList(ListBoxActiveList, "ListBoxActiveList", 8, 21, 134, 260, ActiveListPopupMenu, true, TabSheet2);
        PlaceList(ListBoxTempList, "ListBoxTempList", 148, 21, 134, 165, TempBlockListPopupMenu, true, TabSheet2);
        PlaceList(ListBoxBlockList, "ListBoxBlockList", 288, 21, 134, 165, BlockListPopupMenu, true, TabSheet2);
        PlaceList(ListBoxIPAreaFilter, "ListBoxIPAreaFilter", 148, 210, 274, 71, PopupMenu_IPAreaFilter, false, TabSheet2);
        ListBoxIPAreaFilter.DoubleClick += (_, _) =>
        {
            if (ListBoxIPAreaFilter.SelectedItem is not string selected) return;
            string? replacement = PromptForText("修改 IP 段", "请输入 IPv4 范围 (起始-结束):", selected);
            if (replacement is null) return;
            _host.RemoveBlockedIpArea(selected);
            _host.AddBlockedIpArea(replacement);
            RefreshLists();
        };

        GroupBox1.Name = "GroupBox1"; GroupBox1.Location = new Point(428, 21); GroupBox1.Size = new Size(169, 97); GroupBox1.Text = "                 ";
        PlaceLabel(Label12, "Label12", "连接限制:         连接/IP", 8, 45, 150, 12, GroupBox1);
        PlaceLabel(Label14, "Label14", "连接超时:         秒", 8, 71, 120, 12, GroupBox1);
        PlaceNumeric(etMaxConnectOfIP, "etMaxConnectOfIP", 63, 42, 49, 21, 1, 1000, 50, 1, GroupBox1);
        PlaceNumeric(etClientTimeOutTime, "etClientTimeOutTime", 63, 68, 49, 21, 10, 600, 10, 1, GroupBox1);
        cbDefenceCC.Name = "cbDefenceCC"; cbDefenceCC.Location = new Point(8, 19); cbDefenceCC.Size = new Size(105, 17); cbDefenceCC.Text = "防止CC攻击"; GroupBox1.Controls.Add(cbDefenceCC);
        cbDefenceCC.CheckedChanged += HandleSwitchChanged; etMaxConnectOfIP.ValueChanged += HandleNumericChanged; etClientTimeOutTime.ValueChanged += HandleNumericChanged;

        cbCheckNullConnect.Name = "cbCheckNullConnect"; cbCheckNullConnect.Location = new Point(435, 19); cbCheckNullConnect.Size = new Size(150, 17); cbCheckNullConnect.Text = "防止超连接攻击"; cbCheckNullConnect.CheckedChanged += HandleSwitchChanged; TabSheet2.Controls.Add(cbCheckNullConnect);
        GroupBoxNullConnect.Name = "GroupBoxNullConnect"; GroupBoxNullConnect.Location = new Point(428, 126); GroupBoxNullConnect.Size = new Size(169, 155); GroupBoxNullConnect.Text = "流量控制";
        PlaceLabel(Label18, "Label18", "临界大小:", 8, 23, 54, 12, GroupBoxNullConnect); PlaceLabel(Label17, "Label17", "数量限制:", 8, 50, 54, 12, GroupBoxNullConnect);
        PlaceNumeric(etNomClientPacketSize, "etNomClientPacketSize", 68, 20, 69, 21, 1, 2000, 100, 10, GroupBoxNullConnect);
        PlaceNumeric(etMaxClientMsgCount, "etMaxClientMsgCount", 68, 47, 69, 21, 1, 100, 5, 1, GroupBoxNullConnect);
        GroupBox7.Name = "GroupBox7"; GroupBox7.Location = new Point(8, 73); GroupBox7.Size = new Size(153, 74); GroupBox7.Text = "攻击操作";
        PlaceRadio(rdDisConnect, "rdDisConnect", "断开连接", 16, GroupBox7); PlaceRadio(rdAddTempList, "rdAddTempList", "加入动态过滤列表", 33, GroupBox7); PlaceRadio(rdAddBlockList, "rdAddBlockList", "加入永久过滤列表", 51, GroupBox7);
        rdDisConnect.CheckedChanged += HandleBlockMethodChanged; rdAddTempList.CheckedChanged += HandleBlockMethodChanged; rdAddBlockList.CheckedChanged += HandleBlockMethodChanged;
        GroupBoxNullConnect.Controls.Add(GroupBox7); etNomClientPacketSize.ValueChanged += HandleNumericChanged; etMaxClientMsgCount.ValueChanged += HandleNumericChanged; TabSheet2.Controls.Add(GroupBox1); TabSheet2.Controls.Add(GroupBoxNullConnect);
        cbKickOverPacketSize.Name = "cbKickOverPacketSize"; cbKickOverPacketSize.Location = new Point(436, 122); cbKickOverPacketSize.Size = new Size(150, 17); cbKickOverPacketSize.Text = "异常掉线处理"; cbKickOverPacketSize.CheckedChanged += HandleSwitchChanged; TabSheet2.Controls.Add(cbKickOverPacketSize);

        Bevel1.Name = "Bevel1"; Bevel1.Location = new Point(240, 3); Bevel1.Size = new Size(2, 282); Bevel1.BackColor = SystemColors.ControlDark; TabSheet3.Controls.Add(Bevel1);
        PlaceLabel(Label5, "Label5", "严 <-> 松 等级:    (建议5)", 15, 29, 210, 12, TabSheet3);
        cbCheckNewIDOfIP.Name = "cbCheckNewIDOfIP"; cbCheckNewIDOfIP.Location = new Point(15, 6); cbCheckNewIDOfIP.Size = new Size(160, 17); cbCheckNewIDOfIP.Text = "限制新建账号速度"; cbCheckNewIDOfIP.CheckedChanged += HandleSwitchChanged; TabSheet3.Controls.Add(cbCheckNewIDOfIP);
        TrackBarIDLimitLevel.Name = "TrackBarIDLimitLevel"; TrackBarIDLimitLevel.Location = new Point(8, 41); TrackBarIDLimitLevel.Size = new Size(226, 25); TrackBarIDLimitLevel.Minimum = 1; TrackBarIDLimitLevel.Maximum = 50; TrackBarIDLimitLevel.Value = 1; TrackBarIDLimitLevel.ValueChanged += HandleNumericChanged; TabSheet3.Controls.Add(TrackBarIDLimitLevel);

        PlaceLabel(Label11, "Label11", "装备加速度修正因数", 253, 32, 150, 12, this);
        PlaceLabel(Label13, "Label13", "注意：以上参数调节后将立即生效！鼠标移动到控件上，可以查看提示。", 29, 330, 420, 12, this); Label13.ForeColor = Color.Red;
        btnSave.Name = "btnSave"; btnSave.Location = new Point(432, 323); btnSave.Size = new Size(81, 26); btnSave.Text = "保存(&S)"; btnSave.Click += SaveClick;
        btnClose.Name = "btnClose"; btnClose.Location = new Point(519, 323); btnClose.Size = new Size(81, 26); btnClose.Text = "关闭(&O)"; btnClose.DialogResult = DialogResult.OK; btnClose.Click += CloseClick;
        ConfigureMenu(ActiveListPopupMenu, new[] { "刷新(&R)", "排序(&S)", "-", "踢下线(&K)", "-", "加入动态过滤列表(&A)", "加入永久过滤列表(&D)", "-", "全部加入动态过滤列表(&T)", "全部加入永久过滤列表(&B)" });
        ConfigureMenu(TempBlockListPopupMenu, new[] { "刷新(&R)", "排序(&S)", "-", "增加(&A)", "删除(&D)", "全部删除(&C)", "-", "加入永久过滤列表(&A)", "全部加入永久过滤列表(&B)" });
        ConfigureMenu(BlockListPopupMenu, new[] { "刷新(&R)", "排序(&S)", "-", "增加(&A)", "删除(&D)", "全部删除(&C)", "-", "加入动态过滤列表(&A)", "全部加入动态过滤列表(&T)" });
        ConfigureMenu(PopupMenu_IPAreaFilter, new[] { "修改(&M)", "-", "增加(&A)", "删除(&D)", "-", "全部删除(&C)" });

        Text = "安全过滤设置"; Name = "frmPacketRule"; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ClientSize = new Size(612, 358);
        Controls.Add(pcProcessPack); Controls.Add(Label11); Controls.Add(Label13); Controls.Add(btnSave); Controls.Add(btnClose); AcceptButton = btnClose;
        toolTips.SetToolTip(ListBoxActiveList, "当前连接的IP地址列表"); toolTips.SetToolTip(ListBoxTempList, "动态过滤列表；程序重启时会清空"); toolTips.SetToolTip(ListBoxBlockList, "永久过滤列表，保存在配置文件中"); toolTips.SetToolTip(ListBoxIPAreaFilter, "IP段格式如 127.0.0.1-128.0.0.1");
        GroupBox1.ResumeLayout(false); GroupBoxNullConnect.ResumeLayout(false); GroupBox7.ResumeLayout(false); TabSheet2.ResumeLayout(false); TabSheet2.PerformLayout(); TabSheet3.ResumeLayout(false); TabSheet3.PerformLayout(); pcProcessPack.ResumeLayout(false);
        ((ISupportInitialize)etMaxConnectOfIP).EndInit(); ((ISupportInitialize)etClientTimeOutTime).EndInit(); ((ISupportInitialize)etMaxClientMsgCount).EndInit(); ((ISupportInitialize)etNomClientPacketSize).EndInit(); ((ISupportInitialize)TrackBarIDLimitLevel).EndInit(); ResumeLayout(false);
    }

    private static void PlaceLabel(Label label, string name, string text, int x, int y, int width, int height, Control parent)
    { label.Name = name; label.Text = text; label.SetBounds(x, y, width, height); parent.Controls.Add(label); }
    private static void PlaceList(ListBox list, string name, int x, int y, int width, int height, ContextMenuStrip menu, bool sorted, Control parent)
    { list.Name = name; list.SetBounds(x, y, width, height); list.ItemHeight = 12; list.Sorted = sorted; list.IntegralHeight = false; list.ContextMenuStrip = menu; parent.Controls.Add(list); }
    private static void PlaceNumeric(NumericUpDown number, string name, int x, int y, int width, int height, decimal min, decimal max, decimal value, decimal step, Control parent)
    { number.Name = name; number.SetBounds(x, y, width, height); number.Minimum = min; number.Maximum = max; number.Value = value; number.Increment = step; parent.Controls.Add(number); }
    private static void PlaceRadio(RadioButton radio, string name, string caption, int y, Control parent)
    { radio.Name = name; radio.Text = caption; radio.Location = new Point(8, y); radio.Size = new Size(145, 17); radio.Tag = name; parent.Controls.Add(radio); }
    private void ConfigureMenu(ContextMenuStrip menu, IEnumerable<string> names)
    { foreach (string name in names) { if (name == "-") { menu.Items.Add(new ToolStripSeparator()); continue; } var item = new ToolStripMenuItem(name); item.Click += (_, _) => HandleContextMenuItem(menu, item); menu.Items.Add(item); } }
}
