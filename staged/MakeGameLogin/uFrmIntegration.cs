using System;
using System.Drawing;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Process-wide integration settings mirrored from the original shared Delphi globals.
/// The main form's Config.ini loader should populate these properties before opening this dialog.
/// </summary>
public static class IntegrationSettings
{
    public static bool FDDllEnabled { get; set; }
    public static bool EMDDllEnabled { get; set; }
    public static bool WGCheckListEnabled { get; set; }
    public static bool ServerListEnabled { get; set; }
    public static bool ItemDescEnabled { get; set; }
    public static bool ItemDescTopEnabled { get; set; }
    public static bool FilterItemEnabled { get; set; }
    public static bool TZItemDescEnabled { get; set; }
    public static bool GodBlessEnabled { get; set; }
    public static bool MonsterEnabled { get; set; }
    public static bool MagicEnabled { get; set; }
    public static bool NpcEnabled { get; set; }

    public static string FDDllFile { get; set; } = string.Empty;
    public static string EMDDllFile { get; set; } = string.Empty;
    public static string WGCheckListFile { get; set; } = string.Empty;
    public static string ServerListFile { get; set; } = string.Empty;
    public static string PlugFile { get; set; } = string.Empty;
    public static string ItemDescFile { get; set; } = string.Empty;
    public static string ItemDescTopFile { get; set; } = string.Empty;
    public static string FilterItemFile { get; set; } = string.Empty;
    public static string TZItemDescFile { get; set; } = string.Empty;
    public static string GodBlessFile { get; set; } = string.Empty;
    public static string MonsterFile { get; set; } = string.Empty;
    public static string MagicFile { get; set; } = string.Empty;
    public static string NpcFile { get; set; } = string.Empty;
}

/// <summary>
/// Replacement for the third-party TRzButtonEdit control used by the Delphi form.
/// It retains the editable text and trailing browse button behavior used by this unit.
/// </summary>
public sealed class IntegrationFileEdit : UserControl
{
    private readonly TextBox _textBox;
    private readonly Button _browseButton;

    public IntegrationFileEdit()
    {
        Height = 20;
        MinimumSize = new Size(60, 20);
        _textBox = new TextBox
        {
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };
        _browseButton = new Button
        {
            Text = "…",
            Dock = DockStyle.Right,
            Width = 20,
            Margin = Padding.Empty,
            TabStop = false
        };
        Controls.Add(_textBox);
        Controls.Add(_browseButton);
        _browseButton.BringToFront();
        _browseButton.Click += (_, e) => ButtonClick?.Invoke(this, e);
    }

    public event EventHandler? ButtonClick;

#pragma warning disable CS8765 // WinForms declares Control.Text's setter as nullable in its annotations.
    public override string Text
    {
        get => _textBox.Text;
        [param: AllowNull]
        set => _textBox.Text = value ?? string.Empty;
    }
#pragma warning restore CS8765
}

/// <summary>
/// C# port of Delphi TFrmIntegration. The .dfm layout is recreated in WinForms.
/// </summary>
public sealed class TFrmIntegration : Form
{
    private const string IniSection = "Setup";
    private readonly OpenFileDialog dlgOpen;

    public GroupBox grp1 { get; }
    public GroupBox grp2 { get; }
    public IntegrationFileEdit btnMonsterConfig { get; }
    public CheckBox chkMonsterConfig { get; }
    public IntegrationFileEdit btnMagicConfig { get; }
    public CheckBox chkMagicConfig { get; }
    public IntegrationFileEdit btnPlugFileName { get; }
    public CheckBox chkPlugFile { get; }
    public CheckBox chkWGCheckList { get; }
    public IntegrationFileEdit btnWGCheckList { get; }
    public CheckBox chkFDDllFile { get; }
    public IntegrationFileEdit btnFDDllFile { get; }
    public CheckBox chkServerListFile { get; }
    public IntegrationFileEdit btnServerListFile { get; }
    public IntegrationFileEdit btnItemDescList { get; }
    public CheckBox chkItemDescList { get; }
    public CheckBox chkFilterItemList { get; }
    public IntegrationFileEdit btnFilterItemList { get; }
    public CheckBox chkTZItemDescList { get; }
    public IntegrationFileEdit btnTZItemDescList { get; }
    public Button btnOK { get; }
    public Button btnCancel { get; }
    public IntegrationFileEdit btnGodBlessItems { get; }
    public CheckBox chkGodBlessItems { get; }
    public CheckBox chkNpcConfig { get; }
    public IntegrationFileEdit btnNpcConfig { get; }
    public IntegrationFileEdit btnItemDescTopList { get; }
    public CheckBox chkItemDescTopList { get; }
    public CheckBox chkEMDDllFile { get; }
    public IntegrationFileEdit btnEMDDllFile { get; }

