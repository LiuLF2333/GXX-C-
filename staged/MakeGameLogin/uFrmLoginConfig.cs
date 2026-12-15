using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Shared values that correspond to the Delphi unit's interface globals. The
/// legacy Main unit must bind its configuration loader/saver to this same
/// state when the ports are integrated.
/// </summary>
public static class LoginConfigGlobals
{
    public static bool gOnlyUpdateLogin;
    public static ushort gScreenWidth;
    public static ushort gScreenHeight;
    public static int gBitCount;
    public static bool gWindowMode;
    public static bool gHardware;
    public static bool gVSync;
    public static bool gGameLoginMinimize;
    public static bool gReadLocalSvrList;
    public static bool gLoginCloseAllGame;
    public static int gMinPelsWidth;
    public static int gMaxPelsWidth;
    public static int gMinPelsHeight;
    public static int gMaxPelsHeight;
    public static bool gDisableUpdateGameLogin;
    public static bool gInstallProtectDrv;
    public static string gClientDirName = string.Empty;
    public static string gCheckServerListKey = string.Empty;
    public static string gIniSectionSetup = string.Empty;
    public static string gIniSectionServer = string.Empty;
    public static string gIniSectionUpgrade = string.Empty;

    // These are the same logical slots as Main.gStringLists[6] and [7].
    public static List<string> gDirectoryList { get; } = new();
    public static List<string> gFileNameList { get; } = new();

    // Main.FormCloseQuery observes this flag in the original application.
    public static bool gResourcesChanged;
}

/// <summary>WinForms port of Delphi TFrmLoginConfig.</summary>
public sealed class TFrmLoginConfig : Form
{
    public readonly TabControl PageControl1 = new();
    public readonly TabPage TabSheet1 = new();
    public readonly TabPage TabSheet2 = new();
    public readonly ComboBox cbbBitCount = new();
    public readonly CheckBox chkWindowMode = new();
    public readonly CheckBox chkVSync = new();
    public readonly CheckBox chkHardware = new();
    public readonly CheckBox chkReadLocalSvrList = new();
    public readonly CheckBox chkMinimize = new();
    public readonly CheckBox chkInstallProtectDrv = new();
    public readonly CheckBox chkOnlyUpdateLogin = new();
    public readonly CheckBox chkDisableUpdateGameLogin = new();
    public readonly CheckBox chkLoginCloseAllGame = new();
    // Delphi's TSpinEdit treats MinValue = MaxValue = 0 as "no range limit".
    // Preserve the full signed Int32 input/value range for these four controls.
    public readonly NumericUpDown seMinPelsHeight = NewSpin(int.MinValue, int.MaxValue);
    public readonly NumericUpDown seMinPelsWidth = NewSpin(int.MinValue, int.MaxValue);
    public readonly NumericUpDown seMaxPelsWidth = NewSpin(int.MinValue, int.MaxValue);
    public readonly NumericUpDown seMaxPelsHeight = NewSpin(int.MinValue, int.MaxValue);
    public readonly NumericUpDown seScreenWidth = NewSpin(800, 4000);
    public readonly NumericUpDown seScreenHeight = NewSpin(600, 4000);
    public readonly ListBox ListBoxDirectory = new();
    public readonly ListBox ListBoxFileName = new();
    public readonly Button ButtonOK = new();
    public readonly Button ButtonAddDirectory = new();
    public readonly Button ButtonDelDirectory = new();
    public readonly Button ButtonDelFileName = new();
    public readonly Button ButtonAddFileName = new();
    public readonly TextBox edtCheckServerListKey = new();
    public readonly TextBox edtClientDirName = new();
    public readonly TextBox edtIniSectionSetup = new();
    public readonly TextBox edtIniSectionServer = new();
    public readonly TextBox edtIniSectionUpgrade = new();

