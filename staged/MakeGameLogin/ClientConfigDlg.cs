using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Shared client-config values corresponding to the Delphi interface globals.
/// Main's startup loader and SaveAllConfig must bind to this same instance when
/// the application ports are integrated.
/// </summary>
public sealed class ClientConfigDlgState
{
    public bool[] gClientConfig { get; } = new bool[96];
    public bool[] gClientConfigEx { get; } = new bool[1];
    public int[] gHumManuallyCustomHits { get; } = new int[5];

    public static ClientConfigDlgState Shared { get; } = new();
}

public interface IClientConfigDlgHost
{
    /// <summary>The original dialog writes Config.ini next to Application.ExeName.</summary>
    string ConfigFilePath { get; }
    void ConfigurationSaved(ClientConfigDlgState state);
}

/// <summary>
/// WinForms port of TFrmClientConfigDlg. The 96 check items and single extension
/// check item use the captions from ClientConfigDlg.dfm. ItemCheck updates only
/// the changed byte-equivalent state, matching the three-argument Raize event.
/// </summary>
public sealed class ClientConfigDlg : Form
{
    private static readonly string[] ConfigCaptions =
    [
        "显示血条", "数字显血", "职业等级", "经验过滤", "顶部信息", "显示人名", "隐藏封号",
        "数字飘血", "自动捡取", "攻击不卡", "武器简装", "稳如泰山", "免负重", "魔法锁定",
        "全部拾取", "自动放药", "自动关组", "持久警告", "免Shift键", "Shift开关", "隐藏尸体",
        "隐藏翅膀效果", "隐藏武器效果", "显示地图标识", "人物高亮显血", "自动隐身", "自动断空斩",
        "自动开盾", "接近开盾", "刀刀刺杀", "隔位刺杀", "走位刺杀", "智能半月", "自动烈火",
        "逐日剑法", "双龙斩", "龙影剑法", "背景音乐", "重复音乐", "显示怪名", "内功黄条",
        "防止石化", "手动冰咆哮", "手动爆裂火焰", "疾光电影锁定目标", "手动流星火雨", "红绿毒互换",
        "免助跑", "自动开天斩", "英雄持续开盾", "副英雄持续开盾", "主将英雄药品", "副将英雄药品",
        "屏幕震动", "NPC名字", "NPC血条", "隐藏称号", "自动凝聚技能", "禁止拉动聊天框", "装备对比",
        "音量", "持续挖取", "禁止交易", "微端状态显示", "怪物简装", "外显时装", "手动十步一杀",
        "衣服简装", "隐藏特效", "自动合击", "合击不打怪", "背包对比", "手动控制地狱火", "血量单位",
        "显示目标光圈", "左侧显示组队信息", "宝宝简装", "自定义技能1", "自定义技能2", "自定义技能3",
        "自定义技能4", "自定义技能5", "自定义技能6", "自定义技能7", "自定义技能8", "手动技能预留1",
        "手动技能预留2", "手动技能预留3", "手动技能预留4", "手动技能预留5", "极品特效", "自动连击",
        "隐藏顶戴花翎", "隐藏怪物顶戴", "火墙淡化", "自动绕行"
    ];

    private readonly ClientConfigDlgState _state;
    private readonly IClientConfigDlgHost? _host;
    private readonly CheckedListBox _configItems = new();
    private readonly CheckedListBox _configExItems = new();
    private readonly NumericUpDown[] _manualHits = new NumericUpDown[5];
    private readonly Button _okButton = new();
    private bool _loading;

    public ClientConfigDlg(ClientConfigDlgState? state = null, IClientConfigDlgHost? host = null)
    {
        _state = state ?? ClientConfigDlgState.Shared;
        _host = host;
        InitializeComponent();
        LoadStateIntoControls();
    }

    public static bool ShowClientConfigDlg(IClientConfigDlgHost? host = null)
    {
        using var dialog = new ClientConfigDlg(ClientConfigDlgState.Shared, host);
        return dialog.ShowDialog() == DialogResult.OK;
    }