    public TFrmIntegration()
    {
        Text = "集成配置";
        ClientSize = new Size(456, 337);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

        grp1 = new GroupBox { Text = "客户端可选文件", Location = new Point(11, 84), Size = new Size(435, 215), TabIndex = 1 };
        grp2 = new GroupBox { Text = "登录器可选文件", Location = new Point(11, 11), Size = new Size(435, 67), TabIndex = 0 };
        Controls.Add(grp1);
        Controls.Add(grp2);

        btnMonsterConfig = FileEdit(grp1, "btnMonsterConfig", 122, 138, 13, btnMonsterConfigButtonClick);
        chkMonsterConfig = Check(grp1, "自定义怪物配置", 16, 140, 12);
        btnMagicConfig = FileEdit(grp1, "btnMagicConfig", 122, 162, 15, btnMagicConfigButtonClick);
        chkMagicConfig = Check(grp1, "自定义技能配置", 16, 164, 14);
        btnPlugFileName = FileEdit(grp1, "btnPlugFileName", 122, 234, 1, btnPlugFileNameButtonClick);
        btnPlugFileName.Visible = false;
        chkPlugFile = Check(grp1, "游戏补丁文件", 16, 236, 0);
        chkPlugFile.Visible = false;
        btnItemDescList = FileEdit(grp1, "btnItemDescList", 122, 18, 3, btnItemDescListButtonClick);
        chkItemDescList = Check(grp1, "物品备注信息", 16, 20, 2);
        chkFilterItemList = Check(grp1, "内挂捡取物品", 16, 68, 6);
        btnFilterItemList = FileEdit(grp1, "btnFilterItemList", 122, 66, 7, btnFilterItemListButtonClick);
        chkTZItemDescList = Check(grp1, "套装备注信息", 16, 92, 8);
        btnTZItemDescList = FileEdit(grp1, "btnTZItemDescList", 122, 90, 9, btnTZItemDescListButtonClick);
        btnGodBlessItems = FileEdit(grp1, "btnGodBlessItems", 122, 114, 11, btnGodBlessItemsButtonClick);
        chkGodBlessItems = Check(grp1, "神佑备注信息", 16, 116, 10);
        chkNpcConfig = Check(grp1, "自定义NPC配置", 16, 188, 16);
        btnNpcConfig = FileEdit(grp1, "btnNpcConfig", 122, 186, 17, btnNpcConfigButtonClick);
        btnItemDescTopList = FileEdit(grp1, "btnItemDescTopList", 122, 42, 5, btnItemDescTopListButtonClick);
        chkItemDescTopList = Check(grp1, "顶行物品备注", 16, 44, 4);

        chkWGCheckList = Check(grp2, "外挂检测列表", 16, 20, 0);
        btnWGCheckList = FileEdit(grp2, "btnWGCheckList", 122, 18, 1, btnWGCheckListButtonClick);
        chkFDDllFile = Check(grp2, "集成风盾dll", 16, 68, 5);
        chkFDDllFile.Visible = false;
        btnFDDllFile = FileEdit(grp2, "btnFDDllFile", 122, 66, 4, btnFDDllFileButtonClick);
        btnFDDllFile.Visible = false;
        chkServerListFile = Check(grp2, "集成服务器列表", 16, 44, 2);
        btnServerListFile = FileEdit(grp2, "btnServerListFile", 122, 42, 3, btnServerListFileButtonClick);
        chkEMDDllFile = Check(grp2, "集成恶魔盾dll", 16, 92, 6);
        chkEMDDllFile.Visible = false;
        btnEMDDllFile = FileEdit(grp2, "btnEMDDllFile", 122, 90, 7, btnEMDDllFileButtonClick);
        btnEMDDllFile.Visible = false;

        btnOK = new Button { Name = "btnOK", Text = "确定(&O)", Location = new Point(291, 304), Size = new Size(75, 25), TabIndex = 2 };
        btnOK.Click += btnOKClick;
        btnCancel = new Button { Name = "btnCancel", Text = "取消(&C)", Location = new Point(371, 304), Size = new Size(75, 25), TabIndex = 3, DialogResult = DialogResult.Cancel };
        Controls.Add(btnOK);
        Controls.Add(btnCancel);
        CancelButton = btnCancel;

        dlgOpen = new OpenFileDialog();
        Load += (_, _) => InitIntegrationDlg();
    }

