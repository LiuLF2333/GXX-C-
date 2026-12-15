using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Shared client settings corresponding to the original unit's interface globals.
/// Main's Config.ini loader should populate these values before opening the dialog.
/// The two lists are the same shared logical slots as Main.gStringLists[8] and [9].
/// </summary>
public static class ClientSettingGlobals
{
    public static bool gWindowBiMaximize { get; set; }
    public static bool gShowHealthNotice { get; set; } = true;
    public static bool gShow1024 { get; set; }
    public static bool gShowOpenDoor { get; set; } = true;
    public static bool gShowVersion { get; set; } = true;
    public static bool gShowLoadResProgress { get; set; }
    public static bool gShowProgressOnRun { get; set; } = true;
    public static bool gChangeSrceenBitCount { get; set; }
    public static int gMaxClientCount { get; set; } = 9;
    public static bool gWaitStart { get; set; } = true;
    public static bool gEnableCtrlZ { get; set; } = true;
    public static bool gPlayOldVerSound { get; set; }
    public static ushort gUpdateThreadCount { get; set; } = 6;
    public static ushort gUpdateQueueCount { get; set; } = 1;

    public static List<string> gGJUseItemsList { get; } = new();
    public static List<string> gBossList { get; } = new();
}

/// <summary>
/// WinForms port of Delphi TFrmClientSetting. It preserves the shared settings,
/// Config.ini keys, item/BOSS list sections, and the rule that Cancel discards edits.
/// </summary>
public sealed class TFrmClientSetting : Form
{
    private readonly string _configPath;

    public readonly GroupBox grp1 = new();
    public readonly GroupBox grp2 = new();
    public readonly GroupBox grpUpdateServer = new();
    public readonly GroupBox GroupBox1 = new();
    public readonly GroupBox GroupBox2 = new();
    public readonly CheckBox chkWaitStart = new();
    public readonly CheckBox chkEnableCtrlZ = new();
    public readonly CheckBox chkShow1024 = new();
    public readonly CheckBox chkShowVersion = new();
    public readonly CheckBox chkShowHealthNotice = new();
    public readonly CheckBox chkWindowBiMaximize = new();
    public readonly CheckBox chkChangeSrceenBitCount = new();
    public readonly CheckBox chkShowOpenDoor = new();
    public readonly CheckBox chkShowProgressOnRun = new();
    public readonly CheckBox chkShowLoadResProgress = new();
    public readonly CheckBox chkPlayOldVerSound = new();
    public readonly NumericUpDown seMaxClientCount = NewSpin(1, 30);
    public readonly NumericUpDown seUpdateThreadCount = NewSpin(1, 12);
    public readonly NumericUpDown seUpdateQueueCount = NewSpin(1, 2);
    public readonly TextBox mmoProtectItems = NewMemo();
    public readonly TextBox mmoBossList = NewMemo();
    public readonly Button btnOK = new();
    public readonly Button btn1 = new();

    public TFrmClientSetting(string? configPath = null)
    {
        _configPath = configPath ?? Path.Combine(AppContext.BaseDirectory, "Config.ini");
        Text = "客户端选项";
        ClientSize = new System.Drawing.Size(582, 337);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);

        ConfigureGroup(grp2, "显示选项", 10, 8, 251, 142);
        AddCheck(chkWindowBiMaximize, "窗口模式最大化", 12, 16, 180, grp2);
        AddCheck(chkShowHealthNotice, "显示健康提示", 12, 36, 120, grp2);
        AddCheck(chkShow1024, "显示 1024 资源", 143, 36, 100, grp2);
        AddCheck(chkShowOpenDoor, "显示开门动画", 12, 56, 120, grp2);
        AddCheck(chkShowVersion, "显示版本信息", 143, 56, 100, grp2);
        AddCheck(chkShowLoadResProgress, "加载前显示资源进度", 12, 76, 227, grp2);
        AddCheck(chkShowProgressOnRun, "启动时显示角色加载进度", 12, 96, 227, grp2);
        AddCheck(chkChangeSrceenBitCount, "登录时强制修改颜色为 16 位", 12, 116, 227, grp2);

        ConfigureGroup(grp1, "多开设置", 10, 154, 251, 99);
        grp1.Controls.Add(new Label { Text = "最大游戏客户端数量", Left = 14, Top = 16, Width = 108, Height = 17 });
        seMaxClientCount.SetBounds(118, 12, 49, 21);
        grp1.Controls.Add(seMaxClientCount);
        AddCheck(chkWaitStart, "小号开始按钮需等待加载", 14, 36, 228, grp1);
        AddCheck(chkEnableCtrlZ, "启用 Ctrl+Z 显示物品", 14, 56, 228, grp1);
        AddCheck(chkPlayOldVerSound, "播放版本提示音", 14, 76, 140, grp1);

