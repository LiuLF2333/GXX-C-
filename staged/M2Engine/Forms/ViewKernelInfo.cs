using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Read-only values displayed by the kernel information window.</summary>
public sealed record KernelConfigurationSnapshot(
    int LoadHumanDbCount,
    int LoadHumanDbErrorCount,
    int SaveHumanDbCount,
    int DbQueryId,
    int ItemNumber,
    int ItemNumberEx,
    int WinLotteryCount,
    int NoWinLotteryCount,
    int[] WinLotteryLevels,
    int[] GlobalValues);

/// <summary>A snapshot of the measurements exposed by one M2 worker thread.</summary>
public sealed record KernelThreadSnapshot(
    string Description,
    uint Handle,
    uint ThreadId,
    uint RunTick,
    uint MinRunTick,
    uint MaxRunTick,
    int CpuUsage,
    int MaxCpuUsage);

/// <summary>
/// Host boundary for M2Share and TM2RunThreadMgr. The form intentionally does
/// not own these global objects; the production adapter reads and updates them.
/// </summary>
public interface IViewKernelInfoHost
{
    void ResetConfiguredThreadMetrics();
    KernelConfigurationSnapshot ReadConfiguration();
    IReadOnlyList<KernelThreadSnapshot> ReadThreads();
    void SetThreadMaxCpuUsage(int index, int value);
}

public sealed record KernelInfoDisplaySnapshot(
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<IReadOnlyList<string>> ThreadRows,
    IReadOnlyList<string> ThreadHeaders,
    IReadOnlyList<string> MemoryHeaders,
    IReadOnlyList<string> MemoryNames,
    IReadOnlyList<int> ClearedMemoryCountRows);

/// <summary>Pure refresh projection matching TfrmViewKernelInfo.TimerTimer.</summary>
public sealed class ViewKernelInfoController
{
    private static readonly string[] ValueNames =
    [
        "EditLoadHumanDBCount", "EditLoadHumanDBErrorCoun", "EditSaveHumanDBCount", "EditHumanDBQueryID",
        "EditItemNumber", "EditItemNumberEx", "EditWinLotteryCount", "EditNoWinLotteryCount",
        "EditWinLotteryLevel1", "EditWinLotteryLevel2", "EditWinLotteryLevel3",
        "EditWinLotteryLevel4", "EditWinLotteryLevel5", "EditWinLotteryLevel6",
        "EditGlobalVal1", "EditGlobalVal2", "EditGlobalVal3", "EditGlobalVal4", "EditGlobalVal5",
        "EditGlobalVal6", "EditGlobalVal7", "EditGlobalVal8", "EditGlobalVal9", "EditGlobalVal10"
    ];

    private static readonly string[] ThreadColumnNames = ["序号", "描述", "句柄", "线程ID", "运行时间", "CPU占用"];
    private static readonly string[] MemoryColumnNames = ["名称", "数量", "大小"];
    private static readonly string[] MemoryRowNames = ["UserItem", "MapItem", "BaseObject", "MapEvent"];
    private readonly IViewKernelInfoHost _host;

    public ViewKernelInfoController(IViewKernelInfoHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>Matches FormCreate's reset of the three configured thread records.</summary>
    public KernelInfoDisplaySnapshot Initialize()
    {
        _host.ResetConfiguredThreadMetrics();
        return new KernelInfoDisplaySnapshot(
            new Dictionary<string, string>(StringComparer.Ordinal),
            [
                ThreadColumnNames,
                Array.Empty<string>(),
                Array.Empty<string>(),
                Array.Empty<string>(),
                Array.Empty<string>()
            ],
            ThreadColumnNames,
            MemoryColumnNames,
            MemoryRowNames,
            [2, 3, 4]);
    }

    /// <summary>Reads current counters and renders the same rows as TimerTimer.</summary>
    public KernelInfoDisplaySnapshot Refresh()
    {
        KernelConfigurationSnapshot config = _host.ReadConfiguration();
        if (config.WinLotteryLevels is null || config.WinLotteryLevels.Length < 6)
            throw new InvalidOperationException("The host must provide all six lottery levels.");
        if (config.GlobalValues is null || config.GlobalValues.Length < 10)
            throw new InvalidOperationException("The host must provide at least ten global values.");

        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["EditLoadHumanDBCount"] = F(config.LoadHumanDbCount),
            ["EditLoadHumanDBErrorCoun"] = F(config.LoadHumanDbErrorCount),
            ["EditSaveHumanDBCount"] = F(config.SaveHumanDbCount),
            ["EditHumanDBQueryID"] = F(config.DbQueryId),
            ["EditItemNumber"] = F(config.ItemNumber),
            ["EditItemNumberEx"] = F(config.ItemNumberEx),
            ["EditWinLotteryCount"] = F(config.WinLotteryCount),
            ["EditNoWinLotteryCount"] = F(config.NoWinLotteryCount)
        };

        for (int i = 0; i < 6; i++)
            values[$"EditWinLotteryLevel{i + 1}"] = F(config.WinLotteryLevels[i]);
        for (int i = 0; i < 10; i++)
            values[$"EditGlobalVal{i + 1}"] = F(config.GlobalValues[i]);

        IReadOnlyList<KernelThreadSnapshot> threads = _host.ReadThreads();
        var rows = new List<IReadOnlyList<string>>(threads.Count + 1)
        {
            ThreadColumnNames
        };

        for (int i = 0; i < threads.Count; i++)
        {
            KernelThreadSnapshot thread = threads[i];
            int maxCpu = thread.MaxCpuUsage;
            if (thread.CpuUsage > maxCpu)
            {
                maxCpu = thread.CpuUsage;
                _host.SetThreadMaxCpuUsage(i, maxCpu);
            }

            rows.Add([
                F(i),
                thread.Description,
                F(thread.Handle),
                F(thread.ThreadId),
                string.Create(CultureInfo.InvariantCulture, $"{thread.RunTick}/{thread.MinRunTick}/{thread.MaxRunTick}"),
                string.Create(CultureInfo.InvariantCulture, $"{thread.CpuUsage}/{maxCpu}")
            ]);
        }

        return new KernelInfoDisplaySnapshot(values, rows, ThreadColumnNames, MemoryColumnNames,
            MemoryRowNames, [2, 3, 4]);
    }

