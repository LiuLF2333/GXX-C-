using System.Drawing;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        VerifyDelphiContractFiles();
        VerifyRuleMappings();
        VerifyActualFormLoadAndLiveEdits();
        VerifyActualFormDeleteAndSave();
        Console.WriteLine("Wave9/023 message-filter form checks passed.");
    }

    private static void VerifyDelphiContractFiles()
    {
        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiForm.pas"));
        string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiForm.dfm"));
        Require(pas.Contains("g_WordFilterList.SaveToFile(g_sWordFilterFileName)", StringComparison.Ordinal), "Delphi saves the replaced word list before settings");
        Require(pas.Contains("IniFile.WriteBool(GateClass, 'FilterSayMsg', g_boFilterSayMsg)", StringComparison.Ordinal), "Delphi enabled setting key");
        Require(pas.Contains("IniFile.WriteInteger(GateClass, 'FilterSayMsgMode', Integer(g_FilterSayMsgMode))", StringComparison.Ordinal), "Delphi mode setting key");
        Require(pas.Contains("IniFile.WriteString(GateClass, 'WarnSayMsg', g_WarnSayMsg)", StringComparison.Ordinal), "Delphi warning setting key");
        Require(pas.Contains("IniFile.WriteBool(GateClass, 'FilterSayTriggerScript', g_boFilterSayTriggerScript)", StringComparison.Ordinal), "Delphi trigger setting key");
        Require(dfm.Contains("ClientHeight = 249", StringComparison.Ordinal) && dfm.Contains("ClientWidth = 427", StringComparison.Ordinal), "DFM client size");

        string[] modeNames = ["rbAllBlock", "rbSelfBolck", "rbConnClose", "rbDisMsg", "rbDisMsgorSys"];
        for (int tag = 0; tag < modeNames.Length; tag++)
        {
            string block = FindDfmObject(dfm, modeNames[tag]);
            Match tagMatch = Regex.Match(block, @"(?m)^\s*Tag\s*=\s*(\d+)\s*$");
            int actualTag = tagMatch.Success ? int.Parse(tagMatch.Groups[1].Value) : 0;
            Require(actualTag == tag, $"DFM radio {modeNames[tag]} uses ordinal {tag}");
            Require(block.Contains("OnClick = rbAllBlockClick", StringComparison.Ordinal), $"DFM radio {modeNames[tag]} uses shared mode event");
        }
    }

    private static void VerifyRuleMappings()
    {
        for (int tag = 0; tag < 5; tag++)
        {
            Require(MessageFilterRules.TryGetMode(tag, out FilterSayMessageMode mode) && (int)mode == tag, $"mode ordinal {tag}");
        }
        Require(!MessageFilterRules.TryGetMode(-1, out _) && !MessageFilterRules.TryGetMode(5, out _), "reject out-of-range mode ordinals");
        Require(MessageFilterRules.SelectionAfterDelete(2, 2) == 1, "delete last selection chooses previous row");
        Require(MessageFilterRules.SelectionAfterDelete(1, 3) == 1, "delete middle selection chooses next row");
        Require(!MessageFilterRules.IsValidWord(string.Empty), "empty filter is rejected");
        Require(MessageFilterRules.IsValidWord(" "), "whitespace-only filter remains valid like Delphi");
    }

    private static void VerifyActualFormLoadAndLiveEdits()
    {
        var host = new FakeHost(["alpha", "beta"])
        {
            FilterSayMessageEnabled = false,
            FilterSayMessageMode = FilterSayMessageMode.DiscardMessage,
            WarningMessage = "警告",
            FilterSayTriggerScript = false
        };
        using var form = new TFrmMessageFilter(host);
        Require(form.ClientSize == new Size(427, 249), "production form uses DFM client size");

        var words = Find<ListBox>(form, "lstFilterText");
        var add = Find<Button>(form, "btnAdd");
        var delete = Find<Button>(form, "btnDel");
        var edit = Find<Button>(form, "btnEdit");
        var ok = Find<Button>(form, "btnOK");
        var enabled = Find<CheckBox>(form, "chkFilterSayMsg");
        var trigger = Find<CheckBox>(form, "chkFilterSayTriggerScript");
        var warning = Find<TextBox>(form, "edtWarnSayMsg");
        var radios = Descendants<RadioButton>(form).ToDictionary(radio => (int)radio.Tag!);

        Require(words.Items.Cast<string>().SequenceEqual(["alpha", "beta"]), "initial list snapshot preserves order");
        Require(!enabled.Checked && !words.Enabled && !add.Enabled && !warning.Enabled, "disabled filter state disables DFM controls");
        Require(!delete.Enabled && !edit.Enabled && ok.Enabled, "initial button state");
        Require(trigger.Enabled && !trigger.Checked, "trigger checkbox remains independent of filter-enabled state");
        Require(radios[3].Checked && host.FilterSayMessageMode == FilterSayMessageMode.DiscardMessage, "initial mode state");
        Require(warning.Text == "警告", "initial warning text");

        enabled.Checked = true;
        Require(host.FilterSayMessageEnabled && words.Enabled && add.Enabled && warning.Enabled, "enabling filter updates host and dependent controls");
        Require(radios.Values.All(radio => radio.Enabled), "enabling filter enables all mode controls");
        enabled.Checked = false;
        Require(!host.FilterSayMessageEnabled && !words.Enabled && !add.Enabled && radios.Values.All(radio => !radio.Enabled), "disabling filter updates host and dependent controls");

        radios[4].Checked = true;
        Require(host.FilterSayMessageMode == FilterSayMessageMode.WarnAndDiscard, "radio event sends DFM ordinal to host");
        warning.Text = "警告内容";
        trigger.Checked = true;
        Require(host.WarningMessage == "警告内容" && host.FilterSayTriggerScript, "warning and trigger edits reach host while filter is disabled");

        words.SelectedIndex = 0;
        Require(delete.Enabled && edit.Enabled, "selection enables delete and edit buttons");
    }

    private static void VerifyActualFormDeleteAndSave()
    {
        var host = new FakeHost(["one", "two", "three"]);
        using var form = new TFrmMessageFilter(host);
        var words = Find<ListBox>(form, "lstFilterText");

        words.SelectedIndex = 1;
        Invoke(form, "DeleteSelectedWord");
        Require(words.Items.Cast<string>().SequenceEqual(["one", "three"]) && words.SelectedIndex == 1,
            "deleting a middle row retains Delphi's same-index selection");
        Require(Find<Button>(form, "btnDel").Enabled && Find<Button>(form, "btnEdit").Enabled,
            "remaining selection keeps delete and edit enabled");

        words.SelectedIndex = 1;
        Invoke(form, "DeleteSelectedWord");
        Require(words.Items.Cast<string>().SequenceEqual(["one"]) && words.SelectedIndex == 0,
            "deleting the final row selects the previous row");
        Invoke(form, "DeleteSelectedWord");
        Require(words.Items.Count == 0 && words.SelectedIndex == -1, "deleting the only row clears selection");
        Require(!Find<Button>(form, "btnDel").Enabled && !Find<Button>(form, "btnEdit").Enabled,
            "empty list disables delete and edit");

        words.Items.Add("replacement");
        Invoke(form, "SaveAndClose");
        Require(host.Events.SequenceEqual(["save-word-list", "save-settings"]), "OK persists word list before settings");
        Require(host.Words.SequenceEqual(["replacement"]) && host.WordSaveCount == 1, "OK replaces and saves list contents once");
        Require(host.SettingsSaveCount == 1 && form.DialogResult == DialogResult.OK, "OK saves settings and closes successfully");
    }

    private static string FindDfmObject(string dfm, string name)
    {
        Match match = Regex.Match(dfm, $@"(?ms)^\s*object\s+{Regex.Escape(name)}\s*:[^\r\n]+\r?\n(?<body>.*?)(?=^\s*end\s*$)");
        Require(match.Success, $"DFM contains {name}");
        return match.Groups["body"].Value;
    }

    private static T Find<T>(Control root, string name) where T : Control =>
        Descendants<T>(root).Single(control => control.Name == name);

    private static IEnumerable<T> Descendants<T>(Control root) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T found) yield return found;
            foreach (T nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void Invoke(TFrmMessageFilter form, string method) =>
        typeof(TFrmMessageFilter).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(form, [null, EventArgs.Empty]);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class FakeHost(IEnumerable<string> initialWords) : IMessageFilterHost
{
    public List<string> Words { get; } = initialWords.ToList();
    public List<string> Events { get; } = [];
    public bool FilterSayMessageEnabled { get; set; } = true;
    public FilterSayMessageMode FilterSayMessageMode { get; set; } = FilterSayMessageMode.DiscardMessage;
    public string WarningMessage { get; set; } = "您发送的信息里包含了非法字符。";
    public bool FilterSayTriggerScript { get; set; }
    public int WordSaveCount { get; private set; }
    public int SettingsSaveCount { get; private set; }

    public IReadOnlyList<string> GetWordFilterSnapshot() => Words.ToArray();

    public void ReplaceAndSaveWordFilterList(IReadOnlyList<string> words)
    {
        Events.Add("save-word-list");
        Words.Clear();
        Words.AddRange(words);
        WordSaveCount++;
    }

    public void SaveSettings()
    {
        Events.Add("save-settings");
        SettingsSaveCount++;
    }
}