    /// <summary>Equivalent to the Delphi unit's exported ShowIntegrationDlg function.</summary>
    public static bool ShowIntegrationDlg()
    {
        using var dialog = new TFrmIntegration();
        return dialog.ShowDialog() == DialogResult.OK;
    }

    private static CheckBox Check(Control parent, string caption, int x, int y, int tabIndex)
    {
        var checkBox = new CheckBox
        {
            Text = caption,
            Location = new Point(x, y),
            Size = new Size(104, 17),
            AutoSize = false,
            TabIndex = tabIndex
        };
        parent.Controls.Add(checkBox);
        return checkBox;
    }

    private static IntegrationFileEdit FileEdit(Control parent, string name, int x, int y, int tabIndex, EventHandler onButtonClick)
    {
        var edit = new IntegrationFileEdit
        {
            Name = name,
            Location = new Point(x, y),
            Size = new Size(300, 20),
            TabIndex = tabIndex
        };
        edit.ButtonClick += onButtonClick;
        parent.Controls.Add(edit);
        return edit;
    }

    private void InitIntegrationDlg()
    {
        chkFDDllFile.Checked = IntegrationSettings.FDDllEnabled;
        btnFDDllFile.Text = IntegrationSettings.FDDllFile;
        chkEMDDllFile.Checked = IntegrationSettings.EMDDllEnabled;
        btnEMDDllFile.Text = IntegrationSettings.EMDDllFile;
        chkWGCheckList.Checked = IntegrationSettings.WGCheckListEnabled;
        btnWGCheckList.Text = IntegrationSettings.WGCheckListFile;
        chkServerListFile.Checked = IntegrationSettings.ServerListEnabled;
        btnServerListFile.Text = IntegrationSettings.ServerListFile;
        btnPlugFileName.Text = IntegrationSettings.PlugFile;
        chkItemDescList.Checked = IntegrationSettings.ItemDescEnabled;
        btnItemDescList.Text = IntegrationSettings.ItemDescFile;
        chkItemDescTopList.Checked = IntegrationSettings.ItemDescTopEnabled;
        btnItemDescTopList.Text = IntegrationSettings.ItemDescTopFile;
        chkFilterItemList.Checked = IntegrationSettings.FilterItemEnabled;
        btnFilterItemList.Text = IntegrationSettings.FilterItemFile;
        chkTZItemDescList.Checked = IntegrationSettings.TZItemDescEnabled;
        btnTZItemDescList.Text = IntegrationSettings.TZItemDescFile;
        chkGodBlessItems.Checked = IntegrationSettings.GodBlessEnabled;
        btnGodBlessItems.Text = IntegrationSettings.GodBlessFile;
        chkMonsterConfig.Checked = IntegrationSettings.MonsterEnabled;
        btnMonsterConfig.Text = IntegrationSettings.MonsterFile;
        chkMagicConfig.Checked = IntegrationSettings.MagicEnabled;
        btnMagicConfig.Text = IntegrationSettings.MagicFile;
        chkNpcConfig.Checked = IntegrationSettings.NpcEnabled;
        btnNpcConfig.Text = IntegrationSettings.NpcFile;
    }