    public TFrmLoginConfig()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Mirrors the exported Delphi function. The caller can distinguish OK
    /// from Cancel; disposal is guaranteed even if initialization throws.
    /// </summary>
    public static bool ShowLoginConfigDlg(IWin32Window? owner = null)
    {
        using var dialog = new TFrmLoginConfig();
        dialog.InitLoginConfigDlg();
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        Text = "登录器设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new System.Drawing.Size(375, 391);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        PageControl1.SetBounds(10, 8, 355, 344);
        PageControl1.TabPages.AddRange(new[] { TabSheet1, TabSheet2 });
        TabSheet1.Text = "基本设置";
        TabSheet2.Text = "客户端资源设置";
        Controls.Add(PageControl1);
        BuildGraphicsPage();
        BuildResourcesPage();

        ButtonOK.Text = "确定(&O)";
        ButtonOK.SetBounds(225, 358, 67, 25);
        ButtonOK.Click += ButtonOKClick;
        Controls.Add(ButtonOK);

        var cancel = new Button { Text = "取消(&C)", DialogResult = DialogResult.Cancel };
        cancel.SetBounds(299, 358, 66, 25);
        Controls.Add(cancel);
        AcceptButton = ButtonOK;
        CancelButton = cancel;

        chkInstallProtectDrv.Text = "安装安全卫士保护进程";
        chkInstallProtectDrv.Checked = true;
        chkInstallProtectDrv.Visible = false;
        chkInstallProtectDrv.SetBounds(14, 362, 161, 17);
        Controls.Add(chkInstallProtectDrv);
        ResumeLayout(false);
    }

    private void BuildGraphicsPage()
    {
        var graphics = Group("分辨率", 7, 2, 334, 108);
        AddLabel(graphics, "默认分辨率：", 11, 18, 72, 18);
        AddLabel(graphics, "×", 145, 18, 12, 18);
        AddLabel(graphics, "色彩：", 232, 18, 36, 18);
        cbbBitCount.DropDownStyle = ComboBoxStyle.DropDownList;
        cbbBitCount.Items.AddRange(new object[] { "32位色", "16位色" });
        cbbBitCount.SelectedIndex = 1;
        cbbBitCount.SetBounds(264, 14, 59, 21);
        graphics.Controls.Add(cbbBitCount);

        SetCheck(chkWindowMode, "窗口模式", true, graphics, 11, 40, 78, 18);
        SetCheck(chkHardware, "硬件加速", true, graphics, 95, 40, 82, 18);
        SetCheck(chkVSync, "垂直同步(有效)", false, graphics, 184, 40, 135, 18);
        SetCheck(chkReadLocalSvrList, "读取本地列表", false, graphics, 11, 61, 153, 18);
        chkReadLocalSvrList.SetToolTip("选择后，登录失败时尝试使用本地保存的服务器列表");
        SetCheck(chkMinimize, "登录后最小化登录器", true, graphics, 184, 61, 140, 18);
        chkMinimize.SetToolTip("选择后，登录游戏时登录器会最小化或恢复");
        SetSpin(seScreenWidth, 800, graphics, 80, 14, 64);
        SetSpin(seScreenHeight, 600, graphics, 160, 14, 64);
        SetCheck(chkLoginCloseAllGame, "关闭登录器时关闭所有游戏", false, graphics, 11, 83, 210, 18);
        TabSheet1.Controls.Add(graphics);

        var ranges = Group("限定分辨率", 7, 114, 334, 66);
        AddLabel(ranges, "宽度范围：", 11, 19, 60, 18);
        AddLabel(ranges, "高度范围：", 11, 42, 60, 18);
        AddRule(ranges, 153, 25, 78);
        AddRule(ranges, 153, 47, 78);
        SetSpin(seMinPelsWidth, 800, ranges, 67, 15, 80);
        SetSpin(seMaxPelsWidth, 1920, ranges, 244, 15, 80);
        SetSpin(seMinPelsHeight, 600, ranges, 67, 38, 80);
        SetSpin(seMaxPelsHeight, 1080, ranges, 244, 38, 80);
        TabSheet1.Controls.Add(ranges);

        var server = Group("服务器列表设置", 7, 183, 334, 60);
        AddLabel(server, "服务器列表密钥：", 11, 17, 132, 18);
        var caseLabel = AddLabel(server, "区分大小写", 262, 17, 65, 18);
        caseLabel.ForeColor = System.Drawing.Color.Blue;
        caseLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Bold);
        edtCheckServerListKey.SetBounds(144, 13, 115, 20);
        server.Controls.Add(edtCheckServerListKey);
        SetCheck(chkDisableUpdateGameLogin, "禁用登录器自动更新", false, server, 11, 36, 180, 18);
        TabSheet1.Controls.Add(server);

