namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The exact checkbox and TRzButtonEdit.Text values read by btnOKClick.</summary>
public interface ITFrmIntegrationOkControls
{
    bool FDDllEnabledChecked { get; }
    string FDDllFileText { get; }
    bool EMDDllEnabledChecked { get; }
    string EMDDllFileText { get; }
    bool WGCheckListEnabledChecked { get; }
    string WGCheckListFileText { get; }
    bool ServerListEnabledChecked { get; }
    string ServerListFileText { get; }
    string RequiredPlugFileText { get; }
    bool ItemDescEnabledChecked { get; }
    string ItemDescFileText { get; }
    bool ItemDescTopEnabledChecked { get; }
    string ItemDescTopFileText { get; }
    bool FilterItemEnabledChecked { get; }
    string FilterItemFileText { get; }
    bool TZItemDescEnabledChecked { get; }
    string TZItemDescFileText { get; }
    bool GodBlessEnabledChecked { get; }
    string GodBlessFileText { get; }
    bool MonsterEnabledChecked { get; }
    string MonsterFileText { get; }
    bool MagicEnabledChecked { get; }
    string MagicFileText { get; }
    bool NpcEnabledChecked { get; }
    string NpcFileText { get; }
}

/// <summary>Shared configuration globals copied from the form before opening Config.ini.</summary>
public interface ITFrmIntegrationOkGlobals
{
    bool FDDllEnabled { get; set; }
    string FDDllFile { get; set; }
    bool EMDDllEnabled { get; set; }
    string EMDDllFile { get; set; }
    bool WGCheckListEnabled { get; set; }
    string WGCheckListFile { get; set; }
    bool ServerListEnabled { get; set; }
    string ServerListFile { get; set; }
    string RequiredPlugFile { get; set; }
    bool ItemDescEnabled { get; set; }
    string ItemDescFile { get; set; }
    bool ItemDescTopEnabled { get; set; }
    string ItemDescTopFile { get; set; }
    bool FilterItemEnabled { get; set; }
    string FilterItemFile { get; set; }
    bool TZItemDescEnabled { get; set; }
    string TZItemDescFile { get; set; }
    bool GodBlessEnabled { get; set; }
    string GodBlessFile { get; set; }
    bool MonsterEnabled { get; set; }
    string MonsterFile { get; set; }
    bool MagicEnabled { get; set; }
    string MagicFile { get; set; }
    bool NpcEnabled { get; set; }
    string NpcFile { get; set; }
}

/// <summary>TIniFile-compatible writer; Dispose corresponds to the source's explicit IniFile.Free.</summary>
public interface ITFrmIntegrationIniFile : IDisposable
{
    void WriteBool(string section, string key, bool value);
    void WriteString(string section, string key, string value);
}

/// <summary>Application and dialog services used by the original handler.</summary>
public interface ITFrmIntegrationBtnOkHost
{
    string ExecutableName { get; }
    ITFrmIntegrationOkControls Controls { get; }
    ITFrmIntegrationOkGlobals Globals { get; }
    ITFrmIntegrationIniFile CreateIniFile(string path);
    void SetModalResultOk();
}

/// <summary>
/// Port of MakeGameLogin/ports/uFrmIntegration/TFrmIntegration.btnOKClick.pas.
/// It copies all form values into shared globals in source order, creates and writes
/// Config.ini in exact Setup-key order, explicitly frees the INI object only after all
/// writes succeed (the Delphi body has no try/finally), and sets mrOk only after Free.
/// The three final Monster/Magic/NPC pairs intentionally write control values directly
/// after having copied those values to globals, matching the recovered machine code.
/// </summary>
public static class TFrmIntegration_btnOKClick
{
    public const int MrOk = 1;
    public const string SetupSection = "Setup";
    public const string ConfigFileName = "Config.ini";