    private void btnOKClick(object? sender, EventArgs e)
    {
        IntegrationSettings.FDDllEnabled = chkFDDllFile.Checked;
        IntegrationSettings.FDDllFile = btnFDDllFile.Text;
        IntegrationSettings.EMDDllEnabled = chkEMDDllFile.Checked;
        IntegrationSettings.EMDDllFile = btnEMDDllFile.Text;
        IntegrationSettings.WGCheckListEnabled = chkWGCheckList.Checked;
        IntegrationSettings.WGCheckListFile = btnWGCheckList.Text;
        IntegrationSettings.ServerListEnabled = chkServerListFile.Checked;
        IntegrationSettings.ServerListFile = btnServerListFile.Text;
        IntegrationSettings.PlugFile = btnPlugFileName.Text;
        IntegrationSettings.ItemDescEnabled = chkItemDescList.Checked;
        IntegrationSettings.ItemDescFile = btnItemDescList.Text;
        IntegrationSettings.ItemDescTopEnabled = chkItemDescTopList.Checked;
        IntegrationSettings.ItemDescTopFile = btnItemDescTopList.Text;
        IntegrationSettings.FilterItemEnabled = chkFilterItemList.Checked;
        IntegrationSettings.FilterItemFile = btnFilterItemList.Text;
        IntegrationSettings.TZItemDescEnabled = chkTZItemDescList.Checked;
        IntegrationSettings.TZItemDescFile = btnTZItemDescList.Text;
        IntegrationSettings.GodBlessEnabled = chkGodBlessItems.Checked;
        IntegrationSettings.GodBlessFile = btnGodBlessItems.Text;
        IntegrationSettings.MonsterEnabled = chkMonsterConfig.Checked;
        IntegrationSettings.MonsterFile = btnMonsterConfig.Text;
        IntegrationSettings.MagicEnabled = chkMagicConfig.Checked;
        IntegrationSettings.MagicFile = btnMagicConfig.Text;
        IntegrationSettings.NpcEnabled = chkNpcConfig.Checked;
        IntegrationSettings.NpcFile = btnNpcConfig.Text;

        string iniPath = Path.Combine(AppContext.BaseDirectory, "Config.ini");
        using var ini = new WindowsProfileIniFile(iniPath);
        ini.WriteBool(IniSection, "集成风盾dll", IntegrationSettings.FDDllEnabled);
        ini.WriteString(IniSection, "风盾dll文件", IntegrationSettings.FDDllFile);
        ini.WriteBool(IniSection, "集成恶魔盾dll", IntegrationSettings.EMDDllEnabled);
        ini.WriteString(IniSection, "恶魔盾dll文件", IntegrationSettings.EMDDllFile);
        ini.WriteBool(IniSection, "集成外挂检测列表", IntegrationSettings.WGCheckListEnabled);
        ini.WriteString(IniSection, "外挂检测列表文件", IntegrationSettings.WGCheckListFile);
        ini.WriteBool(IniSection, "集成服务器列表", IntegrationSettings.ServerListEnabled);
        ini.WriteString(IniSection, "服务器列表文件", IntegrationSettings.ServerListFile);
        ini.WriteString(IniSection, "必备插件文件", btnPlugFileName.Text);
        ini.WriteBool(IniSection, "集成物品备注", IntegrationSettings.ItemDescEnabled);
        ini.WriteString(IniSection, "物品备注文件", IntegrationSettings.ItemDescFile);
        ini.WriteBool(IniSection, "集成顶行物品备注", IntegrationSettings.ItemDescTopEnabled);
        ini.WriteString(IniSection, "顶行物品备注文件", IntegrationSettings.ItemDescTopFile);
        ini.WriteBool(IniSection, "集成内挂捡起物品", IntegrationSettings.FilterItemEnabled);
        ini.WriteString(IniSection, "内挂捡起物品文件", IntegrationSettings.FilterItemFile);
        ini.WriteBool(IniSection, "集成套装备注", IntegrationSettings.TZItemDescEnabled);
        ini.WriteString(IniSection, "套装备注文件", IntegrationSettings.TZItemDescFile);
        ini.WriteBool(IniSection, "集成神佑备注", IntegrationSettings.GodBlessEnabled);
        ini.WriteString(IniSection, "神佑备注文件", IntegrationSettings.GodBlessFile);
        ini.WriteBool(IniSection, "集成怪物配置", chkMonsterConfig.Checked);
        ini.WriteString(IniSection, "怪物配置文件", btnMonsterConfig.Text);
        ini.WriteBool(IniSection, "集成技能配置", chkMagicConfig.Checked);
        ini.WriteString(IniSection, "技能配置文件", btnMagicConfig.Text);
        ini.WriteBool(IniSection, "集成NPC配置", chkNpcConfig.Checked);
        ini.WriteString(IniSection, "NPC配置文件", btnNpcConfig.Text);
        ini.Flush();
        DialogResult = DialogResult.OK;
    }

