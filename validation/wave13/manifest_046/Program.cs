using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        ValidateManifest();
        ValidateGameCommand();
        ValidateGameConfig();
        ValidateGeneralConfig();
        ValidateGlobalSessions();
        ValidateGroupSkillPower();
        Console.WriteLine("Wave13 manifest_046 strict source-backed checks passed.");
    }

    private static void ValidateManifest()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
        JsonElement assignment = document.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("id").GetString() == "046");
        var expected = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["M2Engine\\Forms\\GameCommand.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\GameCommand.cs",
            ["M2Engine\\Forms\\GameConfig.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\GameConfig.cs",
            ["M2Engine\\Forms\\GeneralConfig.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\GeneralConfig.cs",
            ["M2Engine\\Forms\\GlobaSession.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\GlobaSession.cs",
            ["M2Engine\\Forms\\GroupItemSkillPowerConfig.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\GroupItemSkillPowerConfig.cs"
        };

        JsonElement[] files = assignment.GetProperty("files").EnumerateArray().ToArray();
        Check(files.Length == expected.Count, "manifest task 046 has exactly five assigned source files");
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()!;
            Check(expected.TryGetValue(source, out string? candidate), $"manifest source is expected: {source}");
            string[] mappings = file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(path => path.GetString()!).ToArray();
            Check(mappings.SequenceEqual([candidate]), $"manifest candidate mapping is exact for {source}");
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"Delphi source is copied for {source}");
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(candidate!))), $"staged candidate is copied for {source}");
        }
    }

    private static void ValidateGameCommand()
    {
        string source = Read("GameCommand.pas");
        string port = Read("GameCommand.cs");
        Check(source.Contains("AddUserCommandToList();", StringComparison.Ordinal) &&
              source.Contains("AddAdminCommandToList();", StringComparison.Ordinal) &&
              source.Contains("AddDebugCommandToList();", StringComparison.Ordinal) &&
              source.Contains("ShowModal;", StringComparison.Ordinal),
            "Delphi opens all three command categories modally");
        Check(port.Contains("AddPage(\"User\", \"普通命令\", UserRows)", StringComparison.Ordinal) &&
              port.Contains("AddPage(\"Admin\", \"管理员命令\", AdminRows)", StringComparison.Ordinal) &&
              port.Contains("AddPage(\"Debug\", \"调试命令\", DebugRows)", StringComparison.Ordinal),
            "the port creates the same three command categories");

        var host = new CommandHost();
        using var form = new GameCommandForm(host);
        TabControl tabs = form.Controls.OfType<TabControl>().Single();
        Check(tabs.TabPages.Cast<TabPage>().Select(page => page.Text)
            .SequenceEqual(["普通命令", "管理员命令", "调试命令"]), "command tabs retain source order and captions");
        TabPage admin = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "管理员命令");
        DataGridView grid = admin.Controls.OfType<DataGridView>().Single();
        Check(grid.Rows.Cast<DataGridViewRow>().Any(row => row.Tag is GameCommandRow { Field: "KICK", Parameters: "人物名", SupportsPermission: true }),
            "the staged admin list retains the source KICK command and permission capability");
    }

    private static void ValidateGameConfig()
    {
        string source = Read("GameConfig.pas");
        string port = Read("GameConfig.cs");
        Check(source.Contains("Config.WriteInteger('Setup', 'MaxSitDonwMsgCount'", StringComparison.Ordinal) &&
              source.Contains("Config.WriteInteger('Setup', 'MaxWalkDeliveryTime'", StringComparison.Ordinal),
            "Delphi speed save retains the legacy key spelling and repeated walk-time write");
        Check(port.Contains("MaxSitDonwMsgCount", StringComparison.Ordinal) &&
              port.Contains("_host.WriteInteger(section, \"MaxWalkDeliveryTime\", s.MaxWalkDeliveryTime); // duplicated in Delphi source", StringComparison.Ordinal),
            "the speed editor preserves those source persistence details");

        var host = new SpeedHost();
        var editor = new GameSpeedConfigEditor(host);
        editor.Open(new GameSpeedSettings());
        editor.SetHitInterval(721);
        Check(editor.IsDirty && editor.ShouldSendServerConfig && editor.Settings.HitIntervalTime == 721,
            "editing an interval updates the shared setting and requests a server refresh");
        editor.Save();
        Check(host.ServerSends == 1 && host.Writes.Any(write => write.Key == "HitIntervalTime") && !editor.IsDirty,
            "saving persists the interval, sends one requested refresh, and clears dirty state");
    }

    private static void ValidateGeneralConfig()
    {
        string source = Read("GeneralConfig.pas");
        string dfm = Read("GeneralConfig.dfm");
        string port = Read("GeneralConfig.cs");
        Check(source.Contains("Gateaddr := Trim(EditGateAddr.Text)", StringComparison.Ordinal) &&
              source.Contains("GameName := Trim(EditGameName.Text)", StringComparison.Ordinal) &&
              source.Contains("GuildDir := Trim(EditGuildDir.Text)", StringComparison.Ordinal),
            "Delphi trims network, server-name, and directory edits before validation");
        Check(port.Contains("private string Value(string key) => TrimEditValue(_text[key].Text);", StringComparison.Ordinal),
            "all port save handlers use the Delphi-compatible trim helper");
        Check(GeneralConfigForm.TrimEditValue("\0 Gate \u001f") == "Gate" &&
              GeneralConfigForm.TrimEditValue("\u00a0Gate\u00a0") == "\u00a0Gate\u00a0",
            "the source-compatible trim removes ASCII controls and spaces while retaining NBSP");
        Check(System.Text.RegularExpressions.Regex.IsMatch(dfm,
                  @"object GroupBox5: TGroupBox(?:(?!object ).)*?Visible = False", System.Text.RegularExpressions.RegexOptions.Singleline) &&
              System.Text.RegularExpressions.Regex.IsMatch(dfm,
                  @"object GroupBox6: TGroupBox(?:(?!object ).)*?Visible = False", System.Text.RegularExpressions.RegexOptions.Singleline) &&
              port.Contains("test.Visible = false; // GroupBox5.Visible is False in GeneralConfig.dfm.", StringComparison.Ordinal) &&
              port.Contains("userFull.Visible = false; // GroupBox6.Visible is False in GeneralConfig.dfm.", StringComparison.Ordinal),
            "the test-server controls and maximum-user control remain hidden as in the DFM");
    }

    private static void ValidateGlobalSessions()
    {
        string source = Read("GlobaSession.pas");
        string port = Read("GlobaSession.cs");
        Check(source.Contains("StringGrid.RowCount:=FrmIDSoc.GlobaSessionList.Count + 1", StringComparison.Ordinal) &&
              source.Contains("if GlobaSessionInfo <> nil then begin", StringComparison.Ordinal),
            "Delphi keeps a display row for each list slot and leaves nil slots blank");
        Check(port.Contains("_stringGrid.Rows.Add(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);", StringComparison.Ordinal),
            "the port preserves blank rows for nil session slots");

        var host = new SessionHost();
        using var form = new TfrmGlobaSession(host);
        form.RefShow();
        Check(form.StringGrid.Rows.Count == 1, "an empty session list produces only the caption row");
        host.Sessions = [null, new TGlobaSessionInfo("acct", "127.0.0.1", 42, 0, false, false, false, false, 0, DateTime.UnixEpoch)];
        form.RefShow();
        Check(form.StringGrid.Rows.Count == 3 && form.StringGrid.Rows[1].Cells[0].Value as string == string.Empty &&
              form.StringGrid.Rows[2].Cells[0].Value as string == "acct",
            "refresh preserves a blank row for a nil list slot and displays the following session at its matching ordinal");
    }

    private static void ValidateGroupSkillPower()
    {
        string source = Read("GroupItemSkillPowerConfig.pas");
        string port = Read("GroupItemSkillPowerConfig.cs");
        Check(source.Contains("StringGridSkillPower.RowCount := 115", StringComparison.Ordinal) &&
              source.Contains("StringGridSkillPower.Cells[0, 0] := '技能名称'", StringComparison.Ordinal) &&
              source.Contains("FindMagic(I + 1, mtHum)", StringComparison.Ordinal) &&
              source.Contains("FindMagic(I + 1, mtContinuous)", StringComparison.Ordinal),
            "Delphi declares the skill heading, row bound, and lookup fallback order");
        Check(port.Contains("FirstSkillId = 1", StringComparison.Ordinal) &&
              port.Contains("LastSkillId = 114", StringComparison.Ordinal) &&
              port.Contains("FindHumanMagic(id) ?? FindContinuousMagic(id)", StringComparison.Ordinal),
            "the port models the declared one-based skill range and magic lookup fallback");

        var context = new GroupItemSkillPowerContext
        {
            FindHumanMagic = id => id == 1 ? new SkillPowerMagic(id, "human") : null,
            FindContinuousMagic = id => id == 1 || id == 114 ? new SkillPowerMagic(id, "continuous") : null
        };
        using var form = new GroupItemSkillPowerConfigForm(context);
        Check(form.SkillGrid.Rows.Count == 115 && (string?)form.SkillGrid.Rows[1].Cells[0].Value == "human" &&
              (string?)form.SkillGrid.Rows[114].Cells[0].Value == "continuous",
            "the port presents the heading and valid skill IDs 1 through 114 using the source lookup order");
    }

    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }
}

internal sealed class CommandHost : IGameCommandHost
{
    public IDictionary<string, GameCommandSetting> Commands { get; } = new Dictionary<string, GameCommandSetting>(StringComparer.OrdinalIgnoreCase);
    public IGameCommandSettingsStore Configuration { get; } = new CommandStore();
}

internal sealed class CommandStore : IGameCommandSettingsStore
{
    public void WriteString(string section, string key, string value) { }
    public void WriteInteger(string section, string key, int value) { }
}

internal sealed class SpeedHost : IGameSpeedConfigHost
{
    public List<(string Key, object Value)> Writes { get; } = [];
    public int ServerSends { get; private set; }
    public bool ConfirmRestoreDefaults() => false;
    public void SendServerConfig() => ServerSends++;
    public void WriteBool(string section, string key, bool value) => Writes.Add((key, value));
    public void WriteInteger(string section, string key, int value) => Writes.Add((key, value));
}

internal sealed class SessionHost : IGlobaSessionHost
{
    public IReadOnlyList<TGlobaSessionInfo?> Sessions { get; set; } = [];
    public IReadOnlyList<TGlobaSessionInfo?> ReadGlobaSessions() => Sessions;
}

