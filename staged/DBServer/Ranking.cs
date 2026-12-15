using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

namespace GameOfGeeM2.CSharp.DBServer;

public enum RankingCategory
{
    Humans,
    Warriors,
    Wizards,
    Taoists,
    Heroes,
    HeroWarriors,
    HeroWizards,
    HeroTaoists,
    Masters
}

/// <summary>Managed view of DBServer.RoleDB.TRoleRankData.</summary>
public sealed record RoleRankData(string HumanName, string HeroName, uint Level, uint MasterCount);

/// <summary>Settings shared with DBShare globals; edits take effect immediately, persistence is explicit.</summary>
public sealed record RankingSettings
{
    public bool AutoRefresh { get; init; } = true;
    public int RankingCount { get; init; } = 100;
    public int MinimumLevel { get; init; } = 20;
    public int MaximumLevel { get; init; } = 500;
    public int RefreshHour1 { get; init; }
    public int RefreshHour2 { get; init; }
    public int RefreshMinute1 { get; init; } = 5;
    public int RefreshMinute2 { get; init; } = 5;
    public int AutoRefreshType { get; init; }
}

public sealed record RankingRow(string Index, string PrimaryName, string? HumanName, string Value);

/// <summary>Maps DBServer's nine rank lists to the exact columns shown in Ranking.dfm.</summary>
public static class RankingPresenter
{
    public static IReadOnlyList<RankingRow> BuildRows(RankingCategory category, IReadOnlyList<RoleRankData> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rows = new RankingRow[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            RoleRankData item = source[i];
            rows[i] = category switch
            {
                RankingCategory.Humans or RankingCategory.Warriors or RankingCategory.Wizards or RankingCategory.Taoists =>
                    new RankingRow(i.ToString(), item.HumanName, null, item.Level.ToString()),
                RankingCategory.Heroes or RankingCategory.HeroWarriors or RankingCategory.HeroWizards or RankingCategory.HeroTaoists =>
                    new RankingRow(i.ToString(), item.HeroName, item.HumanName, item.Level.ToString()),
                RankingCategory.Masters => new RankingRow(i.ToString(), item.HumanName, null, item.MasterCount.ToString()),
                _ => throw new ArgumentOutOfRangeException(nameof(category))
            };
        }
        return rows;
    }
}

/// <summary>
/// Host bridge for DBShare globals, RankingEngine and g_sConfFileName.
/// SaveRankingSettings must write the Setup keys used by ButtonSaveClick.
/// Rank lists returned here should be a stable snapshot for the duration of display.
/// </summary>
public interface IRankingHost
{
    RankingSettings LoadRankingSettings();
    void ApplyRankingSettings(RankingSettings settings);
    void SaveRankingSettings(RankingSettings settings);
    bool IsRankingRefreshActive { get; }
    uint GetTickCount();
    void SetAutoRefreshTick(uint tick);
    void RefreshRankingEngine();
    IReadOnlyList<RoleRankData> GetRankList(RankingCategory category);
}