    private void Browse(IntegrationFileEdit edit, string filter)
    {
        dlgOpen.Filter = filter;
        if (dlgOpen.ShowDialog(this) == DialogResult.OK)
            edit.Text = dlgOpen.FileName;
    }

    private void btnFDDllFileButtonClick(object? sender, EventArgs e) => Browse(btnFDDllFile, "Dll文件(*.dll)|*.dll");
    private void btnWGCheckListButtonClick(object? sender, EventArgs e) => Browse(btnWGCheckList, "文本文件(*.txt)|*.txt");
    private void btnServerListFileButtonClick(object? sender, EventArgs e) => Browse(btnServerListFile, "文本文件(*.txt)|*.txt");
    private void btnItemDescListButtonClick(object? sender, EventArgs e) => Browse(btnItemDescList, "文本文件(*.txt)|*.txt");
    private void btnFilterItemListButtonClick(object? sender, EventArgs e) => Browse(btnFilterItemList, "文本文件(*.txt)|*.txt");
    private void btnTZItemDescListButtonClick(object? sender, EventArgs e) => Browse(btnTZItemDescList, "文本文件(*.txt)|*.txt");
    private void btnMonsterConfigButtonClick(object? sender, EventArgs e) => Browse(btnMonsterConfig, "自定义怪物配置文件(*.dat)|*.dat");
    private void btnMagicConfigButtonClick(object? sender, EventArgs e) => Browse(btnMagicConfig, "自定义技能配置文件(*.dat)|*.dat");
    private void btnPlugFileNameButtonClick(object? sender, EventArgs e) => Browse(btnPlugFileName, "dll|*.dll");
    private void btnGodBlessItemsButtonClick(object? sender, EventArgs e) => Browse(btnGodBlessItems, "文本文件(*.txt)|*.txt");
    private void btnNpcConfigButtonClick(object? sender, EventArgs e) => Browse(btnNpcConfig, "自定义NPC配置文件(*.dat)|*.dat");
    private void btnItemDescTopListButtonClick(object? sender, EventArgs e) => Browse(btnItemDescTopList, "文本文件(*.txt)|*.txt");
    private void btnEMDDllFileButtonClick(object? sender, EventArgs e) => Browse(btnEMDDllFile, "Dll文件(*.dll)|*.dll");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            dlgOpen.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Minimal Unicode Win32 profile API wrapper matching the original Windows TIniFile storage.
/// </summary>
internal sealed class WindowsProfileIniFile : IDisposable
{
    private readonly string _path;

    public WindowsProfileIniFile(string path) => _path = path;

    public void WriteString(string section, string key, string value) =>
        WritePrivateProfileString(section, key, value, _path);

    // Delphi TIniFile.WriteBool stores the textual Boolean value (True/False).
    public void WriteBool(string section, string key, bool value) =>
        WriteString(section, key, value ? "True" : "False");

    public void Flush() => WritePrivateProfileString(null, null, null, _path);

    public void Dispose() { }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "WritePrivateProfileStringW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileString(string? section, string? key, string? value, string fileName);
}
