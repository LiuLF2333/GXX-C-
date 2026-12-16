using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomNpc.pas"));
Check(pas.Contains("chkSendCustomNPCConfig.Checked := g_Config.boSendCustomNpcConfig", StringComparison.Ordinal),
    "Delphi Open copies the existing setting into the checkbox");
Check(pas.Contains("procedure TFrmCustomNpc.chkSendCustomNPCConfigClick", StringComparison.Ordinal),
    "Delphi persists user clicks through a click handler");

var services = new FakeServices { SendCustomNpcConfig = true };
using var form = new FrmCustomNpc(services);
var checkbox = (CheckBox)(form.GetType().GetField("_sendConfig", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!);
form.Open();
Check(checkbox.Checked, "Open reflects the current setting");
Check(services.BoolWrites == 0, "programmatic Open assignment does not invoke the Delphi OnClick persistence action");

checkbox.Checked = false;
Check(!services.SendCustomNpcConfig && services.BoolWrites == 1 && services.LastBoolKey == "SendCustomNpcConfig" && !services.LastBoolValue,
    "a user-like checkbox state change persists through the managed change handler");
Console.WriteLine("Custom NPC checkbox initialization and user-change checks passed.");

sealed class FakeServices : ICustomNpcEditorServices
{
    public object NpcListSyncRoot { get; } = new();
    public IReadOnlyList<CustomNpcEditorConfig> CustomNpcs { get; } = Array.Empty<CustomNpcEditorConfig>();
    public IReadOnlyList<string> EffectImageNames { get; } = Array.Empty<string>();
    public bool SendCustomNpcConfig { get; set; }
    public int CustomNpcMoveTime { get; set; } = 200;
    public string CustomNpcClientConfigFileName { get; set; } = string.Empty;
    public string ApplicationDirectory { get; } = AppContext.BaseDirectory;
    public bool MultiThreadRun => false;
    public int BoolWrites { get; private set; }
    public string? LastBoolKey { get; private set; }
    public bool LastBoolValue { get; private set; }
    public void WriteSetupBool(string key, bool value) { BoolWrites++; LastBoolKey = key; LastBoolValue = value; }
    public void WriteSetupInteger(string key, int value) { }
    public void WriteSetupString(string key, string value) { }
    public void SaveNpcToIni(CustomNpcEditorConfig config) { }
    public void RebuildCompressedNpcList(IReadOnlyList<NpcClientConfig> enabledDirectionsFirst) { }
    public void SaveClientConfigs(IReadOnlyList<CustomNpcEditorConfig> configs, string fileName) { }
}