    private static string F(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(uint value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// WinForms counterpart of the Delphi kernel-information dialog. It shows the
/// database, item, lottery, global-variable and worker-thread data on a 1s timer.
/// Memory-pool count rows remain blank as in the original timer handler.
/// </summary>
public sealed class ViewKernelInfoForm : Form
{
    private readonly ViewKernelInfoController _controller;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Func<IWin32Window?, DialogResult>? _showModalOverride;
    private readonly Dictionary<string, TextBox> _edits = new(StringComparer.Ordinal);
    private readonly DataGridView _threadGrid;
    private readonly DataGridView _memoryGrid;

    public ViewKernelInfoForm(IViewKernelInfoHost host)
        : this(host, null)
    {
    }

    internal ViewKernelInfoForm(
        IViewKernelInfoHost host,
        Func<IWin32Window?, DialogResult>? showModalOverride)
    {
        _controller = new ViewKernelInfoController(host);
        _showModalOverride = showModalOverride;
        Text = "内核数据查看";
        ClientSize = new Size(474, 226);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        var tabs = new TabControl { Location = new Point(8, 8), Size = new Size(457, 209) };
        Controls.Add(tabs);
        TabPage game = AddTab(tabs, "游戏数据", 0);
        TabPage lottery = AddTab(tabs, "彩票数据", 1);
        TabPage globals = AddTab(tabs, "全局变量", 2);
        TabPage threads = AddTab(tabs, "工作线程", 4);
        TabPage memory = AddTab(tabs, "内存池", 5);

        GroupBox dbGroup = AddGroup(game, "游戏数据库", 8, 4, 153, 121);
        AddField(dbGroup, "读取请求次数:", "EditLoadHumanDBCount", 8, 16, 88, 57);
        AddField(dbGroup, "读取失败次数:", "EditLoadHumanDBErrorCoun", 8, 40, 88, 57);
        AddField(dbGroup, "保存请求次数:", "EditSaveHumanDBCount", 8, 64, 88, 57);
        AddField(dbGroup, "请求标识数字:", "EditHumanDBQueryID", 8, 88, 88, 57);

        GroupBox itemGroup = AddGroup(game, "物品系列号", 168, 4, 177, 69);
        AddField(itemGroup, "怪物掉落物品:", "EditItemNumber", 8, 16, 88, 73);
        AddField(itemGroup, "命令制造物品:", "EditItemNumberEx", 8, 40, 88, 73);

        GroupBox winGroup = AddGroup(lottery, "中奖数量", 8, 4, 153, 77);
        AddField(winGroup, "中奖总数:", "EditWinLotteryCount", 8, 16, 88, 57);
        AddField(winGroup, "未中奖数:", "EditNoWinLotteryCount", 8, 40, 88, 57);
        GroupBox levelGroup = AddGroup(lottery, "中奖比例", 168, 4, 129, 165);
        for (int i = 0; i < 6; i++)
            AddField(levelGroup, $"{new[] { "一", "二", "三", "四", "五", "六" }[i]}等奖:", $"EditWinLotteryLevel{i + 1}", 8, 16 + i * 24, 56, 57);

        GroupBox globalGroup = AddGroup(globals, "全局变量状态", 8, 4, 425, 165);
        for (int i = 0; i < 10; i++)
        {
            int col = i < 6 ? 0 : 1;
            int row = i < 6 ? i : i - 6;
            int x = col == 0 ? 8 : 120;
            int editX = col == 0 ? 56 : 168;
            AddField(globalGroup, $"变量{new[] { "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" }[i]}:",
                $"EditGlobalVal{i + 1}", x, 16 + row * 24, editX, 57);
        }

        GroupBox threadGroup = AddGroup(threads, "线程状态", 8, 4, 425, 165);
        _threadGrid = CreateGrid(6, [30, 80, 51, 90, 64, 64]);
        _threadGrid.Location = new Point(8, 16);
        _threadGrid.Size = new Size(409, 137);
        threadGroup.Controls.Add(_threadGrid);

        GroupBox memoryGroup = AddGroup(memory, "内存池", 8, 4, 425, 165);
        _memoryGrid = CreateGrid(3, [126, 98, 86]);
        _memoryGrid.Location = new Point(8, 16);
        _memoryGrid.Size = new Size(409, 137);
        memoryGroup.Controls.Add(_memoryGrid);

        KernelInfoDisplaySnapshot initial = _controller.Initialize();
        SetGrid(_threadGrid, initial.ThreadRows);
        SetGridHeaders(_memoryGrid, initial.MemoryHeaders, initial.MemoryNames);

        _timer = new System.Windows.Forms.Timer { Interval = 1000, Enabled = false };
        _timer.Tick += (_, _) => RefreshDisplay();
    }

    /// <summary>Matches Delphi's straight-line timer/modal/timer Open sequence.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        return Wave9_021_ViewKernelOpenPolicy.Execute(
            enabled => _timer.Enabled = enabled,
            () => _showModalOverride is not null
                ? _showModalOverride(owner)
                : owner is null ? ShowDialog() : ShowDialog(owner));
    }

    internal bool TimerEnabled => _timer.Enabled;

    public void RefreshDisplay()
    {
        KernelInfoDisplaySnapshot display = _controller.Refresh();
        foreach ((string name, string value) in display.Values)
            if (_edits.TryGetValue(name, out TextBox? edit))
                edit.Text = value;

        SetGrid(_threadGrid, display.ThreadRows);
        foreach (int row in display.ClearedMemoryCountRows)
            if (row < _memoryGrid.RowCount)
                _memoryGrid.Rows[row].Cells[1].Value = string.Empty;
    }

    private static TabPage AddTab(TabControl tabs, string caption, int imageIndex)
    {
        var page = new TabPage(caption) { Tag = imageIndex };
        tabs.TabPages.Add(page);
        return page;
    }

    private static GroupBox AddGroup(Control parent, string caption, int x, int y, int width, int height)
    {
        var group = new GroupBox { Text = caption, Location = new Point(x, y), Size = new Size(width, height) };
        parent.Controls.Add(group);
        return group;
    }

    private void AddField(Control parent, string label, string name, int labelX, int y, int editX, int editWidth)
    {
        parent.Controls.Add(new Label
        {
            Text = label,
            Location = new Point(labelX, y + 3),
            AutoSize = false,
            Size = new Size(editX - labelX - 2, 16)
        });
        var edit = new TextBox
        {
            Name = name,
            ReadOnly = true,
            Location = new Point(editX, y),
            Size = new Size(editWidth, 20),
            TabStop = false
        };
        _edits.Add(name, edit);
        parent.Controls.Add(edit);
    }

    private static DataGridView CreateGrid(int columns, int[] widths)
    {
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            ColumnHeadersVisible = false,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ColumnCount = columns,
            RowCount = columns == 3 ? 5 : 1,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.False },
            RowTemplate = { Height = 18 },
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
            ScrollBars = ScrollBars.Both
        };
        for (int i = 0; i < widths.Length; i++)
            grid.Columns[i].Width = widths[i];
        return grid;
    }

    private static void SetGridHeaders(DataGridView grid, IReadOnlyList<string> headers, IReadOnlyList<string> names)
    {
        grid.Rows[0].Frozen = true;
        for (int column = 0; column < headers.Count && column < grid.ColumnCount; column++)
            grid.Rows[0].Cells[column].Value = headers[column];
        for (int row = 1; row < grid.RowCount && row <= names.Count; row++)
            grid.Rows[row].Cells[0].Value = names[row - 1];
    }

    private static void SetGrid(DataGridView grid, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        grid.RowCount = Math.Max(1, rows.Count);
        grid.Rows[0].Frozen = true;
        for (int row = 0; row < rows.Count; row++)
            for (int column = 0; column < rows[row].Count && column < grid.ColumnCount; column++)
                grid.Rows[row].Cells[column].Value = rows[row][column];
    }
}
