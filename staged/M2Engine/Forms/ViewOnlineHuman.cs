using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Snapshot of one live actor needed by the original online-human window.</summary>
public sealed record OnlineHumanEntry(
    string CharacterName,
    OnlineHumanKind Kind,
    bool IsDummy,
    int Gender,
    int Job,
    int Level,
    string MapName,
    int X,
    int Y,
    string AccountName = "",
    string LoginIp = "",
    int Permission = 0,
    string LocalArea = "",
    long GameGold = 0,
    long GamePoint = 0,
    long PaymentPoint = 0,
    long GameDiamond = 0,
    long GameGird = 0,
    bool IsOffline = false,
    string AutoReply = "",
    OnlineHumanEntry? Master = null,
    object? NativeObject = null);

public enum OnlineHumanKind { Player, Hero, Other }

/// <summary>
/// Adapter for UserEngine lists, actor fields, HumanInfo, selling-player exemptions and Config.
/// List enumeration must return a stable snapshot while holding the source read lock.
/// </summary>
public interface IViewOnlineHumanHost
{
    IReadOnlyList<OnlineHumanEntry> GetPlayersSnapshot();
    IReadOnlyList<OnlineHumanEntry> GetHeroesSnapshot();
    uint TickCount { get; }
    string GameGoldName { get; }
    string GamePointName { get; }
    string PaymentPointName { get; }
    string GameDiamondName { get; }
    string GameGirdName { get; }
    int OnlineUserRefreshTime { get; set; }
    void SaveOnlineUserRefreshTime(int index);
    void MakeOfflinePlayersGhostExceptSellingPlayers();
    void MakeDummyPlayersGhost();
    void OpenHumanInfo(object? nativeObject, IWin32Window owner, int left, int top);
    string GenderName(int value);
    string JobName(int value);
    void ShowMessage(string text, string caption, MessageBoxIcon icon);
}

