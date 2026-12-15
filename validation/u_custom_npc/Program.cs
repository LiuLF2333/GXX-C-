using System.Buffers.Binary;
using System.Text;
using System.IO.Compression;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.Common;

var dirPrefix = Path.Combine(Path.GetTempPath(), "custom_npc_port_check");
var dir = dirPrefix + Path.DirectorySeparatorChar;
Directory.CreateDirectory(dir);
var env = new EnvironmentAdapter(dir);
var npc = new CustomNpcConfig(0x1234, env);
if (npc.IniFilePath != dir + "4660.ini") throw new Exception("INI path did not preserve the configured directory prefix");
var noSeparatorNpc = new CustomNpcConfig(0x1234, new EnvironmentAdapter(dirPrefix));
if (noSeparatorNpc.IniFilePath != dirPrefix + "4660.ini") throw new Exception("INI path inserted a separator that Delphi does not add");
npc.BaseConfig.HpBackgroundOffsetX = -3;
npc.BaseConfig.DrawOrder = CustomNpcDrawOrder.EffectCharacterKeep;
npc.Directions[0].Enabled = false;
npc.Directions[1].StandIndex = 321;
npc.SaveToIniFile();
var iniText = File.ReadAllText(npc.IniFilePath, env.LegacyEncoding)
    .Replace("[BaseConfig]", "[  BaseConfig  ]", StringComparison.Ordinal)
    .Replace("HPBgOffsetX=-3", " HPBgOffsetX =   -41  ", StringComparison.Ordinal)
    .Replace("StdIndex=321", " StdIndex =   456  ", StringComparison.Ordinal);
File.WriteAllText(npc.IniFilePath, iniText, env.LegacyEncoding);
var loaded = new CustomNpcConfig(0x1234, env);
if (loaded.BaseConfig.HpBackgroundOffsetX != -41 || loaded.BaseConfig.DrawOrder != CustomNpcDrawOrder.EffectCharacterKeep ||
    loaded.Directions[0].Enabled || loaded.Directions[1].StandIndex != 456)
    throw new Exception("padded Delphi INI section/key/value parsing failed");
var file = CustomNpcConfig.BuildClientConfigFile(new[] { loaded });
if (CustomNpcConfig.PackedClientRecordSize != 290 || file.Length != 318) throw new Exception("record/file length mismatch");
if (BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(0)) != 0x817C ||
    BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(16)) != 1 ||
    BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(20)) != 290) throw new Exception("header mismatch");
if (CheckUnit.Crc32(file.AsSpan(28)) != BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(24))) throw new Exception("CRC mismatch");
using (var zipped = new MemoryStream(CustomNpcConfig.CompressClientConfigRecords(new[] { loaded })))
using (var zlib = new ZLibStream(zipped, CompressionMode.Decompress))
using (var unpacked = new MemoryStream())
{
    zlib.CopyTo(unpacked);
    if (!unpacked.ToArray().AsSpan().SequenceEqual(file.AsSpan(28))) throw new Exception("compressed LocalDB payload mismatch");
}
var record = file.AsSpan(28);
if (BinaryPrimitives.ReadUInt16LittleEndian(record) != 0x1234 || BinaryPrimitives.ReadUInt16LittleEndian(record[2..]) != 7)
    throw new Exception("appearance/enabled count mismatch");
Console.WriteLine($"PASS record={CustomNpcConfig.PackedClientRecordSize}, file={file.Length}, enabled={BinaryPrimitives.ReadUInt16LittleEndian(record[2..])}");

sealed class EnvironmentAdapter(string directory) : ICustomNpcConfigEnvironment
{
    public string SmartNpcDirectory { get; } = directory;
    public Encoding LegacyEncoding { get; } = Encoding.Latin1;
}
