using System.Net;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>SelGate's three blocking policies; numeric values match TBlockIPMethod.</summary>
public enum BlockIpMethod
{
    Disconnect = 0,
    TemporaryBlock = 1,
    PermanentBlock = 2
}

public sealed record PacketRuleEntry(string Address, int NativeAddress)
{
    public override string ToString() => Address;
}
public sealed record IpAddressRange(string Text, uint Low, uint High)
{
    public override string ToString() => Text;
}

/// <summary>
/// Configuration values consumed by PacketRuleConfigForm. Timeout is stored in milliseconds,
/// matching TConfigMgr; the form exposes it in seconds as the original spin control did.
/// </summary>
public sealed class PacketRuleSettings
{
    public int MaxConnectOfIp { get; set; } = 20;
    public int ClientTimeoutMilliseconds { get; set; } = 180_000;
    public int NormalClientPacketSize { get; set; } = 700;
    public int MaxClientPacketCount { get; set; } = 20;
    public bool DefenceCcPacket { get; set; }
    public bool CheckNullSession { get; set; } = true;
    public bool KickOverPacketSize { get; set; } = true;
    public BlockIpMethod BlockMethod { get; set; }
}

/// <summary>Live connection projection used by the active-session list.</summary>
public interface IPacketRuleSession
{
    string IpAddress { get; }
    string? CharacterName { get; }
    bool GameServerActive { get; }
    bool KickPending { get; set; }
    int LoginHandleState { get; }
    int ServerObjectId { get; }
    int NativeIpAddress { get; }
    void SendOutOfConnection();
    void CloseClientSocket();
}

/// <summary>
/// Bridge to ConfigManager, IPAddrFilter and the selected gateway's session table. The list
/// properties are live service lists, not copies; UI operations update them immediately just as
/// the Delphi TStringList code does.
/// </summary>
public interface IPacketRuleConfigHost
{
    PacketRuleSettings Settings { get; }
    bool ServiceStarted { get; }
    IList<IPacketRuleSession?> Sessions { get; }
    IList<PacketRuleEntry> TemporaryBlockList { get; }
    IList<PacketRuleEntry> PermanentBlockList { get; }
    IList<IpAddressRange> BlockedIpRanges { get; }
    void SaveConfig(int section);
    void SaveBlockIpList();
    void SaveBlockIpAreaList();
    void CloseConnectionsFromIp(int nativeIpAddress);
    bool Confirm(string message, string caption);
    void ShowMessage(string message, string caption, MessageBoxIcon icon);
    bool TryPrompt(string caption, string prompt, string initialValue, out string value);
}

public sealed record PacketRuleMenuState(
    bool SortActive, bool AddActiveToTemporary, bool AddActiveToPermanent, bool KickActive,
    bool MoveActiveAllToTemporary, bool MoveActiveAllToPermanent,
    bool SortTemporary, bool DeleteTemporary, bool MoveTemporaryAllToPermanent,
    bool MoveTemporaryToPermanent, bool SortPermanent, bool DeletePermanent,
    bool MovePermanentToTemporary, bool MovePermanentAllToTemporary,
    bool DeleteRange, bool ModifyRange, bool DeleteAllRanges);

/// <summary>
/// Managed WinForms port of SelGate/PacketRuleConfig.pas. It preserves the three synchronized
/// address lists, the IP-range list, per-IP connection limits, timeout conversion, and the source
/// policy that closing or blocking an address terminates its active connections. WinSock session
/// internals, persistence paths, and prompts are supplied by IPacketRuleConfigHost.
/// </summary>
public sealed class PacketRuleConfigForm : Form
{
    private readonly IPacketRuleConfigHost _host;
    private readonly ListBox _active = new();
    private readonly ListBox _temporary = new();
    private readonly ListBox _permanent = new();
    private readonly ListBox _ranges = new();
    private readonly NumericUpDown _maxConnections = new();
    private readonly NumericUpDown _timeoutSeconds = new();
    private readonly NumericUpDown _packetSize = new();
    private readonly NumericUpDown _maxMessages = new();
    private readonly CheckBox _defenceCc = new() { Text = "CC 攻击防护" };
    private readonly CheckBox _checkNull = new() { Text = "检查空连接" };
    private readonly CheckBox _kickOversize = new() { Text = "超长数据包时断开" };
    private readonly RadioButton _disconnect = new() { Text = "仅断开连接" };
    private readonly RadioButton _temporaryMethod = new() { Text = "加入动态过滤列表" };
    private readonly RadioButton _permanentMethod = new() { Text = "加入永久过滤列表" };
    private readonly Button _save = new() { Text = "保存", Enabled = false };
    private readonly Button _close = new() { Text = "关闭" };
    private bool _showOpen;