        ConfigureGroup(GroupBox1, "自动保护使用物品", 271, 8, 145, 292);
        mmoProtectItems.SetBounds(8, 17, 129, 234);
        mmoProtectItems.ScrollBars = ScrollBars.Both;
        GroupBox1.Controls.Add(mmoProtectItems);
        GroupBox1.Controls.Add(new Label { Text = "每行一个物品名称", ForeColor = System.Drawing.Color.Red, Left = 8, Top = 272, Width = 128, Height = 16 });
        GroupBox1.Controls.Add(new Label { Text = "留空则使用默认设置", ForeColor = System.Drawing.Color.Red, Left = 8, Top = 254, Width = 128, Height = 16 });

        ConfigureGroup(GroupBox2, "自定义 BOSS", 423, 8, 150, 292);
        mmoBossList.SetBounds(8, 17, 132, 235);
        mmoBossList.ScrollBars = ScrollBars.Both;
        GroupBox2.Controls.Add(mmoBossList);
        GroupBox2.Controls.Add(new Label { Text = "每行一个 BOSS 名称", ForeColor = System.Drawing.Color.Red, Left = 8, Top = 272, Width = 132, Height = 16 });
        GroupBox2.Controls.Add(new Label { Text = "客户端未加载 BOSS 时", ForeColor = System.Drawing.Color.Red, Left = 8, Top = 254, Width = 132, Height = 16 });

        ConfigureGroup(grpUpdateServer, "微端更新设置", 10, 258, 251, 42);
        grpUpdateServer.Controls.Add(new Label { Text = "线程数", Left = 9, Top = 19, Width = 52, Height = 17 });
        seUpdateThreadCount.SetBounds(63, 15, 59, 21);
        grpUpdateServer.Controls.Add(seUpdateThreadCount);
        grpUpdateServer.Controls.Add(new Label { Text = "队列数", Left = 128, Top = 19, Width = 66, Height = 17 });
        seUpdateQueueCount.SetBounds(196, 15, 49, 21);
        grpUpdateServer.Controls.Add(seUpdateQueueCount);

        btnOK.Text = "确定";
        btnOK.SetBounds(412, 306, 75, 25);
        btnOK.Click += btnOKClick;
        btn1.Text = "取消";
        btn1.SetBounds(497, 306, 75, 25);
        btn1.DialogResult = DialogResult.Cancel;
        Controls.AddRange(new Control[] { grp1, grp2, GroupBox1, GroupBox2, grpUpdateServer, btnOK, btn1 });
        CancelButton = btn1;

