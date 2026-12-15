using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

string root = Path.Combine(Path.GetTempPath(), "wave28-custom-magic-bool-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var host = new Host(root);
    var config = new CustomMagicConfig("MagicA", 1001, false, root);
    host.Configs.Add(config);
    var editor = new CustomMagicEditorSession(host);
    editor.SelectConfig(config);

    CheckLegacyBoolean(editor, config, "ClientConfig", "MagicLock");
    CheckLegacyBoolean(editor, config, "ServerConfig", "NeedItemUseBagItem");
    CheckLegacyBoolean(editor, config, "Additionals", "Checked1");
    CheckLegacyBoolean(editor, config, "Additionals", "BreakHumDefense");
    CheckLegacyBoolean(editor, config, "Additionals", "AttackSub_E_BlastHit");
    CheckLegacyBoolean(editor, config, "Protect", "ProtectAddAC");

    config.Ini.SetInteger("ServerConfig", "UseInterval", 0);
    editor.SelectSection("ServerConfig");
    editor.SetValue("UseInterval", "125");
    Check(config.Ini.GetInteger("ServerConfig", "UseInterval") == 125, "integer-valued INI keys remain integers");
    Console.WriteLine("Wave28 custom-magic legacy boolean checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static void CheckLegacyBoolean(CustomMagicEditorSession editor, CustomMagicConfig config, string section, string key)
{
    config.Ini.SetString(section, key, "0");
    editor.SelectSection(section);
    editor.SetValue(key, "True");
    Check(config.Ini.GetBoolean(section, key), $"legacy numeric value for {section}/{key} accepts a boolean edit");
    editor.SelectSection(section);
    editor.SetValue(key, "False");
    Check(!config.Ini.GetBoolean(section, key), $"legacy numeric value for {section}/{key} accepts false");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host(string root) : ICustomMagicEditorHost
{
    public List<CustomMagicConfig> Configs { get; } = [];
    public bool SendCustomMagicConfig { get; set; }
    public void PersistSendCustomMagicConfig(bool value) { }
    public string LastClientConfigFileName => Path.Combine(root, "custom-magic.dat");
    public void RestoreApplicationDirectory() { }
    public void PersistClientConfigFileName(string fileName) { }
    public IClientCustomMagicConfigCodec ClientConfigCodec { get; } = new Codec();
    public LegacyBufferCrc ClientConfigCrc { get; } = _ => 0;
    public void RebuildCustomMagicListText() { }
    public void ResetMagicCooldownList() { }
    public void SendServerConfig() { }
    public IReadOnlyList<CustomMagicConfig> GetCustomMagicConfigsSnapshot() => Configs.ToArray();
}

sealed class Codec : IClientCustomMagicConfigCodec
{
    public int RecordSize => 1;
    public byte[] Encode(ClientMagicConfigRecord record) => [(byte)record.MagicId];
}
