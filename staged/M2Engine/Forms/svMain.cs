using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Commands exposed by the Delphi server's main menu. The engine host performs the
/// corresponding operation using the migrated server services.
/// </summary>
public enum ServerMainCommand
{
    ReloadConfiguration,
    ReloadItems,
    ReloadMagic,
    ReloadMonsters,
    ReloadMonsterSay,
    ReloadDisableMake,
    ReloadQuestFunctions,
    ReloadQuests,
    ReloadQuestManagement,
    ReloadNpcs,
    ReloadMapEvents,
    ReloadMonsterItems,
    ReloadRobotNpcs,
    ReloadDummyLoginServers,
    ReloadStartPoints,
    ReloadBoxes,
    ReloadSellRoleInfo,
    ReloadIpRules,
    ReloadShopPriceLimits,
    ReloadDropRules,
    ReloadMonsterHpBars,
    ReloadMapMagicEvents,
    ReloadSellingCharacters,
    OpenGate,
    CloseGate,
    KickAllUsers,
    ViewSessions,
    ViewOnlineUsers,
    ViewLevelSettings,
    ViewList,
    ViewSecondaryList,
    ViewKernelInfo,
    ViewUserCurrency,
    ConfigureServer,
    ConfigureGeneral,
    ConfigureGame,
    ConfigureFunctions,
    ConfigureCommands,
    ConfigureMonsters,
    ConfigurePets,
    ConfigureHeroSkills,
    ConfigureCustomItems,
    ConfigureCustomSkills,
    ConfigureCustomNpcs,
    ConfigureDummyUsers,
    ConfigureClient,
    ConfigureItemFunctions,
    ConfigureAggressivity,
    ManageCastle,
    ManageOnlineMessages,
    ManagePlugins,
    ManageClientPlugins,
    ManageClientModules,
    ManageMyShop,
    ManageWarehouse,
    ManageMerchant,
    ManageNpcs,
    ManageMissions,
    ManageMonsterGeneration,
    OpenScriptEditor,
    OpenServerDirectory,
    ClearLog,
    ClearDenySayList,
    ClearGlobalIntegerVariables,
    ClearGlobalStringVariables,
    About,
    Exit
}

public sealed record ServerMainSnapshot(
    string ServerName,
    string EngineName,
    string Version,
    DateTime BuildTime,
    int OnlineUsers,
    int WaitingDataSaves,
    int MonsterCount,
    TimeSpan Uptime,
    bool GateIsOpen,
    IReadOnlyList<GateStatus> Gates);

public sealed record GateStatus(
    string Address,
    int QueuedMessages,
    long SentMessages,
    long PendingMessages,
    double AverageKilobytesPerSecond,
    int PeakUsers);

/// <summary>
/// Boundary to the Delphi-owned M2 engine state and services. Implementations should
/// preserve the initialization order from TfrmMain.StartTimerTimer and the disposal
/// order from TfrmMain.StopService. The C# UI never invents database, map, or combat
/// behavior when those services are not available.
/// </summary>
public interface IM2ServerMainHost : IDisposable
{
    ServerMainSnapshot Snapshot { get; }
    event Action<string, int, bool>? LogMessage;

    /// <summary>Initializes configuration, globals, managers, timers' backing services, and logging.</summary>
    void InitializeService();

    /// <summary>Runs the ordered startup sequence: database validation, game data load, engine setup, and worker start.</summary>
    bool StartGameServices();

    /// <summary>One Delphi RunTimerTimer tick, including engine/database work and the first gate-open transition.</summary>
    void RunEngineTick();

    /// <summary>Runs ProcessHeros and ProcessHumans when the engine is configured for the single-threaded mode.</summary>
    void ProcessSynchronousWorkers();

    /// <summary>Processes pending variable/global-value persistence, honoring the source's five-millisecond slice.</summary>
    void SaveVariables(bool flushAll);

    /// <summary>Performs timed deny-say and drop-limit maintenance from ShowTimerTimer.</summary>
    void RunMaintenanceTick();

    /// <summary>Polls online users and pending DB saves and returns true after shutdown is complete.</summary>
    bool IsShutdownComplete { get; }

    /// <summary>Starts graceful shutdown: close gate, reject logins, and begin disconnecting users.</summary>
    void BeginShutdown();

    /// <summary>Stops workers, persists state, closes DB/services, and releases engine-owned objects.</summary>
    void StopService();

    /// <summary>Closes the game gate and active gate connections.</summary>
    void CloseGate();