    public PacketRuleConfigForm(IPacketRuleConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeWindowLayout();
        StartPosition = FormStartPosition.CenterParent;
        BindEvents();
        LoadFromHost();
    }

    public bool ShowOpen => _showOpen;
    public ListBox ActiveList => _active;
    public ListBox TemporaryList => _temporary;
    public ListBox PermanentList => _permanent;
    public ListBox IpRangeList => _ranges;
    public bool SaveEnabled => _save.Enabled;

    private void InitializeWindowLayout()
    {
        Text = "安全过滤设置";
        ClientSize = new Size(612, 358);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        ControlBox = true;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        var page = new TabPage("连接列表") { Name = "TabSheet2", UseVisualStyleBackColor = true };
        var tabs = new TabControl
        {
            Name = "pcProcessPack",
            Location = new Point(0, 0),
            Size = new Size(612, 313),
            Alignment = TabAlignment.Top,
            Appearance = TabAppearance.FlatButtons,
            SelectedTab = page,
            TabIndex = 0
        };
        tabs.TabPages.Add(page);
        Controls.Add(tabs);

        AddLabel(page, "Label9", "当前在线:", 10, 4, 54, 12);
        AddLabel(page, "LabelTempList", "动态过滤IP:", 150, 5, 66, 12);
        AddLabel(page, "Label10", "永久过滤IP:", 291, 5, 66, 12);
        AddLabel(page, "Label23", "IP段过滤 (右键编辑)", 150, 192, 114, 12);

        ConfigureList(_active, "ListBoxActiveList", new Point(8, 21), new Size(134, 260), Sorted: true);
        ConfigureList(_temporary, "ListBoxTempList", new Point(148, 21), new Size(134, 165), Sorted: true);
        ConfigureList(_permanent, "ListBoxBlockList", new Point(288, 21), new Size(134, 165), Sorted: true);
        ConfigureList(_ranges, "ListBoxIPAreaFilter", new Point(148, 210), new Size(274, 71), Sorted: false);
        _active.Items.Add("888.888.888.888");
        _temporary.Items.Add("888.888.888.888");
        _permanent.Items.Add("888.888.888.888");

        var limitGroup = new GroupBox
        {
            Name = "GroupBox1", Text = "                 ",
            Location = new Point(428, 21), Size = new Size(169, 97), TabIndex = 4
        };
        AddLabel(limitGroup, "Label12", "连接限制:         连接/IP", 8, 45, 150, 12);
        AddLabel(limitGroup, "Label14", "连接超时:         秒", 8, 71, 120, 12);
        ConfigureNumeric(_maxConnections, "etMaxConnectOfIP", 63, 42, 49, 21, 1, 1000, 50, 1, 20);
        ConfigureNumeric(_timeoutSeconds, "etClientTimeOutTime", 63, 68, 49, 21, 10, 600, 10, 1, 21);
        ConfigureCheck(_defenceCc, "cbDefenceCC", "防止CC攻击", 8, 19, 105, 17);
        limitGroup.Controls.Add(_defenceCc);
        limitGroup.Controls.Add(_maxConnections);
        limitGroup.Controls.Add(_timeoutSeconds);
        page.Controls.Add(limitGroup);

        ConfigureCheck(_checkNull, "cbCheckNullConnect", "防止超连接攻击", 435, 19, 145, 17);
        page.Controls.Add(_checkNull);

        var trafficGroup = new GroupBox
        {
            Name = "GroupBoxNullConnect", Text = "流量控制",
            Location = new Point(428, 126), Size = new Size(169, 155), TabIndex = 6
        };
        AddLabel(trafficGroup, "Label18", "临界大小:", 8, 23, 54, 12);
        AddLabel(trafficGroup, "Label17", "数量限制:", 8, 50, 54, 12);
        ConfigureNumeric(_packetSize, "etNomClientPacketSize", 68, 20, 69, 21, 1, 2000, 100, 10, 22);
        ConfigureNumeric(_maxMessages, "etMaxClientMsgCount", 68, 47, 69, 21, 1, 100, 5, 1, 24);

        var attackGroup = new GroupBox
        {
            Name = "GroupBox7", Text = "攻击操作",
            Location = new Point(8, 73), Size = new Size(153, 74), TabIndex = 2
        };
        ConfigureRadio(_disconnect, "rdDisConnect", "断开连接", 8, 16, 129, 17);
        ConfigureRadio(_temporaryMethod, "rdAddTempList", "加入动态过滤列表", 8, 33, 140, 17);
        ConfigureRadio(_permanentMethod, "rdAddBlockList", "加入永久过滤列表", 8, 51, 140, 17);
        attackGroup.Controls.Add(_disconnect);
        attackGroup.Controls.Add(_temporaryMethod);
        attackGroup.Controls.Add(_permanentMethod);
        ConfigureCheck(_kickOversize, "cbKickOverPacketSize", "异常掉线处理", 8, 122, 140, 17);
        trafficGroup.Controls.Add(_packetSize);
        trafficGroup.Controls.Add(_maxMessages);
        trafficGroup.Controls.Add(attackGroup);
        page.Controls.Add(trafficGroup);
        page.Controls.Add(_kickOversize);

        var note = new Label
        {
            Name = "Label13",
            Text = "注意：以上参数调节后将立即生效！鼠标移动到控件上，可以查看提示。",
            ForeColor = Color.Red,
            Location = new Point(29, 330), Size = new Size(384, 12),
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(note);
        _save.Name = "btnSave";
        _save.Text = "保存(&S)";
        _save.Location = new Point(432, 323);
        _save.Size = new Size(81, 26);
        _save.TabIndex = 1;
        _close.Name = "btnClose";
        _close.Text = "关闭(&O)";
        _close.Location = new Point(519, 323);
        _close.Size = new Size(81, 26);
        _close.TabIndex = 2;
        _close.DialogResult = DialogResult.Cancel;
        Controls.Add(_save);
        Controls.Add(_close);

        _active.ContextMenuStrip = BuildActiveMenu();
        _temporary.ContextMenuStrip = BuildTemporaryMenu();
        _permanent.ContextMenuStrip = BuildPermanentMenu();
        _ranges.ContextMenuStrip = BuildRangeMenu();
    }

    private static void AddLabel(Control parent, string name, string text, int x, int y, int width, int height)
    {
        parent.Controls.Add(new Label
        {
            Name = name, Text = text, Location = new Point(x, y), Size = new Size(width, height),
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft
        });
    }

    private static void ConfigureList(ListBox list, string name, Point location, Size size, bool Sorted)
    {
        list.Name = name;
        list.Location = location;
        list.Size = size;
        list.ItemHeight = 12;
        list.IntegralHeight = false;
        list.Sorted = Sorted;
        list.TabStop = true;
    }

    private static void ConfigureNumeric(NumericUpDown control, string name, int x, int y, int width, int height,
        decimal min, decimal max, decimal initial, decimal increment, int tag)
    {
        control.Name = name;
        control.Location = new Point(x, y);
        control.Size = new Size(width, height);
        control.Minimum = min;
        control.Maximum = max;
        control.Value = initial;
        control.Increment = increment;
        control.Tag = tag;
        control.TextAlign = HorizontalAlignment.Left;
    }

    private static void ConfigureCheck(CheckBox control, string name, string text, int x, int y, int width, int height)
    {
        control.Name = name;
        control.Text = text;
        control.Location = new Point(x, y);
        control.Size = new Size(width, height);
        control.AutoSize = false;
    }

    private static void ConfigureRadio(RadioButton control, string name, string text, int x, int y, int width, int height)
    {
        control.Name = name;
        control.Text = text;
        control.Location = new Point(x, y);
        control.Size = new Size(width, height);
        control.AutoSize = false;
    }

    private ContextMenuStrip BuildActiveMenu()
    {
        var menu = new ContextMenuStrip();
        AddMenuItem(menu, "刷新(&R)", (_, _) => RefreshActive());
        AddMenuItem(menu, "排序(&S)", (_, _) => SortActive());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "踢下线(&K)", (_, _) => ConfirmAndKickSelectedActive());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "加入动态过滤列表(&A)", (_, _) => MoveSelectedActiveToTemporary());
        AddMenuItem(menu, "加入永久过滤列表(&D)", (_, _) => MoveSelectedActiveToPermanent());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "全部加入动态过滤列表(&T)", (_, _) => MoveAllActiveTo(BlockIpMethod.TemporaryBlock));
        AddMenuItem(menu, "全部加入永久过滤列表(&B)", (_, _) => MoveAllActiveTo(BlockIpMethod.PermanentBlock));
        menu.Opening += (_, _) =>
        {
            PacketRuleMenuState state = GetMenuState();
            SetEnabled(menu, "排序", state.SortActive);
            SetEnabled(menu, "踢下线", state.KickActive);
            SetEnabled(menu, "加入动态", state.AddActiveToTemporary);
            SetEnabled(menu, "加入永久", state.AddActiveToPermanent);
            SetEnabled(menu, "全部加入动态", state.MoveActiveAllToTemporary);
            SetEnabled(menu, "全部加入永久", state.MoveActiveAllToPermanent);
        };
        return menu;
    }

    private ContextMenuStrip BuildTemporaryMenu()
    {
        var menu = new ContextMenuStrip();
        AddMenuItem(menu, "刷新(&R)", (_, _) => RefreshTemporary());
        AddMenuItem(menu, "排序(&S)", (_, _) => SortTemporary());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "增加(&A)", (_, _) => AddTemporaryFromPrompt());
        AddMenuItem(menu, "删除(&D)", (_, _) => DeleteSelectedTemporary());
        AddMenuItem(menu, "全部删除(&C)", (_, _) => DeleteAllTemporary());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "加入永久过滤列表(&A)", (_, _) => MoveSelectedTemporaryToPermanent());
        AddMenuItem(menu, "全部加入永久过滤列表(&B)", (_, _) => MoveAllTemporaryToPermanent());
        menu.Opening += (_, _) =>
        {
            PacketRuleMenuState state = GetMenuState();
            SetEnabled(menu, "排序", state.SortTemporary);
            SetEnabled(menu, "删除(&D)", state.DeleteTemporary);
            SetEnabled(menu, "加入永久过滤", state.MoveTemporaryToPermanent);
            SetEnabled(menu, "全部加入永久", state.MoveTemporaryAllToPermanent);
        };
        return menu;
    }

    private ContextMenuStrip BuildPermanentMenu()
    {
        var menu = new ContextMenuStrip();
        AddMenuItem(menu, "刷新(&R)", (_, _) => RefreshPermanent());
        AddMenuItem(menu, "排序(&S)", (_, _) => SortPermanent());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "增加(&A)", (_, _) => AddPermanentFromPrompt());
        AddMenuItem(menu, "删除(&D)", (_, _) => DeleteSelectedPermanent());
        AddMenuItem(menu, "全部删除(&C)", (_, _) => DeleteAllPermanent());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "加入动态过滤列表(&A)", (_, _) => MoveSelectedPermanentToTemporary());
        AddMenuItem(menu, "全部加入动态过滤列表(&T)", (_, _) => MoveAllPermanentToTemporary());
        menu.Opening += (_, _) =>
        {
            PacketRuleMenuState state = GetMenuState();
            SetEnabled(menu, "排序", state.SortPermanent);
            SetEnabled(menu, "删除(&D)", state.DeletePermanent);
            SetEnabled(menu, "加入动态过滤", state.MovePermanentToTemporary);
            SetEnabled(menu, "全部加入动态", state.MovePermanentAllToTemporary);
        };
        return menu;
    }

    private ContextMenuStrip BuildRangeMenu()
    {
        var menu = new ContextMenuStrip();
        AddMenuItem(menu, "修改(&M)", (_, _) => ModifySelectedIpRangeFromPrompt());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "增加(&A)", (_, _) => AddIpRangeFromPrompt());
        AddMenuItem(menu, "删除(&D)", (_, _) => DeleteSelectedIpRange());
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "全部删除(&C)", (_, _) => DeleteAllIpRanges());
        menu.Opening += (_, _) =>
        {
            PacketRuleMenuState state = GetMenuState();
            SetEnabled(menu, "修改", state.ModifyRange);
            SetEnabled(menu, "删除(&D)", state.DeleteRange);
            SetEnabled(menu, "全部删除(&C)", state.DeleteAllRanges);
        };
        return menu;
    }

    private static ToolStripMenuItem AddMenuItem(ContextMenuStrip menu, string text, EventHandler click)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += click;
        menu.Items.Add(item);
        return item;
    }

    private static void SetEnabled(ContextMenuStrip menu, string captionPart, bool enabled)
    {
        foreach (ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>())
            if (item.Text?.Contains(captionPart, StringComparison.Ordinal) == true) item.Enabled = enabled;
    }

    private void BindEvents()
    {
        _save.Click += (_, _) => Save();
        _close.Click += (_, _) => Close();
        _maxConnections.Tag = 20;
        _timeoutSeconds.Tag = 21;
        _packetSize.Tag = 22;
        _maxMessages.Tag = 24;
        _maxConnections.ValueChanged += NumericChanged;
        _timeoutSeconds.ValueChanged += NumericChanged;
        _packetSize.ValueChanged += NumericChanged;
        _maxMessages.ValueChanged += NumericChanged;
        _defenceCc.CheckedChanged += (_, _) => { if (_showOpen) { _host.Settings.DefenceCcPacket = _defenceCc.Checked; MarkDirty(); } };
        _checkNull.CheckedChanged += (_, _) => { if (_showOpen) { _host.Settings.CheckNullSession = _checkNull.Checked; MarkDirty(); } };
        _kickOversize.CheckedChanged += (_, _) => { if (_showOpen) { _host.Settings.KickOverPacketSize = _kickOversize.Checked; MarkDirty(); } };
        _disconnect.CheckedChanged += RadioChanged;
        _temporaryMethod.CheckedChanged += RadioChanged;
        _permanentMethod.CheckedChanged += RadioChanged;
        _ranges.DoubleClick += (_, _) => ModifySelectedIpRangeFromPrompt();
    }

    public void LoadFromHost()
    {
        _showOpen = false;
        _active.Items.Clear();
        _temporary.Items.Clear();
        _permanent.Items.Clear();
        _ranges.Items.Clear();
        if (_host.ServiceStarted) RefreshActive();
        CopyEntries(_host.TemporaryBlockList, _temporary);
        CopyEntries(_host.PermanentBlockList, _permanent);
        foreach (var range in _host.BlockedIpRanges) _ranges.Items.Add(range);

        var settings = _host.Settings;
        _maxConnections.Value = Clamp(_maxConnections, settings.MaxConnectOfIp);
        _timeoutSeconds.Value = Clamp(_timeoutSeconds, settings.ClientTimeoutMilliseconds / 1000);
        _packetSize.Value = Clamp(_packetSize, settings.NormalClientPacketSize);
        _maxMessages.Value = Clamp(_maxMessages, settings.MaxClientPacketCount);
        _defenceCc.Checked = settings.DefenceCcPacket;
        _checkNull.Checked = settings.CheckNullSession;
        _kickOversize.Checked = settings.KickOverPacketSize;
        _disconnect.Checked = settings.BlockMethod == BlockIpMethod.Disconnect;
        _temporaryMethod.Checked = settings.BlockMethod == BlockIpMethod.TemporaryBlock;
        _permanentMethod.Checked = settings.BlockMethod == BlockIpMethod.PermanentBlock;
        _save.Enabled = false;
        _showOpen = true;
    }

    private static decimal Clamp(NumericUpDown input, int value) => Math.Clamp(value, (int)input.Minimum, (int)input.Maximum);

    private static void CopyEntries(IEnumerable<PacketRuleEntry> source, ListBox target)
    {
        foreach (var entry in source) target.Items.Add(entry);
    }

    public void RefreshActive()
    {
        if (!_host.ServiceStarted) return;
        _active.Items.Clear();
        foreach (var session in _host.Sessions)
            if (session is { GameServerActive: true, KickPending: false })
                _active.Items.Add(new ActiveEntry(FormatActiveAddress(session), session));
    }

    private static string FormatActiveAddress(IPacketRuleSession session) =>
        string.IsNullOrWhiteSpace(session.CharacterName) ? session.IpAddress : $"{session.IpAddress} {session.CharacterName}";

    private void NumericChanged(object? sender, EventArgs e)
    {
        if (!_showOpen || sender is not NumericUpDown control) return;
        int value = (int)control.Value;
        switch ((int)control.Tag!)
        {
            case 20: _host.Settings.MaxConnectOfIp = value; break;
            case 21: _host.Settings.ClientTimeoutMilliseconds = checked(value * 1000); break;
            case 22: _host.Settings.NormalClientPacketSize = value; break;
            case 24: _host.Settings.MaxClientPacketCount = value; break;
        }
        MarkDirty();
    }

    private void RadioChanged(object? sender, EventArgs e)
    {
        if (!_showOpen || sender is not RadioButton { Checked: true } radio) return;
        var previous = _host.Settings.BlockMethod;
        _host.Settings.BlockMethod = radio == _disconnect ? BlockIpMethod.Disconnect :
            radio == _temporaryMethod ? BlockIpMethod.TemporaryBlock : BlockIpMethod.PermanentBlock;
        if (previous != _host.Settings.BlockMethod) MarkDirty();
    }

    private void MarkDirty() => _save.Enabled = true;

    public void Save()
    {
        _save.Enabled = false;
        _host.SaveConfig(1);
        _host.SaveBlockIpList();
        _host.SaveBlockIpAreaList();
    }

    public PacketRuleMenuState GetMenuState() => new(
        _active.Items.Count > 0, HasSelection(_active), HasSelection(_active), HasSelection(_active),
        HasSelection(_active), HasSelection(_active),
        _temporary.Items.Count > 0, _temporary.Items.Count > 0, true, HasSelection(_temporary),
        _permanent.Items.Count > 0, _permanent.Items.Count > 0, HasSelection(_permanent), HasSelection(_permanent),
        HasSelection(_ranges), HasSelection(_ranges), _ranges.Items.Count > 0);

    private static bool HasSelection(ListBox list) => list.SelectedIndex >= 0 && list.SelectedIndex < list.Items.Count;

    public void MoveAllPermanentToTemporary()
    {
        foreach (var item in _permanent.Items.Cast<object>().OfType<PacketRuleEntry>().ToArray())
            if (IndexOfAddress(_temporary, item.Address) < 0) _temporary.Items.Add(item);
        _permanent.Items.Clear();
        Replace(_host.PermanentBlockList, Entries(_permanent)); // cleared, Delphi clears its backing list too
        Replace(_host.TemporaryBlockList, Entries(_temporary));
    }

    public void MoveAllTemporaryToPermanent()
    {
        foreach (var item in _temporary.Items.Cast<object>().OfType<PacketRuleEntry>().ToArray())
            if (IndexOfAddress(_permanent, item.Address) < 0) _permanent.Items.Add(item);
        _temporary.Items.Clear();
        Replace(_host.PermanentBlockList, Entries(_permanent));
        Replace(_host.TemporaryBlockList, Entries(_temporary));
    }

    public void MoveSelectedActiveToTemporary() => MoveSelectedActive(BlockIpMethod.TemporaryBlock);
    public void MoveSelectedActiveToPermanent() => MoveSelectedActive(BlockIpMethod.PermanentBlock);

    private void MoveSelectedActive(BlockIpMethod target)
    {
        if (!HasSelection(_active) || _active.SelectedItem is not ActiveEntry active) return;
        string address = FirstAddress(active.Display);
        if (!_host.Confirm($"是否确认将此IP: {address} 加入{(target == BlockIpMethod.TemporaryBlock ? "动态" : "永久")}过滤列表中？\r\n加入过滤列表后，此IP建立的所有连接将被强行中断。", "确认信息")) return;
        if (!TryGetNativeIp(address, out int native)) return;
        var list = target == BlockIpMethod.TemporaryBlock ? _temporary : _permanent;
        var backing = target == BlockIpMethod.TemporaryBlock ? _host.TemporaryBlockList : _host.PermanentBlockList;
        if (!backing.Any(x => x.NativeAddress == native))
        {
            var entry = new PacketRuleEntry(address, native);
            list.Items.Add(entry);
            backing.Add(entry);
        }
        _host.CloseConnectionsFromIp(native);
        RefreshActive();
    }

    public void MoveAllActiveTo(BlockIpMethod target)
    {
        if (_active.Items.Count == 0) return;
        string label = target == BlockIpMethod.TemporaryBlock ? "动态" : "永久";
        if (!_host.Confirm($"是否确认将此所有的IP连接加入{label}过滤列表中？\r\n加入过滤列表后，列表中IP建立的所有连接将被强行中断。", "确认信息")) return;
        var list = target == BlockIpMethod.TemporaryBlock ? _temporary : _permanent;
        var backing = target == BlockIpMethod.TemporaryBlock ? _host.TemporaryBlockList : _host.PermanentBlockList;
        foreach (var active in _active.Items.Cast<object>().OfType<ActiveEntry>())
        {
            if (!TryGetNativeIp(FirstAddress(active.Display), out int native)) continue;
            if (active.Session is { GameServerActive: true } session)
            {
                if (!backing.Any(x => x.NativeAddress == session.NativeIpAddress))
                {
                    var entry = new PacketRuleEntry(FirstAddress(active.Display), session.NativeIpAddress);
                    list.Items.Add(entry);
                    backing.Add(entry);
                }
                _host.CloseConnectionsFromIp(session.NativeIpAddress);
            }
        }
        RefreshActive();
    }

    public void MoveSelectedTemporaryToPermanent() => MoveSelectedBetween(_temporary, _host.TemporaryBlockList, _permanent, _host.PermanentBlockList);
    public void MoveSelectedPermanentToTemporary() => MoveSelectedBetween(_permanent, _host.PermanentBlockList, _temporary, _host.TemporaryBlockList);

    private static void MoveSelectedBetween(ListBox source, IList<PacketRuleEntry> sourceBacking,
        ListBox target, IList<PacketRuleEntry> targetBacking)
    {
        if (!HasSelection(source) || source.SelectedItem is not PacketRuleEntry entry) return;
        if (!targetBacking.Any(x => x.Address == entry.Address))
        {
            target.Items.Add(entry);
            targetBacking.Add(entry);
        }
        RemoveBacking(sourceBacking, entry);
        source.Items.RemoveAt(source.SelectedIndex);
    }

    public void DeleteSelectedTemporary() => DeleteSelected(_temporary, _host.TemporaryBlockList);
    public void DeleteSelectedPermanent() => DeleteSelected(_permanent, _host.PermanentBlockList);
    private static void DeleteSelected(ListBox list, IList<PacketRuleEntry> backing)
    {
        if (!HasSelection(list) || list.SelectedItem is not PacketRuleEntry entry) return;
        RemoveBacking(backing, entry);
        list.Items.RemoveAt(list.SelectedIndex);
    }

    public void DeleteAllTemporary() { _temporary.Items.Clear(); _host.TemporaryBlockList.Clear(); }
    public void DeleteAllPermanent() { _permanent.Items.Clear(); _host.PermanentBlockList.Clear(); }
    public void SortActive() => Sort(_active);
    public void SortTemporary() => Sort(_temporary);
    public void SortPermanent() => Sort(_permanent);

    private static void Sort(ListBox list)
    {
        var sorted = list.Items.Cast<object>().OrderBy(x => x.ToString(), StringComparer.CurrentCulture).ToArray();
        list.Items.Clear();
        list.Items.AddRange(sorted);
    }

    public bool AddTemporary(string address) => AddIp(address, _temporary, _host.TemporaryBlockList, false);
    public bool AddPermanent(string address) => AddIp(address, _permanent, _host.PermanentBlockList, false);

    public bool AddTemporaryFromPrompt() => AddFromPrompt("永久IP过滤", "请输入一个新的IP地址: ", _temporary, _host.TemporaryBlockList);
    public bool AddPermanentFromPrompt() => AddFromPrompt("永久IP过滤", "请输入一个新的IP地址: ", _permanent, _host.PermanentBlockList);

    private bool AddFromPrompt(string title, string prompt, ListBox list, IList<PacketRuleEntry> backing)
    {
        if (!_host.TryPrompt(title, prompt, string.Empty, out var address)) return false;
        if (AddIp(address, list, backing, true)) return true;
        _host.ShowMessage("输入的地址格式错误！", "错误信息", MessageBoxIcon.Error);
        return false;
    }

    private static bool AddIp(string address, ListBox list, IList<PacketRuleEntry> backing, bool keepDuplicate)
    {
        if (!TryGetNativeIp(address, out int native)) return false;
        if (!keepDuplicate && backing.Any(x => x.NativeAddress == native)) return true;
        var entry = new PacketRuleEntry(address, native);
        list.Items.Add(entry);
        backing.Add(entry);
        return true;
    }

    public bool AddIpRange(string text)
    {
        if (!TryParseRange(text, out var range))
        {
            _host.ShowMessage("输入格式错误，正确格式如下：192.168.1.1-192.168.1.255", "错误", MessageBoxIcon.Error);
            return false;
        }
        if (_host.BlockedIpRanges.Any(x => x.Low == range.Low && x.High == range.High))
        {
            _host.ShowMessage("输入的IP范围已经存在于列表中！", "提示", MessageBoxIcon.Warning);
            return false;
        }
        _host.BlockedIpRanges.Add(range);
        _ranges.Items.Add(range);
        MarkDirty();
        return true;
    }

    public bool AddIpRangeFromPrompt()
    {
        if (!_host.TryPrompt("IP段过滤", "输入一个由小到大的IP范围，中间用\"-\"号间隔", string.Empty, out var text)) return false;
        return AddIpRange(text);
    }

    public bool ModifySelectedIpRange(string text)
    {
        if (!HasSelection(_ranges)) return false;
        if (!TryParseRange(text, out var replacement))
        {
            _host.ShowMessage("输入格式错误，正确格式如下：192.168.1.1-192.168.1.255", "错误", MessageBoxIcon.Error);
            return false;
        }
        int i = _ranges.SelectedIndex;
        var old = (IpAddressRange)_ranges.Items[i]!;
        int hostIndex = IndexOfRange(old);
        if (hostIndex >= 0) _host.BlockedIpRanges[hostIndex] = replacement;
        _ranges.Items[i] = replacement;
        MarkDirty();
        return true;
    }

    public bool ModifySelectedIpRangeFromPrompt()
    {
        if (!HasSelection(_ranges)) return false;
        string initial = _ranges.SelectedItem is IpAddressRange r ? r.Text : _ranges.SelectedItem?.ToString() ?? string.Empty;
        if (!_host.TryPrompt("IP段过滤修改", "请注意输入格式(192.168.1.1-192.168.1.255)", initial, out var text)) return false;
        return ModifySelectedIpRange(text);
    }

    public void DeleteSelectedIpRange()
    {
        if (!HasSelection(_ranges)) return;
        var entry = _ranges.SelectedItem as IpAddressRange;
        _ranges.Items.RemoveAt(_ranges.SelectedIndex);
        if (entry is not null)
        {
            int i = IndexOfRange(entry);
            if (i >= 0) _host.BlockedIpRanges.RemoveAt(i);
        }
        MarkDirty();
    }

    public void DeleteAllIpRanges()
    {
        _ranges.Items.Clear();
        _host.BlockedIpRanges.Clear();
        MarkDirty();
    }

    public bool ConfirmAndKickSelectedActive()
    {
        if (!HasSelection(_active) || _active.SelectedItem is not ActiveEntry active) return false;
        if (!_host.Confirm($"是否确认将 {active.Display} 的连接断开？", "确认信息")) return false;
        var session = active.Session;
        if (session.GameServerActive && !session.KickPending)
        {
            if (session.LoginHandleState >= 2)
            {
                session.SendOutOfConnection();
                session.KickPending = true;
            }
            else session.CloseClientSocket();
        }
        RefreshActive();
        return true;
    }

    public void RefreshTemporary() => RefreshList(_host.TemporaryBlockList, _temporary);
    public void RefreshPermanent() => RefreshList(_host.PermanentBlockList, _permanent);
    private static void RefreshList(IEnumerable<PacketRuleEntry> source, ListBox target)
    {
        target.Items.Clear();
        CopyEntries(source, target);
    }

    private int IndexOfRange(IpAddressRange value)
    {
        for (int i = 0; i < _host.BlockedIpRanges.Count; i++)
            if (_host.BlockedIpRanges[i].Low == value.Low && _host.BlockedIpRanges[i].High == value.High) return i;
        return -1;
    }

    private static void RemoveBacking(IList<PacketRuleEntry> backing, PacketRuleEntry entry)
    {
        int i = -1;
        for (int n = 0; n < backing.Count; n++)
            if (ReferenceEquals(backing[n], entry) || (backing[n].NativeAddress == entry.NativeAddress && backing[n].Address == entry.Address)) { i = n; break; }
        if (i >= 0) backing.RemoveAt(i);
    }

    private static int IndexOfAddress(ListBox list, string address)
    {
        for (int i = 0; i < list.Items.Count; i++)
            if (list.Items[i] is PacketRuleEntry entry && entry.Address.Equals(address, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static void Replace(IList<PacketRuleEntry> list, IEnumerable<PacketRuleEntry> values)
    {
        list.Clear();
        foreach (var value in values) list.Add(value);
    }

    private static IEnumerable<PacketRuleEntry> Entries(ListBox list) => list.Items.Cast<object>().OfType<PacketRuleEntry>();
    private static string FirstAddress(string value) => value.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? value.Trim();

    private static bool TryGetNativeIp(string value, out int nativeIp)
    {
        nativeIp = 0;
        if (!IPAddress.TryParse(value.Trim(), out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        byte[] bytes = ip.GetAddressBytes();
        nativeIp = BitConverter.ToInt32(bytes, 0);
        return nativeIp != -1; // inet_addr returns INADDR_NONE for the all-ones address.
    }

    private static bool TryParseRange(string text, out IpAddressRange range)
    {
        range = default!;
        int hyphen = text.IndexOf('-');
        if (hyphen < 0) return false;
        string first = text[..hyphen].Trim();
        string second = text[(hyphen + 1)..].Trim();
        if (!TryGetBigEndianIp(first, out uint low) || !TryGetBigEndianIp(second, out uint high)) return false;
        if (low > high) (low, high) = (high, low);
        range = new IpAddressRange(text, low, high);
        return true;
    }

    private static bool TryGetBigEndianIp(string value, out uint result)
    {
        result = 0;
        if (!IPAddress.TryParse(value, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        foreach (byte b in ip.GetAddressBytes()) result = (result << 8) | b;
        return result != uint.MaxValue;
    }

    private sealed record ActiveEntry(string Display, IPacketRuleSession Session)
    {
        public override string ToString() => Display;
    }
}