/// <summary>Injectable operations for TIniFile-compatible ranking configuration persistence.</summary>
public interface IRankingIniStore
{
    bool ReadBool(string section, string key, bool defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

public static class RankingSettingsPersistence
{
    public static RankingSettings Load(IRankingIniStore ini, RankingSettings? defaults = null)
    {
        ArgumentNullException.ThrowIfNull(ini);
        RankingSettings d = defaults ?? new RankingSettings();
        return d with
        {
            AutoRefresh = ini.ReadBool("Setup", "AutoRefRanking", d.AutoRefresh),
            RankingCount = ini.ReadInteger("Setup", "RankingCount", d.RankingCount),
            MinimumLevel = ini.ReadInteger("Setup", "RankingMinLevel", d.MinimumLevel),
            MaximumLevel = ini.ReadInteger("Setup", "RankingMaxLevel", d.MaximumLevel),
            RefreshHour1 = ini.ReadInteger("Setup", "RefRankingHour1", d.RefreshHour1),
            RefreshHour2 = ini.ReadInteger("Setup", "RefRankingHour2", d.RefreshHour2),
            RefreshMinute1 = ini.ReadInteger("Setup", "RefRankingMinute1", d.RefreshMinute1),
            RefreshMinute2 = ini.ReadInteger("Setup", "RefRankingMinute2", d.RefreshMinute2),
            AutoRefreshType = ini.ReadInteger("Setup", "AutoRefRankingType", d.AutoRefreshType)
        };
    }

    public static void Save(IRankingIniStore ini, RankingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(settings);
        ini.WriteBool("Setup", "AutoRefRanking", settings.AutoRefresh);
        ini.WriteInteger("Setup", "RankingCount", settings.RankingCount);
        ini.WriteInteger("Setup", "RankingMinLevel", settings.MinimumLevel);
        ini.WriteInteger("Setup", "RankingMaxLevel", settings.MaximumLevel);
        ini.WriteInteger("Setup", "RefRankingHour1", settings.RefreshHour1);
        ini.WriteInteger("Setup", "RefRankingHour2", settings.RefreshHour2);
        ini.WriteInteger("Setup", "RefRankingMinute1", settings.RefreshMinute1);
        ini.WriteInteger("Setup", "RefRankingMinute2", settings.RefreshMinute2);
        ini.WriteInteger("Setup", "AutoRefRankingType", settings.AutoRefreshType);
    }
}

/// <summary>WinForms port of DBServer/Ranking.pas. Ranking calculation remains in the host engine.</summary>
public sealed class RankingForm : Form
{
    private static readonly RankingCategory[] Categories =
    [
        RankingCategory.Humans, RankingCategory.Warriors, RankingCategory.Wizards, RankingCategory.Taoists,
        RankingCategory.Heroes, RankingCategory.HeroWarriors, RankingCategory.HeroWizards,
        RankingCategory.HeroTaoists, RankingCategory.Masters
    ];

    private readonly IRankingHost _host;
    private readonly CheckBox _autoRefresh;
    private readonly NumericUpDown _rankingCount;
    private readonly NumericUpDown _minLevel;
    private readonly NumericUpDown _maxLevel;
    private readonly NumericUpDown _hour1;
    private readonly NumericUpDown _hour2;
    private readonly NumericUpDown _minute1;
    private readonly NumericUpDown _minute2;
    private readonly RadioButton _daily;
    private readonly RadioButton _interval;
    private readonly Button _save;
    private readonly Button _refresh;
    private readonly System.Windows.Forms.Timer _initialDisplayTimer;
    private readonly Dictionary<RankingCategory, ListView> _lists = new();
    private bool _isRefreshing;
    private bool _loading;
    private RankingSettings _settings = new();

    public RankingForm(IRankingHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "排行榜管理";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(450, 465);
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);

        var group = new GroupBox { Left = 8, Top = 8, Width = 433, Height = 97, Text = "排行榜设置" };
        Controls.Add(group);

        _autoRefresh = new CheckBox { Left = 8, Top = 16, Width = 105, Text = "自动刷新排行榜" };
        group.Controls.Add(_autoRefresh);
        AddLabel(group, "排行榜数量：", 216, 18, 72);
        _rankingCount = Spin(group, 288, 14, 49, 1, 200);

        AddLabel(group, "起始等级:", 8, 44, 54);
        _minLevel = Spin(group, 64, 40, 57, 0, 65535);
        AddLabel(group, "级", 128, 44, 12);
        AddLabel(group, "最高等级:", 8, 68, 54);
        _maxLevel = Spin(group, 64, 64, 57, 0, 65535);
        AddLabel(group, "级", 128, 68, 12);
        AddLabel(group, "点", 256, 42, 12);
        AddLabel(group, "小时", 256, 66, 24);
        AddLabel(group, "分", 344, 42, 12);
        AddLabel(group, "分", 344, 66, 12);
        _daily = new RadioButton { Left = 144, Top = 42, Width = 49, Text = "每天" };
        _interval = new RadioButton { Left = 144, Top = 66, Width = 49, Text = "每隔" };
        group.Controls.Add(_daily);
        group.Controls.Add(_interval);
        _hour1 = Spin(group, 200, 40, 49, 0, 65535);
        _hour2 = Spin(group, 200, 64, 49, 0, 65535);
        _minute1 = Spin(group, 288, 40, 49, 0, 65535);
        _minute2 = Spin(group, 288, 64, 49, 0, 65535);

        _save = new Button { Left = 366, Top = 38, Width = 59, Height = 20, Text = "保存(&S)" };
        _save.Click += (_, _) => SaveSettings();
        group.Controls.Add(_save);
        _refresh = new Button { Left = 366, Top = 64, Width = 59, Height = 20, Text = "刷新(&R)" };
        _refresh.Click += (_, _) => ManualRefresh();
        group.Controls.Add(_refresh);

        var pages = new TabControl { Left = 8, Top = 112, Width = 433, Height = 345 };
        Controls.Add(pages);
        var humanTab = new TabPage("个人榜");
        var heroTab = new TabPage("英雄榜");
        var masterTab = new TabPage("名师榜");
        pages.TabPages.AddRange([humanTab, heroTab, masterTab]);

        var humanPage = new TabControl { Dock = DockStyle.Fill };
        humanTab.Controls.Add(humanPage);
        AddRankPage(humanPage, RankingCategory.Humans, "群英榜", false);
        AddRankPage(humanPage, RankingCategory.Warriors, "战神榜", false);
        AddRankPage(humanPage, RankingCategory.Wizards, "法圣榜", false);
        AddRankPage(humanPage, RankingCategory.Taoists, "道尊榜", false);

        var heroPage = new TabControl { Dock = DockStyle.Fill };
        heroTab.Controls.Add(heroPage);
        AddRankPage(heroPage, RankingCategory.Heroes, "群英榜", true);
        AddRankPage(heroPage, RankingCategory.HeroWarriors, "战神榜", true);
        AddRankPage(heroPage, RankingCategory.HeroWizards, "法圣榜", true);
        AddRankPage(heroPage, RankingCategory.HeroTaoists, "道尊榜", true);
        AddMasterList(masterTab);

        _autoRefresh.CheckedChanged += (_, _) => UpdateSettings(s => s with { AutoRefresh = _autoRefresh.Checked });
        _rankingCount.ValueChanged += (_, _) => UpdateSettings(s => s with { RankingCount = (int)_rankingCount.Value });
        _minLevel.ValueChanged += (_, _) => UpdateSettings(s => s with { MinimumLevel = (int)_minLevel.Value });
        _maxLevel.ValueChanged += (_, _) => UpdateSettings(s => s with { MaximumLevel = (int)_maxLevel.Value });
        _hour1.ValueChanged += (_, _) => UpdateSettings(s => s with { RefreshHour1 = (int)_hour1.Value });
        _hour2.ValueChanged += (_, _) => UpdateSettings(s => s with { RefreshHour2 = (int)_hour2.Value });
        _minute1.ValueChanged += (_, _) => UpdateSettings(s => s with { RefreshMinute1 = (int)_minute1.Value });
        _minute2.ValueChanged += (_, _) => UpdateSettings(s => s with { RefreshMinute2 = (int)_minute2.Value });
        // Both radio buttons share RadioButton1Click in the Delphi DFM.
        _daily.Click += UpdateAutoRefreshType;
        _interval.Click += UpdateAutoRefreshType;

        _initialDisplayTimer = new System.Windows.Forms.Timer { Enabled = false, Interval = 1000 };
        _initialDisplayTimer.Tick += (_, _) =>
        {
            _initialDisplayTimer.Enabled = false;
            RefreshDisplayedRanks();
        };
        FormClosing += (_, e) => { if (_isRefreshing) e.Cancel = true; };
        Load += (_, _) => LoadSettings();
    }

    public void Open() => ShowDialog();

    public void RefreshDisplayedRanks()
    {
        if (_host.IsRankingRefreshActive || _isRefreshing) return;
        _isRefreshing = true;
        try
        {
            foreach (ListView list in _lists.Values) list.Items.Clear();
            foreach (RankingCategory category in Categories)
            {
                IReadOnlyList<RoleRankData> source = _host.GetRankList(category);
                IReadOnlyList<RankingRow> rows = RankingPresenter.BuildRows(category, source);
                ListView list = _lists[category];
                for (int i = 0; i < rows.Count; i++)
                {
                    if (i % 100 == 0) Application.DoEvents();
                    RankingRow row = rows[i];
                    var item = new ListViewItem(row.Index);
                    item.SubItems.Add(row.PrimaryName);
                    if (row.HumanName is not null) item.SubItems.Add(row.HumanName);
                    item.SubItems.Add(row.Value);
                    list.Items.Add(item);
                }
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void LoadSettings()
    {
        _loading = true;
        RankingSettings settings = _host.LoadRankingSettings();
        _settings = settings;
        _autoRefresh.Checked = settings.AutoRefresh;
        _rankingCount.Value = Clamp(settings.RankingCount, 1, 200);
        _minLevel.Value = Clamp(settings.MinimumLevel, 0, 65535);
        _maxLevel.Value = Clamp(settings.MaximumLevel, 0, 65535);
        _hour1.Value = Clamp(settings.RefreshHour1, 0, 65535);
        _hour2.Value = Clamp(settings.RefreshHour2, 0, 65535);
        _minute1.Value = Clamp(settings.RefreshMinute1, 0, 65535);
        _minute2.Value = Clamp(settings.RefreshMinute2, 0, 65535);
        _daily.Checked = settings.AutoRefreshType == 0;
        _interval.Checked = settings.AutoRefreshType == 1;
        _save.Enabled = false;
        _loading = false;
        _initialDisplayTimer.Enabled = true;
    }

    private void SaveSettings()
    {
        if (_loading) return;
        _host.SaveRankingSettings(_settings);
        _save.Enabled = false;
    }

    private void ManualRefresh()
    {
        Wave9_056_ManualRankingRefreshPolicy.OnClick(new ManualRankingRefreshHost(this));
    }

    private sealed class ManualRankingRefreshHost(RankingForm form) : IWave9_056_ManualRankingRefreshHost
    {
        public bool GlobalRefreshActive => form._host.IsRankingRefreshActive;
        public bool RefreshButtonEnabled
        {
            get => form._refresh.Enabled;
            set => form._refresh.Enabled = value;
        }
        public uint GetTickCount() => form._host.GetTickCount();
        public void SetAutoRefreshTick(uint tick) => form._host.SetAutoRefreshTick(tick);
        public void RefreshRankingEngine() => form._host.RefreshRankingEngine();
        public void RefreshDisplayedRanks() => form.RefreshDisplayedRanks();
    }

    private void UpdateSettings(Func<RankingSettings, RankingSettings> update)
    {
        if (_loading) return;
        _settings = update(_settings);
        _host.ApplyRankingSettings(_settings);
        _save.Enabled = true;
    }

    private void UpdateAutoRefreshType(object? sender, EventArgs e) =>
        UpdateSettings(s => s with { AutoRefreshType = _daily.Checked ? 0 : 1 });

    private void AddRankPage(TabControl pages, RankingCategory category, string caption, bool hero)
    {
        var page = new TabPage(caption);
        pages.TabPages.Add(page);
        var list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            LabelEdit = false,
            MultiSelect = false
        };
        list.Columns.Add("序号", 60);
        if (hero)
        {
            list.Columns.Add("英雄名称", 100);
            list.Columns.Add("角色名称", 100);
        }
        else
        {
            list.Columns.Add("名称", 100);
        }
        list.Columns.Add("等级", 60);
        page.Controls.Add(list);
        _lists.Add(category, list);
    }

    private void AddMasterList(TabPage page)
    {
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, LabelEdit = false, MultiSelect = false };
        list.Columns.Add("序号", 60);
        list.Columns.Add("名称", 100);
        list.Columns.Add("出师徒弟数", 100);
        page.Controls.Add(list);
        _lists.Add(RankingCategory.Masters, list);
    }

    private static NumericUpDown Spin(Control parent, int x, int y, int width, int min, int max)
    {
        var spin = new NumericUpDown { Left = x, Top = y, Width = width, Minimum = min, Maximum = max, ThousandsSeparator = false };
        parent.Controls.Add(spin);
        return spin;
    }

    private static void AddLabel(Control parent, string text, int x, int y, int width) =>
        parent.Controls.Add(new Label { Left = x, Top = y + 3, Width = width, Text = text });

    private static decimal Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
}