        LoadClientSettings();
    }

    private static NumericUpDown NewSpin(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        DecimalPlaces = 0,
        ThousandsSeparator = false
    };

    private static TextBox NewMemo() => new() { Multiline = true, WordWrap = false };

    private static void ConfigureGroup(GroupBox group, string caption, int x, int y, int width, int height)
    {
        group.Text = caption;
        group.SetBounds(x, y, width, height);
        group.TabStop = false;
    }

    private static void AddCheck(CheckBox check, string caption, int x, int y, int width, Control parent)
    {
        check.Text = caption;
        check.SetBounds(x, y, width, 17);
        parent.Controls.Add(check);
    }

    private void LoadClientSettings()
    {
        chkWindowBiMaximize.Checked = ClientSettingGlobals.gWindowBiMaximize;
        chkShowHealthNotice.Checked = ClientSettingGlobals.gShowHealthNotice;
        chkShow1024.Checked = ClientSettingGlobals.gShow1024;
        chkShowOpenDoor.Checked = ClientSettingGlobals.gShowOpenDoor;
        chkShowVersion.Checked = ClientSettingGlobals.gShowVersion;
        chkShowLoadResProgress.Checked = ClientSettingGlobals.gShowLoadResProgress;
        chkShowProgressOnRun.Checked = ClientSettingGlobals.gShowProgressOnRun;
        chkChangeSrceenBitCount.Checked = ClientSettingGlobals.gChangeSrceenBitCount;
        chkWaitStart.Checked = ClientSettingGlobals.gWaitStart;
        chkEnableCtrlZ.Checked = ClientSettingGlobals.gEnableCtrlZ;
        chkPlayOldVerSound.Checked = ClientSettingGlobals.gPlayOldVerSound;
        seMaxClientCount.Value = Clamp(ClientSettingGlobals.gMaxClientCount, seMaxClientCount);
        seUpdateThreadCount.Value = Clamp(ClientSettingGlobals.gUpdateThreadCount, seUpdateThreadCount);
        seUpdateQueueCount.Value = Clamp(ClientSettingGlobals.gUpdateQueueCount, seUpdateQueueCount);
        mmoProtectItems.Text = LinesToText(ClientSettingGlobals.gGJUseItemsList);
        mmoBossList.Text = LinesToText(ClientSettingGlobals.gBossList);
    }

    private static decimal Clamp(decimal value, NumericUpDown control) => Math.Min(control.Maximum, Math.Max(control.Minimum, value));
    private static string LinesToText(IReadOnlyList<string> lines) => lines.Count == 0 ? string.Empty : string.Join("\r\n", lines) + "\r\n";

    private static List<string> TextToLines(string text)
    {
        string normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        string[] split = normalized.Split('\n');
        int count = split.Length;
        if (count > 0 && split[count - 1].Length == 0) count--;
        return split.AsSpan(0, count).ToArray().ToList();
    }

    public void btnOKClick(object? sender, EventArgs e)
    {
        ClientSettingGlobals.gWindowBiMaximize = chkWindowBiMaximize.Checked;
        ClientSettingGlobals.gShowHealthNotice = chkShowHealthNotice.Checked;
        ClientSettingGlobals.gShow1024 = chkShow1024.Checked;
        ClientSettingGlobals.gShowOpenDoor = chkShowOpenDoor.Checked;
        ClientSettingGlobals.gShowVersion = chkShowVersion.Checked;
        ClientSettingGlobals.gShowLoadResProgress = chkShowLoadResProgress.Checked;
        ClientSettingGlobals.gShowProgressOnRun = chkShowProgressOnRun.Checked;
        ClientSettingGlobals.gChangeSrceenBitCount = chkChangeSrceenBitCount.Checked;
        ClientSettingGlobals.gMaxClientCount = decimal.ToInt32(seMaxClientCount.Value);
        ClientSettingGlobals.gWaitStart = chkWaitStart.Checked;
        ClientSettingGlobals.gEnableCtrlZ = chkEnableCtrlZ.Checked;
        ClientSettingGlobals.gPlayOldVerSound = chkPlayOldVerSound.Checked;
        ClientSettingGlobals.gUpdateThreadCount = decimal.ToUInt16(seUpdateThreadCount.Value);
        ClientSettingGlobals.gUpdateQueueCount = decimal.ToUInt16(seUpdateQueueCount.Value);

        using var ini = new WindowsProfileIni(_configPath);
        ini.WriteBool("Setup", "WindowBiMaximize", ClientSettingGlobals.gWindowBiMaximize);
        ini.WriteBool("Setup", "ShowHealthNotice", ClientSettingGlobals.gShowHealthNotice);
        ini.WriteBool("Setup", "Show1024", ClientSettingGlobals.gShow1024);
        ini.WriteBool("Setup", "ShowOpenDoor", ClientSettingGlobals.gShowOpenDoor);
        ini.WriteBool("Setup", "ShowVersion", ClientSettingGlobals.gShowVersion);
        ini.WriteBool("Setup", "ShowLoadResProgress", ClientSettingGlobals.gShowLoadResProgress);
        ini.WriteBool("Setup", "ShowProgressOnRun", ClientSettingGlobals.gShowProgressOnRun);
        ini.WriteBool("Setup", "ChangeSrceenBitCount", ClientSettingGlobals.gChangeSrceenBitCount);
        ini.WriteInteger("Setup", "多开数量", ClientSettingGlobals.gMaxClientCount);
        ini.WriteBool("Setup", "WaitStart", ClientSettingGlobals.gWaitStart);
        ini.WriteBool("Setup", "EnableCtrlZ", ClientSettingGlobals.gEnableCtrlZ);
        ini.WriteBool("Setup", "PlayOldVerSound", ClientSettingGlobals.gPlayOldVerSound);
        ini.WriteInteger("Setup", "UpdateThreadCount", ClientSettingGlobals.gUpdateThreadCount);
        ini.WriteInteger("Setup", "UpdateQueueCount", ClientSettingGlobals.gUpdateQueueCount);

        SaveLines(ini, "GJUseItems", TextToLines(mmoProtectItems.Text));
        SaveLines(ini, "BossList", TextToLines(mmoBossList.Text));
        ReplaceLines(ClientSettingGlobals.gGJUseItemsList, mmoProtectItems.Text);
        ReplaceLines(ClientSettingGlobals.gBossList, mmoBossList.Text);
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void SaveLines(WindowsProfileIni ini, string section, IReadOnlyList<string> lines)
    {
        ini.WriteInteger(section, "Count", lines.Count);
        for (int i = 0; i < lines.Count; i++) ini.WriteString(section, "Item" + i, lines[i]);
    }

    private static void ReplaceLines(List<string> target, string text)
    {
        target.Clear();
        target.AddRange(TextToLines(text));
    }

    /// <summary>Equivalent to the original unit's exported Boolean modal entry point.</summary>
    public static bool ShowClientSettingDlg(IWin32Window? owner = null, string? configPath = null)
    {
        using var dialog = new TFrmClientSetting(configPath);
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    private sealed class WindowsProfileIni : IDisposable
    {
        private readonly string _path;
        public WindowsProfileIni(string path) => _path = path;

        public void WriteString(string section, string key, string value)
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Config.ini profile writes require Windows.");
            WritePrivateProfileString(section, key, value, _path);
        }
        public void WriteBool(string section, string key, bool value) => WriteString(section, key, value ? "1" : "0");
        public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public void Dispose() { }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "WritePrivateProfileStringW")]
        private static extern bool WritePrivateProfileString(string? appName, string? keyName, string? value, string fileName);
    }
}
