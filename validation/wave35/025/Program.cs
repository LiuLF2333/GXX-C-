using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomNpcUtils.pas"));
string records = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
string cfg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(records.Contains("Enabled: LongBool;", StringComparison.Ordinal) &&
      pas.Contains("MS.Write(ClientConfig, SizeOf(ClientConfig))", StringComparison.Ordinal),
    "Delphi writes the record with a LongBool directional field as raw bytes");
Check(cfg.Contains("-$Z1", StringComparison.Ordinal) && cfg.Contains("-$R-", StringComparison.Ordinal),
    "the active Delphi project uses byte enums and disabled range checks");

string root = Path.Combine(Path.GetTempPath(), "wave35-customnpc-longbool-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var env = new TestEnvironment(root + Path.DirectorySeparatorChar);
    var config = new CustomNpcConfig(7, env);
    config.Directions[1].Enabled = false;
    byte[] record = CustomNpcConfig.EncodeClientConfigRecord(config.ToClientConfig());
    int firstAction = 4 + CustomNpcConfig.PackedBaseConfigSize;
    Check(BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(firstAction)) == -1,
        "enabled action LongBool serializes as Delphi True (-1)");
    Check(BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(firstAction + CustomNpcConfig.PackedDirectionActionSize)) == -1,
        "enabled direction sorting preserves the Delphi LongBool representation");
    int lastAction = firstAction + 7 * CustomNpcConfig.PackedDirectionActionSize;
    Check(BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(lastAction)) == 0,
        "disabled action LongBool serializes as Delphi False (0)");
    Console.WriteLine("Custom NPC LongBool Delphi byte checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

sealed class TestEnvironment(string directory) : ICustomNpcConfigEnvironment
{
    public string SmartNpcDirectory { get; } = directory;
    public Encoding LegacyEncoding { get; } = Encoding.Latin1;
}