    public void LoadStateIntoControls()
    {
        _loading = true;
        try
        {
            for (int i = 0; i < Math.Min(_state.gClientConfig.Length, _configItems.Items.Count); i++)
                _configItems.SetItemChecked(i, _state.gClientConfig[i]);
            for (int i = 0; i < Math.Min(_state.gClientConfigEx.Length, _configExItems.Items.Count); i++)
                _configExItems.SetItemChecked(i, _state.gClientConfigEx[i]);
            for (int i = 0; i < _manualHits.Length; i++)
                _manualHits[i].Value = Math.Clamp(_state.gHumManuallyCustomHits[i],
                    (int)_manualHits[i].Minimum, (int)_manualHits[i].Maximum);
        }
        finally { _loading = false; }
    }

    private void InitializeComponent()
    {
        Text = "内挂相关设置";
        ClientSize = new Size(730, 419);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var mainGroup = new GroupBox
        {
            Text = "内挂默认状态  (登录器第一次启动时内挂的各个选项默认是开启或关闭)",
            Bounds = new Rectangle(8, 7, 713, 319)
        };
        _configItems.CheckOnClick = true;
        _configItems.MultiColumn = true;
        _configItems.ColumnWidth = 99;
        _configItems.IntegralHeight = false;
        _configItems.BorderStyle = BorderStyle.None;
        _configItems.Bounds = new Rectangle(8, 22, 695, 288);
        _configItems.Items.AddRange(ConfigCaptions);
        _configItems.ItemCheck += ConfigItemCheck;
        mainGroup.Controls.Add(_configItems);
        Controls.Add(mainGroup);

        var hitsGroup = new GroupBox
        {
            Text = "手动技能预留对应技能ID",
            Bounds = new Rectangle(8, 332, 590, 48)
        };
        string[] hitLabels = ["预留1：", "预留2：", "预留3：", "预留4：", "预留5："];
        int[] labelX = [10, 127, 244, 361, 478];
        int[] spinX = [48, 165, 282, 399, 516];
        for (int i = 0; i < 5; i++)
        {
            hitsGroup.Controls.Add(new Label { Text = hitLabels[i], AutoSize = false, Bounds = new Rectangle(labelX[i], 24, 42, 13) });
            var spin = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 65536,
                Bounds = new Rectangle(spinX[i], 18, 68, 22),
                TextAlign = HorizontalAlignment.Right
            };
            int index = i;
            spin.ValueChanged += (_, _) =>
            {
                if (!_loading) _state.gHumManuallyCustomHits[index] = (int)spin.Value;
            };
            _manualHits[i] = spin;
            hitsGroup.Controls.Add(spin);
        }
        Controls.Add(hitsGroup);

        var exGroup = new GroupBox
        {
            Text = "内挂默认状态扩展",
            Bounds = new Rectangle(605, 332, 116, 48)
        };
        _configExItems.CheckOnClick = true;
        _configExItems.BorderStyle = BorderStyle.None;
        _configExItems.Bounds = new Rectangle(5, 19, 106, 24);
        _configExItems.Items.Add("自动修复宠物");
        _configExItems.ItemCheck += ExItemCheck;
        exGroup.Controls.Add(_configExItems);
        Controls.Add(exGroup);

        _okButton.Text = "确定(&O)";
        _okButton.Bounds = new Rectangle(646, 387, 75, 25);
        _okButton.Click += OkButtonClick;
        Controls.Add(_okButton);
    }

    private void ConfigItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (!_loading && e.Index >= 0 && e.Index < _state.gClientConfig.Length)
            _state.gClientConfig[e.Index] = e.NewValue == CheckState.Checked;
    }

    private void ExItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (!_loading && e.Index >= 0 && e.Index < _state.gClientConfigEx.Length)
            _state.gClientConfigEx[e.Index] = e.NewValue == CheckState.Checked;
    }

    private void OkButtonClick(object? sender, EventArgs e)
    {
        SaveConfig();
        DialogResult = DialogResult.OK;
        Close();
    }

    public void SaveConfig()
    {
        string path = _host?.ConfigFilePath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "Config.ini");
        string? directory = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        for (int i = 0; i < 96; i++)
            WritePrivateProfileString("Setup", "Checked" + i, _state.gClientConfig[i] ? "True" : "False", path);
        WritePrivateProfileString("Setup", "CheckedEx0", _state.gClientConfigEx[0] ? "True" : "False", path);
        for (int i = 0; i < 5; i++)
            WritePrivateProfileString("Setup", "HumManuallyCustomHits" + i,
                _state.gHumManuallyCustomHits[i].ToString(System.Globalization.CultureInfo.InvariantCulture), path);
        _host?.ConfigurationSaved(_state);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileString(string? section, string? key, string? value, string filePath);
}
