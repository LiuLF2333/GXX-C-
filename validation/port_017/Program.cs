using GameOfGeeM2.CSharp.RunGateNewIocp2;
using System.Drawing;
using System.Windows.Forms;

internal sealed class FakeMessageFilterHost : IMessageFilterHost
{
    public List<string> Words { get; } = new() { "alpha", "beta" };
    public IReadOnlyList<string> GetWordFilterSnapshot() => Words.ToArray();
    public void ReplaceAndSaveWordFilterList(IReadOnlyList<string> words)
    {
        Words.Clear();
        Words.AddRange(words);
        ListSaveCount++;
    }
    public bool FilterSayMessageEnabled { get; set; } = true;
    public FilterSayMessageMode FilterSayMessageMode { get; set; } = FilterSayMessageMode.DiscardMessage;
    public string WarningMessage { get; set; } = "警告";
    public bool FilterSayTriggerScript { get; set; }
    public int ListSaveCount { get; private set; }
    public int SettingsSaveCount { get; private set; }
    public void SaveSettings() => SettingsSaveCount++;
}

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        if (!MessageFilterRules.TryGetMode(4, out var mode) || mode != FilterSayMessageMode.WarnAndDiscard)
            throw new Exception("radio tag 4 mapping failed");
        if (MessageFilterRules.TryGetMode(5, out _)) throw new Exception("invalid mode accepted");
        if (MessageFilterRules.SelectionAfterDelete(3, 3) != 2 || MessageFilterRules.SelectionAfterDelete(1, 3) != 1)
            throw new Exception("delete selection behavior mismatch");
        if (MessageFilterRules.IsValidWord("") || !MessageFilterRules.IsValidWord("x"))
            throw new Exception("empty word validation mismatch");

        var host = new FakeMessageFilterHost();
        using var form = new TFrmMessageFilter(host);
        if (form.ClientSize != new Size(427, 249)) throw new Exception("DFM bounds mismatch");
        if (!host.FilterSayMessageEnabled || host.FilterSayMessageMode != FilterSayMessageMode.DiscardMessage ||
            host.WarningMessage != "警告" || host.FilterSayTriggerScript)
            throw new Exception("initial host state mismatch");

        var list = Descendants<ListBox>(form).Single(c => c.Name == "lstFilterText");
        if (list.Items.Count != 2 || (string?)list.Items[0] != "alpha") throw new Exception("word snapshot mismatch");
        list.SelectedIndex = 0;
        Invoke(form, "DeleteSelectedWord");
        if (list.Items.Count != 1 || (string?)list.Items[0] != "beta" || list.SelectedIndex != 0)
            throw new Exception($"delete behavior mismatch: count={list.Items.Count}, item={(string?)list.Items[0]}, selected={list.SelectedIndex}");

        var radios = Descendants<RadioButton>(form);
        radios.Single(r => (int)r.Tag! == 4).Checked = true;
        if (host.FilterSayMessageMode != FilterSayMessageMode.WarnAndDiscard) throw new Exception("radio selection not propagated");

        var check = Descendants<CheckBox>(form).Single(c => c.Text == "开启文字过滤");
        check.Checked = false;
        if (host.FilterSayMessageEnabled || list.Enabled) throw new Exception("disable state mismatch");
        check.Checked = true;

        Invoke(form, "SaveAndClose");
        if (host.ListSaveCount != 1 || host.SettingsSaveCount != 1 || host.Words.SequenceEqual(new[] { "beta" }) is false)
            throw new Exception("save behavior mismatch");
        Console.WriteLine("port_017 checks passed");
    }

    private static IEnumerable<T> Descendants<T>(Control root) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T typed) yield return typed;
            foreach (T nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void Invoke(Form form, string method) =>
        typeof(TFrmMessageFilter).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(form, new object?[] { null, EventArgs.Empty });
}