    /// <summary>Starts the game gate listener using the configured address and port.</summary>
    void OpenGate();

    /// <summary>Checks the server-table IP allowlist before a gate connection is registered.</summary>
    bool IsGateAddressAllowed(IPAddress address);

    /// <summary>Rejects only this unauthorized socket connection.</summary>
    void RejectGateConnection(string remoteAddress);

    /// <summary>Forwards a main-menu action to the associated migrated server feature.</summary>
    void Execute(ServerMainCommand command);

    /// <summary>Reloads configuration and refreshes ID-server, logging, gate-list, and client-file settings.</summary>
    void ReloadConfiguration();

    /// <summary>Clears the underlying server log buffers.</summary>
    void ClearServerLog();

    /// <summary>Formats and sends the embedded GameCenter window handle/state message.</summary>
    void SetEmbedded(bool embedded, nint parentHandle);

    /// <summary>Returns executable PE timestamp converted using the legacy UTC+8 adjustment.</summary>
    DateTime ReadBuildTimestamp();
}

/// <summary>
/// C# WinForms port of the active TfrmMain behavior. The Delphi unit is tightly coupled
/// to hundreds of engine globals and VCL data modules, so those operations are explicit
/// IM2ServerMainHost contracts; menu and timer behavior remain in this form.
/// </summary>
public sealed class TfrmMain : Form
{
    private readonly IM2ServerMainHost _host;
    private readonly System.Windows.Forms.Timer _showTimer = new() { Interval = 100 };
    private readonly System.Windows.Forms.Timer _startTimer = new() { Interval = 100 };
    private readonly System.Windows.Forms.Timer _runTimer = new() { Interval = 1 };
    private readonly System.Windows.Forms.Timer _saveVariableTimer = new() { Interval = 30_000 };
    private readonly System.Windows.Forms.Timer _closeTimer = new() { Interval = 100 };
    private readonly System.Windows.Forms.Timer _processTimer = new() { Interval = 100 };
    private readonly RichTextBox _log = new() { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.FromArgb(21, 21, 21), ForeColor = Color.Lime, DetectUrls = false };
    private readonly DataGridView _gateGrid = new() { Dock = DockStyle.Bottom, Height = 145, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _buildStatus = new();
    private readonly ToolStripStatusLabel _versionStatus = new();
    private readonly Label _summary = new() { Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft };
    private bool _serviceStarted;
    private bool _startReady;
    private bool _shuttingDown;
    private bool _embedded;
    private bool _suppressClosePrompt;
    private DateTime _lastMaintenanceDate = DateTime.MinValue;

    public TfrmMain(IM2ServerMainHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "M2 Server";
        Width = 1_000;
        Height = 700;
        MinimumSize = new Size(680, 420);
        StartPosition = FormStartPosition.CenterScreen;

        _status.Items.AddRange([_buildStatus, _versionStatus]);
        _gateGrid.Columns.Add("address", "网关地址");
        _gateGrid.Columns.Add("queued", "队列数据");
        _gateGrid.Columns.Add("sent", "发送数据");
        _gateGrid.Columns.Add("pending", "剩余数据");
        _gateGrid.Columns.Add("rate", "平均流量");
        _gateGrid.Columns.Add("peak", "最高人数");

        var panel = new Panel { Dock = DockStyle.Fill };
        panel.Controls.Add(_log);
        panel.Controls.Add(_gateGrid);
        panel.Controls.Add(_summary);
        Controls.Add(panel);
        Controls.Add(_status);
        MainMenuStrip = BuildMenu();
        Controls.Add(MainMenuStrip);

        _showTimer.Tick += (_, _) => ShowTimerTimer();
        _startTimer.Tick += (_, _) => StartTimerTimer();
        _runTimer.Tick += (_, _) => RunTimerTimer();
        _saveVariableTimer.Tick += (_, _) => SaveVariableTimerTimer();
        _closeTimer.Tick += (_, _) => CloseTimerTimer();
        _processTimer.Tick += (_, _) => ProcessTimerTimer();
        FormClosing += FormCloseQuery;
        Shown += FormShow;
        FormClosed += FormDestroy;
        _host.LogMessage += AddMemoLog;

        try
        {
            _host.InitializeService();
            _serviceStarted = true;
            _startTimer.Start();
            _showTimer.Start();
        }
        catch (Exception ex)
        {
            AddMemoLog("服务器初始化异常！" + ex.Message, 2, true);
        }
    }

    public bool IsEmbeddedGameCenter => _embedded;

    /// <summary>Receives the original WM_SET_PARENT_WINDOW intent from GameCenter integrations.</summary>
    public void SetParentWindow(bool embedded, nint parentHandle)
    {
        _embedded = embedded;
        _host.SetEmbedded(embedded, parentHandle);
        if (embedded)
        {
            if (parentHandle != 0)
                NativeSetParent(Handle, parentHandle);
            ShowInTaskbar = false;
        }
        else
        {
            NativeSetParent(Handle, 0);
            ShowInTaskbar = true;
        }
    }

    /// <summary>Checks the server-table allowlist before admitting a gate connection.</summary>
    public bool GateSocketClientConnect(string remoteAddress)
    {
        if (!IPAddress.TryParse(remoteAddress, out var address) || !_host.IsGateAddressAllowed(address))
        {
            AddMemoLog("拒绝未授权IP连接服务器：" + remoteAddress + "；【授权IP文件：!servertable.txt】", 2, true);
            _host.RejectGateConnection(remoteAddress);
            return false;
        }
        return true;
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        AddMenu(menu, "控制", ("重新加载配置", ServerMainCommand.ReloadConfiguration), ("重新加载物品库", ServerMainCommand.ReloadItems), ("重新加载技能库", ServerMainCommand.ReloadMagic), ("重新加载怪物库", ServerMainCommand.ReloadMonsters), ("重新加载怪物说话", ServerMainCommand.ReloadMonsterSay), ("重新加载禁止制造", ServerMainCommand.ReloadDisableMake), ("重新加载QFunction", ServerMainCommand.ReloadQuestFunctions), ("重新加载QMission", ServerMainCommand.ReloadQuests), ("重新加载QMange", ServerMainCommand.ReloadQuestManagement), ("重新加载NPC", ServerMainCommand.ReloadNpcs), ("重新加载地图事件", ServerMainCommand.ReloadMapEvents), ("重新加载怪物物品", ServerMainCommand.ReloadMonsterItems), ("重新加载机器人NPC", ServerMainCommand.ReloadRobotNpcs), ("重新加载假人登录服", ServerMainCommand.ReloadDummyLoginServers), ("重新加载回城点", ServerMainCommand.ReloadStartPoints), ("重新加载宝箱", ServerMainCommand.ReloadBoxes), ("重新加载出售角色信息", ServerMainCommand.ReloadSellRoleInfo), ("重新加载IP规则", ServerMainCommand.ReloadIpRules), ("重新加载摆摊售价限制", ServerMainCommand.ReloadShopPriceLimits), ("重新加载掉落规则", ServerMainCommand.ReloadDropRules), ("重新加载怪物大血条", ServerMainCommand.ReloadMonsterHpBars), ("打开网关", ServerMainCommand.OpenGate), ("关闭网关", ServerMainCommand.CloseGate), ("踢出全部玩家", ServerMainCommand.KickAllUsers), ("清空日志", ServerMainCommand.ClearLog), ("退出", ServerMainCommand.Exit));
        AddMenu(menu, "查看", ("在线会话", ServerMainCommand.ViewSessions), ("在线玩家", ServerMainCommand.ViewOnlineUsers), ("等级配置", ServerMainCommand.ViewLevelSettings), ("列表信息一", ServerMainCommand.ViewList), ("列表信息二", ServerMainCommand.ViewSecondaryList), ("内核信息", ServerMainCommand.ViewKernelInfo), ("玩家货币", ServerMainCommand.ViewUserCurrency));
        AddMenu(menu, "选项", ("服务器配置", ServerMainCommand.ConfigureServer), ("常规设置", ServerMainCommand.ConfigureGeneral), ("游戏设置", ServerMainCommand.ConfigureGame), ("功能设置", ServerMainCommand.ConfigureFunctions), ("命令设置", ServerMainCommand.ConfigureCommands), ("怪物设置", ServerMainCommand.ConfigureMonsters), ("宠物设置", ServerMainCommand.ConfigurePets), ("英雄技能", ServerMainCommand.ConfigureHeroSkills), ("物品功能", ServerMainCommand.ConfigureItemFunctions), ("自定义物品", ServerMainCommand.ConfigureCustomItems), ("自定义技能", ServerMainCommand.ConfigureCustomSkills), ("自定义NPC", ServerMainCommand.ConfigureCustomNpcs), ("假人设置", ServerMainCommand.ConfigureDummyUsers), ("客户端配置", ServerMainCommand.ConfigureClient), ("攻击性设置", ServerMainCommand.ConfigureAggressivity));
        AddMenu(menu, "管理", ("城堡", ServerMainCommand.ManageCastle), ("在线消息", ServerMainCommand.ManageOnlineMessages), ("插件", ServerMainCommand.ManagePlugins), ("客户端插件", ServerMainCommand.ManageClientPlugins), ("客户端模块", ServerMainCommand.ManageClientModules), ("我的商铺", ServerMainCommand.ManageMyShop), ("仓库", ServerMainCommand.ManageWarehouse), ("清除拒绝说话列表", ServerMainCommand.ClearDenySayList), ("清除全局数值", ServerMainCommand.ClearGlobalIntegerVariables), ("清除全局字符串", ServerMainCommand.ClearGlobalStringVariables));
        AddMenu(menu, "工具", ("商人配置", ServerMainCommand.ManageMerchant), ("NPC配置", ServerMainCommand.ManageNpcs), ("任务商人", ServerMainCommand.ManageMissions), ("怪物刷新", ServerMainCommand.ManageMonsterGeneration), ("脚本编辑器", ServerMainCommand.OpenScriptEditor), ("打开服务器目录", ServerMainCommand.OpenServerDirectory));
        AddMenu(menu, "帮助", ("关于", ServerMainCommand.About));
        return menu;
    }

    private void AddMenu(MenuStrip menu, string title, params (string Label, ServerMainCommand Command)[] commands)
    {
        var root = new ToolStripMenuItem(title);
        foreach (var (label, command) in commands)
        {
            var item = new ToolStripMenuItem(label) { Tag = command };
            item.Click += (_, _) => Dispatch(command);
            root.DropDownItems.Add(item);
        }
        menu.Items.Add(root);
    }

    private void Dispatch(ServerMainCommand command)
    {
        if (command == ServerMainCommand.Exit)
        {
            Close();
            return;
        }
        if (command == ServerMainCommand.ReloadConfiguration)
        {
            ReloadConfig();
            return;
        }
        if (command == ServerMainCommand.ClearLog)
        {
            _log.Clear();
            _host.ClearServerLog();
            return;
        }
        if (command == ServerMainCommand.OpenGate)
        {
            _host.OpenGate();
            UpdateGateMenuState();
            return;
        }
        if (command == ServerMainCommand.CloseGate)
        {
            _host.CloseGate();
            UpdateGateMenuState();
            return;
        }

        try
        {
            _host.Execute(command);
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] " + command + ": " + ex.Message, 2, true);
        }
    }