/// <summary>
/// Managed WinForms port of ViewOnlineHuman.pas. VCL's TStringGrid is replaced with a
/// read-only DataGridView; list sorting, filtering, timeout clearing, refresh controls and
/// the original show/kick actions are retained. Actor ownership and mutation stay in host.
/// </summary>
public sealed class ViewOnlineHumanForm : Form
{
    private static readonly string[] SortNames =
    ["名称", "角色类型", "性别", "职业", "等级", "地图", "IP", "权限", "所在地区"];
    private readonly IViewOnlineHumanHost _host;
    private readonly DataGridView _grid = new();
    private readonly Label _status = new();
    private readonly ComboBox _sort = new();
    private readonly ComboBox _refreshTime = new();
    private readonly TextBox _search = new();
    private readonly CheckBox _showDummyHero = new() { Text = "显示假人英雄", Checked = true, AutoSize = true };
    private readonly CheckBox _showDummy = new() { Text = "显示假人", Checked = true, AutoSize = true };
    private readonly CheckBox _showHuman = new() { Text = "显示玩家", Checked = true, AutoSize = true };
    private readonly CheckBox _showHumanHero = new() { Text = "显示玩家英雄", Checked = true, AutoSize = true };
    private readonly System.Windows.Forms.Timer _timeoutTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 1000 };
    private readonly List<OnlineHumanEntry> _viewList = new();
    private uint _timeoutTick;

    public ViewOnlineHumanForm(IViewOnlineHumanHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "在线人物";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new System.Drawing.Size(964, 457);
        BuildLayout();
        InitializeColumns();
        _refreshTime.Items.AddRange(["不自动刷新", "30秒", "60秒", "90秒"]);
        _refreshTime.DropDownStyle = ComboBoxStyle.DropDownList;
        _refreshTime.SelectedIndex = _host.OnlineUserRefreshTime is >= 0 and <= 3 ? _host.OnlineUserRefreshTime : -1;
        _sort.Items.AddRange(SortNames);
        _sort.DropDownStyle = ComboBoxStyle.DropDownList;
        _sort.SelectedIndexChanged += (_, _) => SortAndRefresh();
        _refreshTime.SelectedIndexChanged += (_, _) => ChangeRefreshTime();
        foreach (var check in new[] { _showDummyHero, _showDummy, _showHuman, _showHumanHero })
            check.CheckedChanged += (_, _) => RefreshList();
        _timeoutTimer.Tick += (_, _) => ExpireCachedList();
        _refreshTimer.Tick += (_, _) => RefreshList();
        FormClosed += (_, _) => { _timeoutTimer.Stop(); _refreshTimer.Stop(); };
        ResetRefreshTimer();
    }

    /// <summary>Equivalent to Open(): load actors, show modally, and stop both timers on close.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        _timeoutTick = _host.TickCount;
        LoadOnlineList();
        RenderRows();
        _timeoutTimer.Start();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    private void BuildLayout()
    {
        _status.Text = "正在读取数据...";
        _status.Dock = DockStyle.Top;
        _status.Height = 24;
        Controls.Add(_status);

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.CellDoubleClick += (_, _) => ShowSelectedHuman();
        Controls.Add(_grid);

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 47,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(6, 7, 4, 2),
            AutoScroll = true
        };
        Controls.Add(panel);
        panel.Controls.Add(new Label { Text = "刷新间隔：", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        _refreshTime.Width = 65;
        panel.Controls.Add(_refreshTime);
        panel.Controls.Add(Button("刷新(&R)", RefreshList));
        panel.Controls.Add(new Label { Text = "排序:", AutoSize = true, Padding = new Padding(7, 7, 0, 0) });
        _sort.Width = 100;
        panel.Controls.Add(_sort);
        _search.Width = 115;
        panel.Controls.Add(_search);
        panel.Controls.Add(Button("搜索(&S)", Search));
        panel.Controls.Add(Button("人物信息(&H)", ShowSelectedHuman));
        panel.Controls.Add(Button("踢离线挂机(&K)", KickOffline));
        panel.Controls.Add(Button("踢假人", KickDummies));
        panel.Controls.Add(_showDummy);
        panel.Controls.Add(_showHuman);
        panel.Controls.Add(_showDummyHero);
        panel.Controls.Add(_showHumanHero);
    }

    private static Button Button(string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 27 };
        button.Click += (_, _) => action();
        return button;
    }

    private void InitializeColumns()
    {
        string[] headers =
        ["序号", "角色名称", "角色类型", "性别", "职业", "等级", "地图", "座标", "登录帐号", "登录IP", "权限", "所在地区",
            _host.GameGoldName, _host.GamePointName, _host.PaymentPointName, _host.GameDiamondName, _host.GameGirdName, "离线挂机", "自动回复"];
        int[] widths = [45, 110, 85, 55, 65, 55, 80, 75, 100, 110, 60, 135, 70, 70, 70, 70, 70, 75, 250];
        for (int i = 0; i < headers.Length; i++)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = headers[i], Width = widths[i], SortMode = DataGridViewColumnSortMode.NotSortable });
    }

    private void LoadOnlineList()
    {
        _viewList.Clear();
        if (_showHumanHero.Checked || _showDummyHero.Checked)
            foreach (var actor in _host.GetHeroesSnapshot())
                if (actor.IsDummy ? _showDummyHero.Checked : _showHumanHero.Checked) _viewList.Add(actor);
        if (_showDummy.Checked || _showHuman.Checked)
            foreach (var actor in _host.GetPlayersSnapshot())
                if (actor.IsDummy ? _showDummy.Checked : _showHuman.Checked) _viewList.Add(actor);
    }

    private void RefreshList()
    {
        _timeoutTick = _host.TickCount;
        LoadOnlineList();
        RenderRows();
    }

    private void SortAndRefresh()
    {
        if (_sort.SelectedIndex < 0) return;
        _timeoutTick = _host.TickCount;
        LoadOnlineList();
        if (_sort.SelectedIndex == 0)
            _viewList.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.CharacterName, b.CharacterName));
        else if (_sort.SelectedIndex is 6 or 8)
        {
            IReadOnlyList<string> sortKeys = _sort.SelectedIndex == 6
                ? Wave9_079_OnlineHumanSortKeyCarryPolicy.IpKeys(_viewList)
                : Wave9_079_OnlineHumanSortKeyCarryPolicy.AreaKeys(_viewList);
            var keyedEntries = _viewList.Select((entry, index) => (Entry: entry, Key: sortKeys[index])).ToList();
            keyedEntries.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Key, b.Key));
            _viewList.Clear();
            _viewList.AddRange(keyedEntries.Select(item => item.Entry));
        }
        else
            _viewList.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(SortKey(a, _sort.SelectedIndex), SortKey(b, _sort.SelectedIndex)));
        RenderRows();
    }

    private static string SortKey(OnlineHumanEntry actor, int column) => column switch
    {
        1 => actor.Kind == OnlineHumanKind.Player ? (actor.IsDummy ? "1" : "0") : (actor.IsDummy ? "3" : "2"),
        2 => actor.Gender.ToString(CultureInfo.InvariantCulture),
        3 => actor.Job.ToString(CultureInfo.InvariantCulture),
        4 => actor.Level.ToString(CultureInfo.InvariantCulture),
        5 => actor.MapName,
        6 => (actor.Kind == OnlineHumanKind.Player ? actor.LoginIp : actor.Master?.LoginIp) ?? string.Empty,
        7 => (actor.Kind == OnlineHumanKind.Player ? actor.Permission : actor.Master?.Permission ?? 0).ToString(CultureInfo.InvariantCulture),
        8 => actor.Kind == OnlineHumanKind.Player ? actor.LocalArea : actor.Master?.LocalArea ?? string.Empty,
        _ => actor.CharacterName
    };

    private void RenderRows()
    {
        _status.Text = "正在取得数据...";
        _grid.Visible = false;
        _grid.Rows.Clear();
        for (int i = 0; i < _viewList.Count; i++)
        {
            var actor = _viewList[i];
            bool hero = actor.Kind == OnlineHumanKind.Hero;
            string kind = hero ? (actor.IsDummy ? "假人英雄" : "玩家英雄") : actor.IsDummy ? "假人" : "玩家";
            var master = hero ? actor.Master : null;
            _grid.Rows.Add(i.ToString(CultureInfo.InvariantCulture), actor.CharacterName, kind,
                _host.GenderName(actor.Gender), _host.JobName(actor.Job), actor.Level.ToString(CultureInfo.InvariantCulture),
                actor.MapName, $"{actor.X}:{actor.Y}", hero ? "" : actor.AccountName,
                hero ? master?.LoginIp ?? "" : actor.LoginIp,
                hero ? master?.Permission.ToString(CultureInfo.InvariantCulture) ?? "" : actor.Permission.ToString(CultureInfo.InvariantCulture),
                hero ? master?.LocalArea ?? "" : actor.LocalArea,
                hero ? "0" : actor.GameGold.ToString(CultureInfo.InvariantCulture),
                hero ? "0" : actor.GamePoint.ToString(CultureInfo.InvariantCulture),
                hero ? "0" : actor.PaymentPoint.ToString(CultureInfo.InvariantCulture),
                hero ? "0" : actor.GameDiamond.ToString(CultureInfo.InvariantCulture),
                hero ? "0" : actor.GameGird.ToString(CultureInfo.InvariantCulture),
                hero ? "否" : actor.IsOffline ? "是" : "否",
                hero ? "" : actor.AutoReply);
        }
        _grid.Visible = true;
        _status.Text = $"在线人物：{_viewList.Count}";
    }

    private void Search()
    {
        string name = TrimDelphi(_search.Text);
        if (name.Length == 0)
        {
            _host.ShowMessage("请输入一个角色名称！", "错误信息", MessageBoxIcon.Exclamation);
            return;
        }
        for (int i = 0; i < _viewList.Count; i++)
            if (string.Equals(_viewList[i].CharacterName, name, StringComparison.CurrentCultureIgnoreCase))
            {
                if (i < _grid.Rows.Count) _grid.CurrentCell = _grid.Rows[i].Cells[0];
                return;
            }
        _host.ShowMessage("角色没有在线！", "提示信息", MessageBoxIcon.Information);
    }

    private void ShowSelectedHuman()
    {
        int index = _grid.CurrentRow?.Index ?? -1;
        if ((uint)index >= (uint)_viewList.Count)
        {
            _host.ShowMessage("请先选择一个要查看的角色！", "提示信息", MessageBoxIcon.Information);
            return;
        }
        var actor = _viewList[index];
        if (actor.NativeObject is null)
        {
            _host.ShowMessage(actor.CharacterName + " 此角色已经不在线！", "提示信息", MessageBoxIcon.Information);
            return;
        }
        _host.OpenHumanInfo(actor.NativeObject, this, Left, Top + 20);
    }

    private void KickOffline()
    {
        _host.MakeOfflinePlayersGhostExceptSellingPlayers();
        RefreshList();
    }

    private void KickDummies()
    {
        _host.MakeDummyPlayersGhost();
        RefreshList();
    }

    private void ExpireCachedList()
    {
        if (unchecked(_host.TickCount - _timeoutTick) > 100_000 && _viewList.Count > 0)
        {
            _viewList.Clear();
            RenderRows();
        }
    }

    private void ChangeRefreshTime()
    {
        int index = _refreshTime.SelectedIndex;
        if (index < 0) return;
        _host.OnlineUserRefreshTime = index;
        _host.SaveOnlineUserRefreshTime(index);
        ResetRefreshTimer();
    }

    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    private void ResetRefreshTimer()
    {
        _refreshTimer.Stop();
        int milliseconds = _refreshTime.SelectedIndex switch { 1 => 30_000, 2 => 60_000, 3 => 90_000, _ => 0 };
        if (milliseconds > 0)
        {
            _refreshTimer.Interval = milliseconds;
            _refreshTimer.Start();
        }
    }
}
