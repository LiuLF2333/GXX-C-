using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ApplicationConfiguration.Initialize();
CheckManifestMappings();
CheckCombatPowerSourceAndPort();
CheckCustomItemPropertySourceAndPort();
CheckCustomMagicSaveSourceAndPort();
CheckCustomMagicCopySourceAndPort();
CheckCustomMoneySourceAndPort();
Console.WriteLine("Wave13 manifest task 049 checks passed.");

static void CheckManifestMappings()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var files = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(task => task.GetProperty("id").GetString() == "049")
        .GetProperty("files").EnumerateArray().ToArray();
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\Forms\\uFrmCombatPowerSetting.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\uFrmCombatPowerSetting.cs",
        ["M2Engine\\Forms\\uFrmCustomItemProperty.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\uFrmCustomItemProperty.cs",
        ["M2Engine\\Forms\\uFrmCustomMagic.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\uFrmCustomMagic.cs",
        ["M2Engine\\Forms\\uFrmCustomMagicCopySetting.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\uFrmCustomMagicCopySetting.cs",
        ["M2Engine\\Forms\\uFrmCustomMoney.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\uFrmCustomMoney.cs"
    };

    Check(files.Length == expected.Count, "task 049 assigns exactly its five source units");
    foreach (var item in files)
    {
        string source = item.GetProperty("source").GetString()!;
        string[] candidates = item.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string? candidate) && candidates.SequenceEqual([candidate]),
            $"manifest source and candidate mapping is exact: {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"Delphi source is included: {source}");
    }
}

static void CheckCombatPowerSourceAndPort()
{
    string source = Read("uCombatPowerUtils.pas");
    string formSource = Read("uFrmCombatPowerSetting.pas");
    string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCombatPowerSetting.cs"));
    var delphiEnum = Regex.Match(source, @"TCombatPowerAttrib\s*=\s*\((.*?)\);", RegexOptions.Singleline);
    var csharpEnum = Regex.Match(port, @"public enum CombatPowerAttrib\s*\{(.*?)\}", RegexOptions.Singleline);
    Check(delphiEnum.Success && csharpEnum.Success, "combat-power attribute enums are present");
    string[] delphiNames = delphiEnum.Groups[1].Value.Split(',')
        .Select(value => Regex.Replace(value, @"\{.*?\}", string.Empty).Trim())
        .Where(value => value.Length > 0)
        .Select(value => value.StartsWith("cpa", StringComparison.Ordinal) ? value[3..] : value).ToArray();
    string[] csharpNames = csharpEnum.Groups[1].Value.Split(',').Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();
    Check(delphiNames.SequenceEqual(csharpNames), "C# combat-power enum preserves Delphi member order and names");
    Check(formSource.Contains("for Attr := Low(TCombatPowerAttrib) to High(TCombatPowerAttrib) do", StringComparison.Ordinal),
        "Delphi form creates one default row for every combat-power attribute");

    using var form = new FrmCombatPowerSetting(new PowerHost());
    var defaults = Field<DataGridView>(form, "_defaultGrid");
    Check(defaults.Rows.Count == delphiNames.Length, "combat-power form creates one row per Delphi enum value");
    Check(Convert.ToString(defaults.Rows[0].Cells[1].Value) == "1000‰" &&
          Convert.ToString(defaults.Rows[1].Cells[1].Value) == "1001‰" &&
          Convert.ToString(defaults.Rows[2].Cells[1].Value) == "1002",
        "combat-power form uses Delphi permille formatting only for MaxHP and MaxMP");
}

static void CheckCustomItemPropertySourceAndPort()
{
    string source = Read("uFrmCustomItemProperty.pas");
    string dfm = Read("uFrmCustomItemProperty.dfm");
    Check(Regex.Matches(source, @"\bchk\d{2}:\s*TCheckBox").Count == 60 &&
          Regex.Matches(source, @"\bedtShowName\d{2}:\s*TEdit").Count == 60,
        "Delphi declares 60 checkboxes and 60 bind-name edits");
    Check(Regex.Matches(dfm, @"object chk\d{2}: TCheckBox").Count == 60 &&
          Regex.Matches(dfm, @"object edtShowName\d{2}: TEdit").Count == 60,
        "DFM contains all 60 checkbox and bind-name controls");
    Check(source.Contains("if not boStartReady then Exit", StringComparison.Ordinal),
        "Delphi does not show the dialog before engine startup is ready");

    var notReady = new ItemHost { IsStartReady = false };
    Check(uFrmCustomItemProperty.ShowFrmCustomItemProperty(notReady) is null,
        "C# form preserves the startup-ready short circuit");
    using var form = new uFrmCustomItemProperty(new ItemHost());
    var panel = form.Controls.OfType<TabControl>().Single().TabPages[0].Controls
        .OfType<Panel>().Single(control => control.Dock == DockStyle.Fill);
    Check(panel.Controls.OfType<CheckBox>().Count() == 60 && panel.Controls.OfType<TextBox>().Count() == 60,
        "C# form exposes all 60 property checkbox and name controls");
    Check(panel.Controls.OfType<CheckBox>().Select(control => (int)control.Tag!).SequenceEqual(Enumerable.Range(1, 60)) &&
          panel.Controls.OfType<TextBox>().Select(control => (int)control.Tag!).SequenceEqual(Enumerable.Range(1, 60)),
        "C# form preserves Delphi one-based control indexes");
}

static void CheckCustomMagicSaveSourceAndPort()
{
    string source = Read("uFrmCustomMagic.pas");
    string save = ExtractPascalProcedure(source, "procedure TFrmCustomMagic.btnSaveClick(Sender: TObject);");
    string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomMagic.cs"));
    Check(save.Contains("ConfigNodeData.Config.SaveToIniFile", StringComparison.Ordinal) &&
          save.Contains("RebuildCustomMagicListText", StringComparison.Ordinal) &&
          save.Contains("ResetMagicCDList", StringComparison.Ordinal) &&
          save.Contains("UserEngine.SendServerConfig()", StringComparison.Ordinal),
        "Delphi save handler saves changed configs, rebuilds derived data, and notifies server");
    Check(port.Contains("config.SaveToIniFile();", StringComparison.Ordinal) &&
          port.Contains("_host.RebuildCustomMagicListText();", StringComparison.Ordinal) &&
          port.Contains("_host.ResetMagicCooldownList();", StringComparison.Ordinal) &&
          port.Contains("_host.SendServerConfig();", StringComparison.Ordinal),
        "C# custom-magic session retains the source save side effects");

    string root = Path.Combine(Path.GetTempPath(), "manifest049-magic-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        var host = new MagicHost(root);
        var config = new CustomMagicConfig("MagicA", 1001, false, Path.Combine(root, "configs"));
        config.Ini.SetString("ServerConfig", "FailMsg", "old");
        host.Configs.Add(config);
        var session = new CustomMagicEditorSession(host);
        session.SelectConfig(config);
        session.SelectSection("ServerConfig");
        session.SetValue("FailMsg", "edited");
        Check(session.Save() == 1 && config.Ini.GetString("ServerConfig", "FailMsg") == "edited",
            "C# custom-magic session saves a directly edited source string field");
        Check(host.Events.SequenceEqual(["rebuild", "cooldowns", "server"]),
            "C# custom-magic session preserves source save-side-effect order");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void CheckCustomMagicCopySourceAndPort()
{
    string source = Read("uFrmCustomMagicCopySetting.pas");
    Check(source.Contains("for PlusLevel := Low(TMagicPlusLevel) to High(TMagicPlusLevel) do", StringComparison.Ordinal) &&
          source.Contains("if PlusLevel <> Source then", StringComparison.Ordinal) &&
          source.Contains("cbbDest.ItemIndex := 0", StringComparison.Ordinal),
        "Delphi copy dialog lists every non-source level and selects the first by default");
    for (int sourceIndex = 0; sourceIndex < CustomMagicMetadata.MagicPlusLevelNames.Length; sourceIndex++)
    {
        var sourceLevel = (CustomMagicPlusLevel)sourceIndex;
        var destinations = CustomMagicCopySettingForm.GetDestinationChoices(sourceLevel);
        Check(destinations.Count == CustomMagicMetadata.MagicPlusLevelNames.Length - 1 &&
              destinations.All(choice => choice.Level != sourceLevel) &&
              destinations[0].Level == (CustomMagicPlusLevel)(sourceIndex == 0 ? 1 : 0),
            $"copy destinations preserve Delphi order and omit source level {sourceIndex}");
    }
    using var dialog = new CustomMagicCopySettingForm(CustomMagicPlusLevel.Level1To3);
    Check(dialog.SelectedDestination == CustomMagicPlusLevel.None,
        "copy dialog defaults to the first remaining Delphi level");
}

static void CheckCustomMoneySourceAndPort()
{
    string source = Read("uFrmCustomMoney.pas");
    string dfm = Read("uFrmCustomMoney.dfm");
    Check(Regex.Matches(source, @"\bprocedure\s+TFrmCustomMoney\.").Count == 0 &&
          Regex.Matches(source, @"\bfunction\s+TFrmCustomMoney\.").Count == 0,
        "Delphi custom-money unit declares no form behavior");
    Check(dfm.Contains("Caption = 'FrmCustomMoney'", StringComparison.Ordinal) &&
          dfm.Contains("ClientHeight = 299", StringComparison.Ordinal) &&
          dfm.Contains("ClientWidth = 635", StringComparison.Ordinal) &&
          dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal),
        "custom-money DFM defines the empty form identity, size, and font");
    using var form = new FrmCustomMoney();
    Check(form.Name == "FrmCustomMoney" && form.Text == "FrmCustomMoney" && form.ClientSize == new Size(635, 299) &&
          form.Font.Name == "Tahoma" && form.Controls.Count == 0,
        "C# custom-money form preserves the source DFM shell without inventing controls");
}

static string ExtractPascalProcedure(string source, string header)
{
    int start = source.IndexOf(header, StringComparison.Ordinal);
    Check(start >= 0, $"Pascal procedure exists: {header}");
    int end = source.IndexOf("\nend;", start, StringComparison.Ordinal);
    Check(end >= 0, $"Pascal procedure terminates: {header}");
    return source[start..(end + "\nend;".Length)];
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static T Field<T>(object target, string name) where T : class =>
    (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
        ?? throw new InvalidOperationException($"Missing field {target.GetType().Name}.{name}"));

sealed class PowerHost : ICombatPowerSettingsBackend
{
    public int GetDefaultValue(int jobIndex, CombatPowerAttrib attribute) => 1000 + jobIndex * 100 + (int)attribute;
    public void SaveDefaultValues(IReadOnlyList<CombatPowerDefaultSetting> settings) { }
    public IReadOnlyList<CombatPowerVariable> LoadVariables() => [];
    public void SaveVariables(IReadOnlyList<CombatPowerVariable> variables) { }
    public bool OpenCombatPowerCalc => false;
    public bool OpenCombatPowerVarCalc => false;
    public void WriteOpenCombatPowerCalc(bool value) { }
    public void WriteOpenCombatPowerVarCalc(bool value) { }
    public void RecalculateAllHumanCombatPower(int lockTag) { }
}

sealed class ItemHost : ICustomItemPropertyHost
{
    private readonly bool[] _checks = new bool[60];
    private readonly string[] _names = Enumerable.Range(1, 60).Select(index => $"name-{index}").ToArray();
    public bool IsStartReady { get; init; } = true;
    public bool GetPropertyCheck(int oneBasedIndex) => _checks[oneBasedIndex - 1];
    public void SetPropertyCheck(int oneBasedIndex, bool value) => _checks[oneBasedIndex - 1] = value;
    public string GetPropertyBindName(int oneBasedIndex) => _names[oneBasedIndex - 1];
    public void SetPropertyBindName(int oneBasedIndex, string value) => _names[oneBasedIndex - 1] = value;
    public void WriteSetupBoolean(string key, bool value) { }
    public void WriteSetupString(string key, string value) { }
    public uint CustomPropertyConfigCrc => 0;
    public void RebuildCustomItemPropertyConfig() { }
    public void SendCustomItemPropertyConfig() { }
    public string TextVariableListText { get; set; } = string.Empty;
    public uint TextVariableListCrc => 0;
    public void SaveCustomItemPropertyTextVariableList() { }
    public void SendCustomItemPropertyTextVariableList() { }
}

sealed class MagicHost(string root) : ICustomMagicEditorHost
{
    public List<CustomMagicConfig> Configs { get; } = [];
    public List<string> Events { get; } = [];
    public bool SendCustomMagicConfig { get; set; }
    public IReadOnlyList<CustomMagicConfig> GetCustomMagicConfigsSnapshot() => Configs.ToArray();
    public void PersistSendCustomMagicConfig(bool value) { }
    public string LastClientConfigFileName => Path.Combine(root, "old.dat");
    public void RestoreApplicationDirectory() { }
    public void PersistClientConfigFileName(string fileName) { }
    public IClientCustomMagicConfigCodec ClientConfigCodec { get; } = new MagicCodec();
    public LegacyBufferCrc ClientConfigCrc { get; } = _ => 0;
    public void RebuildCustomMagicListText() => Events.Add("rebuild");
    public void ResetMagicCooldownList() => Events.Add("cooldowns");
    public void SendServerConfig() => Events.Add("server");
}

sealed class MagicCodec : IClientCustomMagicConfigCodec
{
    public int RecordSize => 1;
    public byte[] Encode(ClientMagicConfigRecord record) => [(byte)record.MagicId];
}