    private void FormShow(object? sender, EventArgs e)
    {
        var snapshot = _host.Snapshot;
        var buildTime = _host.ReadBuildTimestamp();
        _buildStatus.Text = "BuildTime：" + buildTime.ToString("yyyy/MM/dd HH:mm:ss");
        _versionStatus.Text = "ver：" + snapshot.Version;
        Text = $"{snapshot.EngineName} - [{snapshot.ServerName}]";
        if (_embedded)
            ShowInTaskbar = false;
        RefreshSnapshot();
    }

    private void StartTimerTimer()
    {
        _startTimer.Stop();
        AddMemoLog("正在启动游戏主程序...", 0, true);
        try
        {
            _startReady = _host.StartGameServices();
            if (!_startReady)
            {
                AddMemoLog("游戏主程序启动失败，请检查上方日志。", 2, true);
                return;
            }
            AddMemoLog("游戏主程序启动成功。", 0, true);
            _runTimer.Start();
            _saveVariableTimer.Start();
            _processTimer.Start();
        }
        catch (Exception ex)
        {
            AddMemoLog("服务器启动异常！" + ex.Message, 2, true);
        }
    }

    private void RunTimerTimer()
    {
        if (!_startReady || _shuttingDown)
            return;
        try
        {
            _host.RunEngineTick();
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] Engine tick: " + ex.Message, 2, true);
        }
    }

    private void ProcessTimerTimer()
    {
        if (!_startReady || _shuttingDown)
            return;
        try
        {
            _host.ProcessSynchronousWorkers();
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] Process timer: " + ex.Message, 2, true);
        }
    }

    private void SaveVariableTimerTimer()
    {
        try
        {
            _host.SaveVariables(_shuttingDown);
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] TfrmMain.SaveItemNumber: " + ex.Message, 2, true);
        }
    }

    private void ShowTimerTimer()
    {
        if (_showTimer.Interval != 2_000)
            _showTimer.Interval = 2_000;
        try
        {
            _host.RunMaintenanceTick();
            var currentDate = DateTime.Today;
            if (_lastMaintenanceDate != currentDate)
                _lastMaintenanceDate = currentDate;
            RefreshSnapshot();
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] ShowTimerTimer: " + ex.Message, 2, true);
        }
    }

    private void CloseTimerTimer()
    {
        var snapshot = _host.Snapshot;
        Text = $"{snapshot.EngineName} - 人物 {snapshot.OnlineUsers} / 数据 {snapshot.WaitingDataSaves} [正在关闭服务器]";
        if (!_host.IsShutdownComplete)
        {
            RefreshSnapshot();
            return;
        }

        _closeTimer.Stop();
        try
        {
            _host.SaveVariables(flushAll: true);
            _host.StopService();
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] StopService: " + ex.Message, 2, true);
        }
        _serviceStarted = false;
        _suppressClosePrompt = true;
        Close();
    }

    private void FormCloseQuery(object? sender, FormClosingEventArgs e)
    {
        if (_suppressClosePrompt || !_serviceStarted)
            return;
        if (_shuttingDown)
        {
            _startReady = false;
            return;
        }

        e.Cancel = true;
        if (MessageBox.Show(this, "是否确认关闭游戏服务器？", "确认信息", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _shuttingDown = true;
        _runTimer.Stop();
        _processTimer.Stop();
        try
        {
            _host.CloseGate();
            _host.BeginShutdown();
            _closeTimer.Start();
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] BeginShutdown: " + ex.Message, 2, true);
        }
    }

    private void ReloadConfig()
    {
        try
        {
            _host.ReloadConfiguration();
            AddMemoLog("服务器配置重新加载完成。", 0, true);
        }
        catch (Exception ex)
        {
            AddMemoLog("[Exception] ReloadConfig: " + ex.Message, 2, true);
        }
    }

    private void RefreshSnapshot()
    {
        if (IsDisposed)
            return;
        var snapshot = _host.Snapshot;
        _summary.Text = $"在线：{snapshot.OnlineUsers}    怪物：{snapshot.MonsterCount}    运行：{snapshot.Uptime:c}";
        var rows = snapshot.Gates.Take(_gateGrid.RowCount).ToArray();
        _gateGrid.Rows.Clear();
        foreach (var gate in rows)
            _gateGrid.Rows.Add(gate.Address, gate.QueuedMessages, gate.SentMessages, gate.PendingMessages, gate.AverageKilobytesPerSecond.ToString("F2"), gate.PeakUsers);
        UpdateGateMenuState();
    }

    private void UpdateGateMenuState()
    {
        if (MainMenuStrip?.Items.Count == 0)
            return;
        var open = _host.Snapshot.GateIsOpen;
        if (MainMenuStrip!.Items[0] is not ToolStripMenuItem controlMenu)
            return;
        foreach (ToolStripItem item in controlMenu.DropDownItems)
        {
            if (item.Tag is ServerMainCommand.OpenGate)
                item.Enabled = !open;
            else if (item.Tag is ServerMainCommand.CloseGate)
                item.Enabled = open;
        }
    }

    private void AddMemoLog(string message, int style, bool addTime)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(() => AddMemoLog(message, style, addTime))); } catch (InvalidOperationException) { }
            return;
        }
        var foreground = (style & 3) switch { 0 => Color.Lime, 1 => Color.Yellow, 2 => Color.Red, _ => Color.Lime };
        var background = (style & 3) switch { 0 => Color.FromArgb(21, 21, 21), 1 or 2 => Color.Blue, _ => Color.FromArgb(21, 21, 21) };
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.SelectionColor = foreground;
        _log.SelectionBackColor = background;
        _log.AppendText((addTime ? " > " + DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss") : string.Empty) + message + Environment.NewLine);
        _log.SelectionColor = _log.ForeColor;
        _log.SelectionBackColor = _log.BackColor;
        _log.ScrollToCaret();
    }

    private void FormDestroy(object? sender, FormClosedEventArgs e)
    {
        _host.LogMessage -= AddMemoLog;
        foreach (var timer in new[] { _showTimer, _startTimer, _runTimer, _saveVariableTimer, _closeTimer, _processTimer })
            timer.Dispose();
        if (_serviceStarted && !_shuttingDown)
        {
            try
            {
                _host.SaveVariables(flushAll: true);
                _host.StopService();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }
        _host.Dispose();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetParent")]
    private static extern nint NativeSetParent(nint child, nint parent);
}
