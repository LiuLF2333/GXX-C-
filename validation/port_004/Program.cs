using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.Launcher;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var record = ClientParamCodec.Serialize(new ClientLaunchParameters
{
    WindowHandle = 0x12345678,
    GameLoginFileName = "Client.exe",
    ServerCaption = "沉默世界",
    ServerAddress = "127.0.0.1",
    ServerPort = 7000,
    MaxClientCount = 30,
    ScreenWidth = 1920,
    ScreenHeight = 1080,
    WindowMode = false,
    VSync = true,
    Version = ClientVersion.MirNewUi205,
    ClientDataFile = "ClientData.dat"
});
Check(record.Length == 3333, "Packed Delphi record must be exactly 3333 bytes.");
Check(BinaryPrimitives.ReadUInt32LittleEndian(record) == 0x12345678, "Handle offset/endianness mismatch.");
Check(record[4] == 10 && Encoding.GetEncoding(936).GetString(record.AsSpan(5, 10)) == "Client.exe", "ShortString packing mismatch.");
Check(BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(462)) == 7000, "Port field offset mismatch.");
Check(record[2936] == 30 && BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(2937)) == 1920, "Display fields offset mismatch.");
Check(record[2945] == 5, "Version enum offset mismatch.");
Check(record[3020] == 14, "ClientDataFile shortstring offset mismatch.");

string ini = Path.Combine(Path.GetTempPath(), "launcher-hex-" + Guid.NewGuid().ToString("N") + ".ini");
File.WriteAllText(ini, "[Login]\nPort=$1388\nMaxClient=$0A\n");
var loaded = new WindowsLauncherHost(ini).LoadSettings(new LauncherSettings());
Check(loaded.Port == "5000" && loaded.MaxClient == "10", "launcher INI preserves Delphi dollar-hex integer parsing");
File.Delete(ini);

var codec = new LegacyLauncherPayloadCodec(() => 7);
var random = codec.CreateRandomKey();
Check(random.Value == 0x07070707 && random.DesKey.Length == 4, "Legacy key composition mismatch.");
string encryptedKey = codec.EncodeRandomKey(random.Value);
string encryptedRecord = codec.EncodeClientParameters(record, random.DesKey);
Check(encryptedKey.Length > 0 && encryptedRecord.Length > 0, "Legacy command-line payloads must be populated.");
byte[] keyCipher = Base64.Decode(EDcode.DecodeString(Encoding.ASCII.GetBytes(encryptedKey)));
string recoveredKey = Encoding.ASCII.GetString(DesUtils.DecryptDes_New(keyCipher, "3230393649"));
Check(recoveredKey == random.Value.ToString(), "The first argument must decode to the generated random value.");
byte[] recordCipher = Base64.Decode(EDcode.DecodeString(Encoding.ASCII.GetBytes(encryptedRecord)));
byte[] compressed = UnitDes.DecryptDes(recordCipher, random.DesKey);
byte[] recoveredRecord = EDcode.ZLibDecompressBuffer(compressed);
Check(recoveredRecord.SequenceEqual(record), "The second argument must round-trip to the packed client record.");
Console.WriteLine($"OK: packed bytes={record.Length}, key chars={encryptedKey.Length}, record chars={encryptedRecord.Length}");
