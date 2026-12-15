using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

var root = Path.Combine(Path.GetTempPath(), "port071_" + Guid.NewGuid().ToString("N"));
var host = new Host(root);
var config1 = new CustomMagicConfig("MagicA", 1001, false, Path.Combine(root, "configs"));
var config2 = new CustomMagicConfig("MagicB", 1002, true, Path.Combine(root, "configs"));
config1.Ini.SetBoolean("ServerConfig", "DisableInSafeZone", false);
config1.Ini.SetInteger("ServerConfig", "UseInterval", 0);
config1.Ini.SetString("ServerConfig", "FailMsg", "old");
host.Configs.Add(config1);
host.Configs.Add(config2);
var editor = new CustomMagicEditorSession(host);
Assert(editor.Configs.Count == 2, "snapshot count");
editor.SelectConfig(config1);
Assert(editor.GetSections().Contains("ServerConfig"), "sections");
editor.SelectSection("ServerConfig");
editor.SetValue("DisableInSafeZone", "True");
editor.SetValue("UseInterval", "150");
editor.SetValue("FailMsg", "blocked");
Assert(config1.IsChanged && editor.HasChanges, "dirty tracking");
Assert(config1.GetBoolean("ServerConfig", "DisableInSafeZone"), "bool value");
Assert(config1.GetInteger("ServerConfig", "UseInterval") == 150, "integer value");
Assert(config1.GetString("ServerConfig", "FailMsg") == "blocked", "string value");
Throws<FormatException>(() => editor.SetValue("UseInterval", "x"));
Throws<ArgumentOutOfRangeException>(() => editor.SelectSection("missing"));
Assert(editor.Save() == 1, "only dirty config saved");
Assert(File.Exists(config1.IniFilePath), "ini persisted");
Assert(!config1.IsChanged && !editor.HasChanges, "dirty reset");
Assert(host.Calls.SequenceEqual(new[] { "rebuild", "cooldowns", "server" }), "save side-effect order");
editor.SetSendCustomMagicConfig(true);
Assert(host.SendCustomMagicConfig && host.PersistedSend, "send setting persisted");
var output = Path.Combine(root, "export", "client.dat");
editor.ExportClientConfigs(output);
Assert(File.Exists(output) && new FileInfo(output).Length == 28 + 2 * 4, "client export framing");
Assert(host.PersistedFile == output, "export path persisted");
Directory.Delete(root, true);
Console.WriteLine("Custom magic editor behavior checks passed.");

static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception("Expected " + typeof(T).Name); }

sealed class Host(string root) : ICustomMagicEditorHost
{
    public List<CustomMagicConfig> Configs { get; } = new();
    public List<string> Calls { get; } = new();
    public bool SendCustomMagicConfig { get; set; }
    public bool PersistedSend { get; private set; }
    public string? PersistedFile { get; private set; }
    public IReadOnlyList<CustomMagicConfig> GetCustomMagicConfigsSnapshot() => Configs.ToArray();
    public void PersistSendCustomMagicConfig(bool value) => PersistedSend = value;
    public string LastClientConfigFileName => Path.Combine(root, "old.dat");
    public void RestoreApplicationDirectory() { }
    public void PersistClientConfigFileName(string fileName) => PersistedFile = fileName;
    public IClientCustomMagicConfigCodec ClientConfigCodec { get; } = new Codec();
    public LegacyBufferCrc ClientConfigCrc { get; } = _ => 0x12345678;
    public void RebuildCustomMagicListText() => Calls.Add("rebuild");
    public void ResetMagicCooldownList() => Calls.Add("cooldowns");
    public void SendServerConfig() => Calls.Add("server");
}
sealed class Codec : IClientCustomMagicConfigCodec
{
    public int RecordSize => 4;
    public byte[] Encode(ClientMagicConfigRecord record) => new byte[] { (byte)record.MagicId, (byte)(record.MagicId >> 8), 0xAA, 0x55 };
}