        var sections = Group("自定义配置文件分区（需与客户端配置一致）", 7, 247, 334, 67);
        AddLabel(sections, "Setup:", 23, 20, 36, 18);
        AddLabel(sections, "Server:", 179, 19, 42, 18);
        AddLabel(sections, "Upgrade:", 11, 44, 48, 18);
        edtIniSectionSetup.SetBounds(60, 16, 106, 20);
        edtIniSectionServer.SetBounds(221, 16, 106, 20);
        edtIniSectionUpgrade.SetBounds(60, 40, 106, 20);
        sections.Controls.AddRange(new Control[] { edtIniSectionSetup, edtIniSectionServer, edtIniSectionUpgrade });
        TabSheet1.Controls.Add(sections);
    }

    private void BuildResourcesPage()
    {
        var directories = Group("检测目录", 8, 1, 160, 266);
        ListBoxDirectory.SetBounds(8, 16, 144, 217);
        ListBoxDirectory.Click += ListBoxDirectoryClick;
        ListBoxDirectory.SelectedIndexChanged += ListBoxDirectoryClick;
        directories.Controls.Add(ListBoxDirectory);
        ButtonAddDirectory.Text = "添加";
        ButtonAddDirectory.SetBounds(48, 238, 49, 20);
        ButtonAddDirectory.Click += ButtonAddDirectoryClick;
        ButtonDelDirectory.Text = "删除";
        ButtonDelDirectory.Enabled = false;
        ButtonDelDirectory.SetBounds(104, 238, 49, 20);
        ButtonDelDirectory.Click += ButtonDelDirectoryClick;
        directories.Controls.AddRange(new Control[] { ButtonAddDirectory, ButtonDelDirectory });
        TabSheet2.Controls.Add(directories);

        var files = Group("检测文件", 180, 1, 160, 266);
        ListBoxFileName.SetBounds(8, 16, 144, 217);
        ListBoxFileName.Click += ListBoxFileNameClick;
        ListBoxFileName.SelectedIndexChanged += ListBoxFileNameClick;
        ListBoxFileName.SetToolTip("如需兼容 1.76 客户端，请在检测文件列表中删除 Data\\prguse.wil");
        files.Controls.Add(ListBoxFileName);
        ButtonDelFileName.Text = "删除";
        ButtonDelFileName.Enabled = false;
        ButtonDelFileName.SetBounds(104, 238, 49, 20);
        ButtonDelFileName.Click += ButtonDelFileNameClick;
        ButtonAddFileName.Text = "添加";
        ButtonAddFileName.SetBounds(49, 238, 49, 20);
        ButtonAddFileName.Click += ButtonAddFileNameClick;
        files.Controls.AddRange(new Control[] { ButtonDelFileName, ButtonAddFileName });
        TabSheet2.Controls.Add(files);

        var customDirLabel = AddLabel(TabSheet2, "自定义客户端目录名", 114, 278, 130, 18);
        customDirLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Bold);
        chkOnlyUpdateLogin.Text = "微端登录器";
        chkOnlyUpdateLogin.SetBounds(8, 275, 97, 20);
        chkOnlyUpdateLogin.SetToolTip("微端模式下只更新客户端目录中的文件");
        TabSheet2.Controls.Add(chkOnlyUpdateLogin);
        edtClientDirName.MaxLength = 30;
        edtClientDirName.SetBounds(232, 274, 105, 20);
        edtClientDirName.SetToolTip("留空时使用默认目录。名称不能包含 \\ / : * ? \" < > |");
        TabSheet2.Controls.Add(edtClientDirName);
        var note = AddLabel(TabSheet2, "部分旧版客户端资源需要 Prguse3.wil", 8, 299, 270, 18);
        note.ForeColor = System.Drawing.Color.Red;
    }

    /// <summary>Copies the shared Main/config values into the dialog controls.</summary>
    private void InitLoginConfigDlg()
    {
        seScreenWidth.Value = Clamp(LoginConfigGlobals.gScreenWidth, seScreenWidth);
        seScreenHeight.Value = Clamp(LoginConfigGlobals.gScreenHeight, seScreenHeight);
        cbbBitCount.SelectedIndex = LoginConfigGlobals.gBitCount;
        chkWindowMode.Checked = LoginConfigGlobals.gWindowMode;
        chkHardware.Checked = LoginConfigGlobals.gHardware;
        chkVSync.Checked = LoginConfigGlobals.gVSync;
        chkReadLocalSvrList.Checked = LoginConfigGlobals.gReadLocalSvrList;
        chkLoginCloseAllGame.Checked = LoginConfigGlobals.gLoginCloseAllGame;
        chkMinimize.Checked = LoginConfigGlobals.gGameLoginMinimize;
        seMinPelsWidth.Value = Clamp(LoginConfigGlobals.gMinPelsWidth, seMinPelsWidth);
        seMaxPelsWidth.Value = Clamp(LoginConfigGlobals.gMaxPelsWidth, seMaxPelsWidth);
        seMinPelsHeight.Value = Clamp(LoginConfigGlobals.gMinPelsHeight, seMinPelsHeight);
        seMaxPelsHeight.Value = Clamp(LoginConfigGlobals.gMaxPelsHeight, seMaxPelsHeight);
        edtCheckServerListKey.Text = LoginConfigGlobals.gCheckServerListKey;
        chkDisableUpdateGameLogin.Checked = LoginConfigGlobals.gDisableUpdateGameLogin;
        chkOnlyUpdateLogin.Checked = LoginConfigGlobals.gOnlyUpdateLogin;
        edtClientDirName.Text = LoginConfigGlobals.gClientDirName;
        chkInstallProtectDrv.Checked = LoginConfigGlobals.gInstallProtectDrv;
        edtIniSectionSetup.Text = LoginConfigGlobals.gIniSectionSetup;
        edtIniSectionServer.Text = LoginConfigGlobals.gIniSectionServer;
        edtIniSectionUpgrade.Text = LoginConfigGlobals.gIniSectionUpgrade;

        ListBoxDirectory.Items.Clear();
        ListBoxFileName.Items.Clear();
        ListBoxDirectory.Items.AddRange(LoginConfigGlobals.gDirectoryList.ToArray());
        ListBoxFileName.Items.AddRange(LoginConfigGlobals.gFileNameList.ToArray());
    }

    private void ButtonOKClick(object? sender, EventArgs e)
    {
        string clientDirName = edtClientDirName.Text;
        // Delphi writes this shared global before validating the filename, so
        // rejected input remains observable to the owner just as in the source.
        LoginConfigGlobals.gClientDirName = clientDirName;
        foreach (char c in clientDirName)
        {
            // The original checked only ASCII characters in the ANSI filename
            // bitmap; non-ASCII UTF-16 characters were not rejected.
            if (c <= 0x7f && "\\/:*?\"<>|".IndexOf(c) >= 0)
            {
                MessageBox.Show(this, "自定义客户端目录名包含非法字符！", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                edtClientDirName.Focus();
                return;
            }
        }

        LoginConfigGlobals.gOnlyUpdateLogin = chkOnlyUpdateLogin.Checked;
        LoginConfigGlobals.gScreenWidth = unchecked((ushort)seScreenWidth.Value);
        LoginConfigGlobals.gScreenHeight = unchecked((ushort)seScreenHeight.Value);
        LoginConfigGlobals.gBitCount = cbbBitCount.SelectedIndex;
        LoginConfigGlobals.gWindowMode = chkWindowMode.Checked;
        LoginConfigGlobals.gHardware = chkHardware.Checked;
        LoginConfigGlobals.gVSync = chkVSync.Checked;
        LoginConfigGlobals.gGameLoginMinimize = chkMinimize.Checked;
        LoginConfigGlobals.gReadLocalSvrList = chkReadLocalSvrList.Checked;
        LoginConfigGlobals.gLoginCloseAllGame = chkLoginCloseAllGame.Checked;
        LoginConfigGlobals.gMinPelsWidth = decimal.ToInt32(seMinPelsWidth.Value);
        LoginConfigGlobals.gMaxPelsWidth = decimal.ToInt32(seMaxPelsWidth.Value);
        LoginConfigGlobals.gMinPelsHeight = decimal.ToInt32(seMinPelsHeight.Value);
        LoginConfigGlobals.gMaxPelsHeight = decimal.ToInt32(seMaxPelsHeight.Value);
        LoginConfigGlobals.gCheckServerListKey = edtCheckServerListKey.Text;
        LoginConfigGlobals.gDisableUpdateGameLogin = chkDisableUpdateGameLogin.Checked;
        LoginConfigGlobals.gIniSectionSetup = edtIniSectionSetup.Text;
        LoginConfigGlobals.gIniSectionServer = edtIniSectionServer.Text;
        LoginConfigGlobals.gIniSectionUpgrade = edtIniSectionUpgrade.Text;
        LoginConfigGlobals.gInstallProtectDrv = chkInstallProtectDrv.Checked;

        string iniPath = Path.Combine(AppContext.BaseDirectory, "Config.ini");
        WriteConfig(iniPath);
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void WriteConfig(string path)
    {
        // TIniFile writes through the Windows profile API. Using the same API
        // retains Windows INI escaping/section behavior and the Delphi bool text.
        WriteInteger(path, "ScreenWidth", LoginConfigGlobals.gScreenWidth);
        WriteInteger(path, "ScreenHeight", LoginConfigGlobals.gScreenHeight);
        WriteInteger(path, "BitCount", LoginConfigGlobals.gBitCount);
        WriteBool(path, "WindowMode", LoginConfigGlobals.gWindowMode);
        WriteBool(path, "Hardware", LoginConfigGlobals.gHardware);
        WriteBool(path, "VSync", LoginConfigGlobals.gVSync);
        WriteBool(path, "GameLoginMinimize", LoginConfigGlobals.gGameLoginMinimize);
        WriteBool(path, "ReadLocalSvrList", LoginConfigGlobals.gReadLocalSvrList);
        WriteBool(path, "LoginCloseAllGame", LoginConfigGlobals.gLoginCloseAllGame);
        WriteInteger(path, "MinPelsWidth", LoginConfigGlobals.gMinPelsWidth);
        WriteInteger(path, "MaxPelsWidth", LoginConfigGlobals.gMaxPelsWidth);
        WriteInteger(path, "MinPelsHeight", LoginConfigGlobals.gMinPelsHeight);
        WriteInteger(path, "MaxPelsHeight", LoginConfigGlobals.gMaxPelsHeight);
        WriteString(path, "CheckServerListKey", LoginConfigGlobals.gCheckServerListKey);
        WriteBool(path, "DisableUpdateGameLogin", LoginConfigGlobals.gDisableUpdateGameLogin);
        WriteBool(path, "OnlyUpdateLogin", LoginConfigGlobals.gOnlyUpdateLogin);
        WriteString(path, "ClientDirName", LoginConfigGlobals.gClientDirName);
        WriteString(path, "IniSectionSetup", LoginConfigGlobals.gIniSectionSetup);
        WriteString(path, "IniSectionServer", LoginConfigGlobals.gIniSectionServer);
        WriteString(path, "IniSectionUpgrade", LoginConfigGlobals.gIniSectionUpgrade);
        WriteBool(path, "InstallProtectDrv", LoginConfigGlobals.gInstallProtectDrv);
    }

    private static void WriteInteger(string path, string key, int value) =>
        WriteString(path, key, value.ToString(CultureInfo.InvariantCulture));

    private static void WriteBool(string path, string key, bool value) =>
        WriteString(path, key, value ? "True" : "False");

    private static void WriteString(string path, string key, string value)
    {
        if (!WritePrivateProfileString("Setup", key, value, path))
            throw new IOException($"Unable to write Config.ini key '{key}'.", Marshal.GetExceptionForHR(Marshal.GetLastWin32Error()));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileString(string section, string key, string value, string fileName);

    private void ButtonAddDirectoryClick(object? sender, EventArgs e)
    {
        if (InputQuery("检测目录", "目录名称:", out string value) && value.Length != 0 &&
            !ContainsName(LoginConfigGlobals.gDirectoryList, value))
        {
            LoginConfigGlobals.gDirectoryList.Add(value);
            RefreshList(ListBoxDirectory, LoginConfigGlobals.gDirectoryList);
            LoginConfigGlobals.gResourcesChanged = true;
        }
    }

    private void ButtonDelDirectoryClick(object? sender, EventArgs e)
    {
        DeleteSelected(ListBoxDirectory, LoginConfigGlobals.gDirectoryList);
        LoginConfigGlobals.gResourcesChanged = true;
    }

    private void ButtonAddFileNameClick(object? sender, EventArgs e)
    {
        if (InputQuery("检测文件", "文件名称:", out string value) && value.Length != 0 &&
            !ContainsName(LoginConfigGlobals.gFileNameList, value))
        {
            LoginConfigGlobals.gFileNameList.Add(value);
            RefreshList(ListBoxFileName, LoginConfigGlobals.gFileNameList);
            LoginConfigGlobals.gResourcesChanged = true;
        }
    }

    private void ButtonDelFileNameClick(object? sender, EventArgs e)
    {
        DeleteSelected(ListBoxFileName, LoginConfigGlobals.gFileNameList);
        LoginConfigGlobals.gResourcesChanged = true;
    }

    private void ListBoxDirectoryClick(object? sender, EventArgs e) =>
        ButtonDelDirectory.Enabled = ListBoxDirectory.SelectedIndices.Count > 0;

    private void ListBoxFileNameClick(object? sender, EventArgs e) =>
        ButtonDelFileName.Enabled = ListBoxFileName.SelectedIndices.Count > 0;

    private static void DeleteSelected(ListBox listBox, List<string> backing)
    {
        // Delphi DeleteSelected deletes every selected row. Work backwards to
        // preserve indexes while also deleting duplicates in sync with the data.
        for (int i = listBox.SelectedIndices.Count - 1; i >= 0; i--)
        {
            int index = listBox.SelectedIndices[i];
            if ((uint)index < (uint)backing.Count)
                backing.RemoveAt(index);
        }
        RefreshList(listBox, backing);
    }

    private static void RefreshList(ListBox listBox, List<string> backing)
    {
        listBox.BeginUpdate();
        listBox.Items.Clear();
        listBox.Items.AddRange(backing.ToArray());
        listBox.EndUpdate();
    }

    internal static bool ContainsName(List<string> names, string value) =>
        names.Contains(value, StringComparer.CurrentCultureIgnoreCase);

    private static bool InputQuery(string caption, string prompt, out string value)
    {
        using var dialog = new Form
        {
            Text = caption,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new System.Drawing.Size(330, 96),
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false
        };
        var label = new Label { Text = prompt, AutoSize = true, Left = 12, Top = 14 };
        var input = new TextBox { Left = 12, Top = 36, Width = 306 };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 162, Top = 65, Width = 75 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 243, Top = 65, Width = 75 };
        dialog.Controls.AddRange(new Control[] { label, input, ok, cancel });
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        bool accepted = dialog.ShowDialog() == DialogResult.OK;
        value = accepted ? input.Text : string.Empty;
        return accepted;
    }

    private static NumericUpDown NewSpin(decimal min, decimal max) => new()
    {
        Minimum = min,
        Maximum = max,
        ThousandsSeparator = false
    };

    private static decimal Clamp(decimal value, NumericUpDown control) =>
        Math.Min(control.Maximum, Math.Max(control.Minimum, value));

    private static GroupBox Group(string title, int x, int y, int width, int height) => new()
    {
        Text = title,
        Left = x,
        Top = y,
        Width = width,
        Height = height
    };

    private static Label AddLabel(Control parent, string text, int x, int y, int width, int height)
    {
        var label = new Label { Text = text, Left = x, Top = y, Width = width, Height = height, AutoEllipsis = true };
        parent.Controls.Add(label);
        return label;
    }

    private static void SetCheck(CheckBox control, string text, bool value, Control parent, int x, int y, int width, int height)
    {
        control.Text = text;
        control.Checked = value;
        control.SetBounds(x, y, width, height);
        parent.Controls.Add(control);
    }

    private static void SetSpin(NumericUpDown control, decimal value, Control parent, int x, int y, int width)
    {
        control.Value = Math.Min(control.Maximum, Math.Max(control.Minimum, value));
        control.SetBounds(x, y, width, 21);
        parent.Controls.Add(control);
    }

    private static void AddRule(Control parent, int x, int y, int width)
    {
        var line = new Label { BorderStyle = BorderStyle.Fixed3D, Left = x, Top = y, Width = width, Height = 2 };
        parent.Controls.Add(line);
    }
}

internal static class ControlToolTipExtensions
{
    private static readonly ToolTip ToolTip = new();
    internal static void SetToolTip(this Control control, string text) => ToolTip.SetToolTip(control, text);
}
