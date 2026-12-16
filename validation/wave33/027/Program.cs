using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = AppContext.BaseDirectory;
string pascal = File.ReadAllText(Path.Combine(root, "uCustomMonsterUtils.pas"));
string records = File.ReadAllText(Path.Combine(root, "Grobal2.pas"));
string config = File.ReadAllText(Path.Combine(root, "M2Server.cfg"));
Check(config.Contains("-$R-", StringComparison.Ordinal), "Delphi project disables range checking");
Check(pascal.Contains("ClientAction.PlayCount := IniFile.ReadInteger", StringComparison.Ordinal),
    "INI integer is assigned directly to the packed Word action field");
Check(pascal.Contains("ClientAttackConfig.Fly_LightRange := IniFile.ReadInteger", StringComparison.Ordinal),
    "INI integer is assigned directly to the packed Byte field");
Check(records.Contains("PlayCount: Word;", StringComparison.Ordinal) &&
      records.Contains("Fly_LightRange: Byte;", StringComparison.Ordinal) &&
      records.Contains("ActionFile: SmallInt;", StringComparison.Ordinal),
    "the packed record widths are source-anchored");

var settings = new CustomMonsterConfig("narrowing", 0, 0);
settings.Settings.WriteInt32("ActStand", "ActionFile", -32769);
settings.Settings.WriteInt32("ActStand", "PlayCount", 65536);
settings.Settings.WriteInt32("ClientAttack0", "Fly_LightRange", 256);

using var stream = new MemoryStream();
using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
    new MonsterClientConfigCodec(Encoding.ASCII).Write(writer, settings);

ReadOnlySpan<byte> bytes = stream.ToArray();
const int actionsOffset = 2 + 4 + (8 * sizeof(int)) + (11 * 31);
const int clientAttackOffset = actionsOffset + (12 * 20);
Check(BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(actionsOffset + 1, sizeof(short))) == short.MaxValue,
    "SmallInt assignment preserves the low 16 bits");
Check(BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(actionsOffset + 5, sizeof(ushort))) == 0,
    "Word assignment preserves the low 16 bits");
Check(bytes[clientAttackOffset + 13] == 0,
    "Byte assignment preserves the low 8 bits");

Console.WriteLine("Custom monster packed-field unchecked narrowing checks passed.");
