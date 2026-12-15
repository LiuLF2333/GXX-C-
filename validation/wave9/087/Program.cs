using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Reflection;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost { CustomPropertyConfigCrc = 10 };
using (var form = new uFrmCustomItemProperty(host))
{
    var bindTab = form.Controls.OfType<TabControl>().Single().TabPages[0];
    var controls = bindTab.Controls.OfType<Panel>().Single(panel => panel.Dock == DockStyle.Fill).Controls;
    var checks = controls.OfType<CheckBox>().OrderBy(control => (int)control.Tag!).ToArray();
    var names = controls.OfType<TextBox>().OrderBy(control => (int)control.Tag!).ToArray();
    var save = bindTab.Controls
        .OfType<Panel>().Single(panel => panel.Dock == DockStyle.Bottom).Controls
        .OfType<Button>().Single();

    Check(!save.Enabled, "save starts disabled");
    checks[0].Checked = true;
    names[0].Text = "edited-name";
    Check(save.Enabled, "editing enables save");
    host.Events.Clear();
    InvokeSave(form);

    Check(host.Events.Count == 60 + 60 + 120 + 4, $"form emits each save operation exactly once ({host.Events.Count})");
    Check(host.Events[0] == "check:1:True" && host.Events[59] == "check:60:False",
        "form copies all checkbox globals first");
    Check(host.Events[60] == "name:1:edited-name" && host.Events[119] == "name:60:name-60",
        "form copies all bind-name globals second");
    Check(host.Events[120] == "ini-bool:CustomItemPropertyCheck1:True" &&
          host.Events[121] == "ini-string:CustomItemPropertyBindName1:edited-name",
        "form writes paired INI entries in index order");
    Check(host.Events[240] == "crc-read" && host.Events[241] == "rebuild" &&
          host.Events[242] == "crc-read" && host.Events[243] == "send",
        "form preserves CRC, rebuild, and send order");
    Check(!save.Enabled, "successful save disables the button");
}

var failureHost = new RecordingHost(initialCheck: true) { FailOnBooleanKey = "CustomItemPropertyCheck1" };
using (var form = new uFrmCustomItemProperty(failureHost))
{
    var tab = form.Controls.OfType<TabControl>().Single().TabPages[0];
    var save = tab.Controls.OfType<Panel>().Single(panel => panel.Dock == DockStyle.Bottom)
        .Controls.OfType<Button>().Single();
    var propertyPanel = tab.Controls.OfType<Panel>().Single(panel => panel.Dock != DockStyle.Bottom);
    propertyPanel.Controls.OfType<CheckBox>().First().Checked = false;
    propertyPanel.Controls.OfType<TextBox>().Last().Text = "edited-60";
    failureHost.Events.Clear();
    try
    {
        InvokeSave(form);
        throw new Exception("expected INI failure");
    }
    catch (TargetInvocationException ex) when (ex.InnerException is IOException io && io.Message == "ini write") { }

    Check(failureHost.Events.Count == 60 + 60 + 1,
        "INI failure occurs after all global arrays are copied");
    Check(failureHost.Events[60] == "name:1:name-1" &&
          failureHost.Events[^1] == "ini-bool:CustomItemPropertyCheck1:False",
        "INI exception preserves earlier global mutations and write location");
    Check(!failureHost.GetPropertyCheck(1) && failureHost.GetPropertyCheck(2) &&
          failureHost.GetPropertyBindName(60) == "edited-60",
        "INI exception leaves all form values copied into host state");
    Check(save.Enabled, "INI exception leaves save enabled");
}

var unchangedCrcHost = new RecordingHost { CustomPropertyConfigCrc = 10, BumpCrcOnRebuild = false };
using (var form = new uFrmCustomItemProperty(unchangedCrcHost))
{
    var tab = form.Controls.OfType<TabControl>().Single().TabPages[0];
    var save = tab.Controls.OfType<Panel>().Single(panel => panel.Dock == DockStyle.Bottom)
        .Controls.OfType<Button>().Single();
    tab.Controls.OfType<Panel>().Single(panel => panel.Dock != DockStyle.Bottom)
        .Controls.OfType<CheckBox>().First().Checked = true;
    unchangedCrcHost.Events.Clear();
    InvokeSave(form);
    Check(!unchangedCrcHost.Events.Contains("send"), "unchanged CRC does not send config");
    Check(!save.Enabled, "successful no-send save still disables button");
}

Console.WriteLine("Wave9/087 custom item property form save side-effect checks passed.");

static void InvokeSave(uFrmCustomItemProperty form) =>
    typeof(uFrmCustomItemProperty).GetMethod("SaveProperties", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, null);

sealed class RecordingHost : ICustomItemPropertyHost
{
    private readonly bool[] _checks = new bool[60];
    private readonly string[] _names = Enumerable.Range(1, 60).Select(index => $"name-{index}").ToArray();

    public RecordingHost(bool initialCheck = false) => Array.Fill(_checks, initialCheck);

    public List<string> Events { get; } = [];
    public string? FailOnBooleanKey { get; init; }
    public bool BumpCrcOnRebuild { get; init; } = true;
    public bool IsStartReady => true;
    private uint _customPropertyConfigCrc;
    public uint CustomPropertyConfigCrc
    {
        get
        {
            Events.Add("crc-read");
            return _customPropertyConfigCrc;
        }
        set => _customPropertyConfigCrc = value;
    }
    public string TextVariableListText { get; set; } = string.Empty;
    public uint TextVariableListCrc => 0;

    public bool GetPropertyCheck(int oneBasedIndex) => _checks[oneBasedIndex - 1];
    public void SetPropertyCheck(int oneBasedIndex, bool value)
    {
        _checks[oneBasedIndex - 1] = value;
        Events.Add($"check:{oneBasedIndex}:{value}");
    }

    public string GetPropertyBindName(int oneBasedIndex) => _names[oneBasedIndex - 1];
    public void SetPropertyBindName(int oneBasedIndex, string value)
    {
        _names[oneBasedIndex - 1] = value;
        Events.Add($"name:{oneBasedIndex}:{value}");
    }

    public void WriteSetupBoolean(string key, bool value)
    {
        Events.Add($"ini-bool:{key}:{value}");
        if (key == FailOnBooleanKey) throw new IOException("ini write");
    }

    public void WriteSetupString(string key, string value) => Events.Add($"ini-string:{key}:{value}");
    public void RebuildCustomItemPropertyConfig()
    {
        Events.Add("rebuild");
        if (BumpCrcOnRebuild) _customPropertyConfigCrc++;
    }

    public void SendCustomItemPropertyConfig() => Events.Add("send");
    public void SaveCustomItemPropertyTextVariableList() { }
    public void SendCustomItemPropertyTextVariableList() { }
}