    public static void Execute(object? sender, ITFrmIntegrationBtnOkHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ITFrmIntegrationOkControls controls = host.Controls;
        ITFrmIntegrationOkGlobals globals = host.Globals;

        // Preserve the Delphi assignment sequence. A getter/setter exception leaves
        // precisely the preceding global assignments applied and prevents INI creation.
        globals.FDDllEnabled = controls.FDDllEnabledChecked;
        globals.FDDllFile = controls.FDDllFileText;
        globals.EMDDllEnabled = controls.EMDDllEnabledChecked;
        globals.EMDDllFile = controls.EMDDllFileText;
        globals.WGCheckListEnabled = controls.WGCheckListEnabledChecked;
        globals.WGCheckListFile = controls.WGCheckListFileText;
        globals.ServerListEnabled = controls.ServerListEnabledChecked;
        globals.ServerListFile = controls.ServerListFileText;
        globals.RequiredPlugFile = controls.RequiredPlugFileText;
        globals.ItemDescEnabled = controls.ItemDescEnabledChecked;
        globals.ItemDescFile = controls.ItemDescFileText;
        globals.ItemDescTopEnabled = controls.ItemDescTopEnabledChecked;
        globals.ItemDescTopFile = controls.ItemDescTopFileText;
        globals.FilterItemEnabled = controls.FilterItemEnabledChecked;
        globals.FilterItemFile = controls.FilterItemFileText;
        globals.TZItemDescEnabled = controls.TZItemDescEnabledChecked;
        globals.TZItemDescFile = controls.TZItemDescFileText;
        globals.GodBlessEnabled = controls.GodBlessEnabledChecked;
        globals.GodBlessFile = controls.GodBlessFileText;
        globals.MonsterEnabled = controls.MonsterEnabledChecked;
        globals.MonsterFile = controls.MonsterFileText;
        globals.MagicEnabled = controls.MagicEnabledChecked;
        globals.MagicFile = controls.MagicFileText;
        globals.NpcEnabled = controls.NpcEnabledChecked;
        globals.NpcFile = controls.NpcFileText;

        string iniPath = GetExecutableDirectory(host.ExecutableName) + ConfigFileName;
        ITFrmIntegrationIniFile ini = host.CreateIniFile(iniPath);
        ini.WriteBool(SetupSection, "集成风盾dll", globals.FDDllEnabled);
        ini.WriteString(SetupSection, "风盾dll文件", globals.FDDllFile);
        ini.WriteBool(SetupSection, "集成恶魔盾dll", globals.EMDDllEnabled);
        ini.WriteString(SetupSection, "恶魔盾dll文件", globals.EMDDllFile);
        ini.WriteBool(SetupSection, "集成外挂检测列表", globals.WGCheckListEnabled);
        ini.WriteString(SetupSection, "外挂检测列表文件", globals.WGCheckListFile);
        ini.WriteBool(SetupSection, "集成服务器列表", globals.ServerListEnabled);
        ini.WriteString(SetupSection, "服务器列表文件", globals.ServerListFile);
        ini.WriteString(SetupSection, "必备插件文件", controls.RequiredPlugFileText);
        ini.WriteBool(SetupSection, "集成物品备注", globals.ItemDescEnabled);
        ini.WriteString(SetupSection, "物品备注文件", globals.ItemDescFile);
        ini.WriteBool(SetupSection, "集成顶行物品备注", globals.ItemDescTopEnabled);
        ini.WriteString(SetupSection, "顶行物品备注文件", globals.ItemDescTopFile);
        ini.WriteBool(SetupSection, "集成内挂捡起物品", globals.FilterItemEnabled);
        ini.WriteString(SetupSection, "内挂捡起物品文件", globals.FilterItemFile);
        ini.WriteBool(SetupSection, "集成套装备注", globals.TZItemDescEnabled);
        ini.WriteString(SetupSection, "套装备注文件", globals.TZItemDescFile);
        ini.WriteBool(SetupSection, "集成神佑备注", globals.GodBlessEnabled);
        ini.WriteString(SetupSection, "神佑备注文件", globals.GodBlessFile);
        ini.WriteBool(SetupSection, "集成怪物配置", controls.MonsterEnabledChecked);
        ini.WriteString(SetupSection, "怪物配置文件", controls.MonsterFileText);
        ini.WriteBool(SetupSection, "集成技能配置", controls.MagicEnabledChecked);
        ini.WriteString(SetupSection, "技能配置文件", controls.MagicFileText);
        ini.WriteBool(SetupSection, "集成NPC配置", controls.NpcEnabledChecked);
        ini.WriteString(SetupSection, "NPC配置文件", controls.NpcFileText);
        ini.Dispose();

        host.SetModalResultOk();
    }

    /// <summary>Delphi ExtractFilePath-style prefix, including the last slash or drive colon.</summary>
    public static string GetExecutableDirectory(string executableName)
    {
        ArgumentNullException.ThrowIfNull(executableName);
        int separator = Math.Max(
            Math.Max(executableName.LastIndexOf('\\'), executableName.LastIndexOf('/')),
            executableName.LastIndexOf(':'));
        return separator >= 0 ? executableName[..(separator + 1)] : string.Empty;
    }
}
