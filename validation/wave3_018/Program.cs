using System.Buffers.Binary;
using GameOfGeeM2.CSharp.MakeGameLogin;

ApplicationConfiguration.Initialize();

using var source = new LoginSkinData();
Assert(source.Data.Length == LoginSkinData.InstanceSize, "skin instance size");
Assert(source.GetByte(4) == 1, "default version flag");
Assert(source.GetInt32(0x677) == 0x004080FF && source.GetInt32(0x67B) == 0x0000FF00 && source.GetInt32(0x67F) == 0xFF,
    "default status colors");
Assert(source.GetInt32(5) == 0x395 && source.GetInt32(5 + 22 * 0x37 + 12) == 0x29, "default geometry records");
Assert(source.GetStream(0x6F4).Length == 0 && source.GetStream(0x7F4).Length == 0, "all default stream slots allocated");

// Fill every image slot with distinct bytes so ordering/stride errors are visible.
int sequence = 1;
foreach (int offset in new[] { 0x6F4 }
    .Concat(Enumerable.Range(0, 11).SelectMany(i => new[] { 0x708 + 16 * i, 0x70C + 16 * i, 0x710 + 16 * i, 0x714 + 16 * i }))
    .Concat(new[] { 0x6F8, 0x6FC, 0x700, 0x704, 0x7E8, 0x7EC, 0x7F0, 0x7F4 }))
{
    byte[] bytes = [(byte)sequence, (byte)(sequence + 1), 0x00, 0xFF];
    MemoryStream stream = source.GetStream(offset);
    stream.Write(bytes);
    stream.Position = 0;
    sequence += 3;
}
source.MarqueeType = "png";
source.SetInt32(0x6C3, unchecked((int)0xA1B2C3D4));
source.SetByte(0x7B8, 4);
source.SetByte(0x7E7, 2);

byte[] file = LoginSkinFile.Save(source);
Assert(file.Length > 28, "file has payload");
Assert(file.AsSpan(0, 16).SequenceEqual(new byte[] { 0x40,0xDB,0xAE,0xE6,0x70,0x43,0xF9,0x4B,0x96,0xD5,0x45,0x7D,0x91,0xAC,0x87,0x36 }), "skin GUID");
Assert(BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(16, 4)) == 5, "skin format version");
Assert(BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(20, 4)) == file.Length - 28, "payload length field");
Assert(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(24, 4)) == ReferenceCrc(file.AsSpan(28)), "payload CRC field");
Assert(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file)) ==
    "FA2E132302BA42D2C3BBD70405455ABCE847E5FF7A4735DE5D4C2232C977E156", "full file fixed vector");
Assert(LoginSkinFile.Crc32("123456789"u8) == ReferenceCrc("123456789"u8), "CRC fixed vector");

using var restored = new LoginSkinData();
Assert(LoginSkinFile.TryLoad(file, restored), "valid skin file loads");
Assert(restored.MarqueeType == "png", "marquee type roundtrip");
Assert(restored.GetInt32(0x6C3) == unchecked((int)0xA1B2C3D4), "fixed section roundtrip");
Assert(restored.GetByte(0x7B8) == 4 && restored.GetByte(0x7E7) == 2, "image type blocks roundtrip");
foreach (int offset in LoginSkinData.AllStreamOffsets)
    Assert(source.GetStream(offset).ToArray().SequenceEqual(restored.GetStream(offset).ToArray()), $"image stream @{offset:X}");

byte[] badCrc = file.ToArray();
badCrc[24] ^= 1;
using var badCrcTarget = new LoginSkinData();
using var truncatedTarget = new LoginSkinData();
using var badGuidTarget = new LoginSkinData();
Assert(!LoginSkinFile.TryLoad(badCrc, badCrcTarget), "bad CRC rejected");
Assert(!LoginSkinFile.TryLoad(file.AsSpan(0, file.Length - 1), truncatedTarget), "truncated file rejected");
byte[] badGuid = file.ToArray();
badGuid[0] ^= 0x80;
Assert(!LoginSkinFile.TryLoad(badGuid, badGuidTarget), "bad GUID rejected");

string tempDirectory = Path.Combine(Path.GetTempPath(), "wave3_018_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDirectory);
try
{
    string inputPath = Path.Combine(tempDirectory, "input.v8skin");
    string requestedSavePath = Path.Combine(tempDirectory, "output.any");
    File.WriteAllBytes(inputPath, file);
    var host = new TestHost { OpenPath = inputPath, SavePath = requestedSavePath };
using var form = new TFrmLoginSkin(host, restored);
    Assert(form.Text == "FrmLoginSkin" && form.ClientSize.Width == 1184 && form.ClientSize.Height == 790 && form.btnOpen.Text == "打开" && form.btnSaveAs.Text == "另存为", "DFM form shell and actions");
    form.btnOpenClick(form.btnOpen, EventArgs.Empty);
    Assert(host.Applied, "open flow applies loaded skin through host adapter");
    form.btnSaveAsClick(form.btnSaveAs, EventArgs.Empty);
    string outputPath = Path.ChangeExtension(requestedSavePath, ".gxxskin");
    Assert(File.Exists(outputPath) && LoginSkinFile.TryLoadFile(outputPath, restored), "save flow enforces .gxxskin extension and writes valid file");
}
finally
{
    Directory.Delete(tempDirectory, recursive: true);
}
Console.WriteLine("wave3_018 login skin vectors and roundtrip passed.");

static uint ReferenceCrc(ReadOnlySpan<byte> data)
{
    if (data.IsEmpty) return 0;
    uint crc = 0x24399977;
    foreach (byte item in data)
    {
        crc ^= item;
        for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
    }
    return crc ^ 0xFFFFFFFF;
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

sealed class TestHost : ILoginSkinHost
{
    public string? OpenPath { get; set; }
    public string? SavePath { get; set; }
    public bool Applied { get; private set; }
    public string? ChooseOpenSkin(string filter, string title) => OpenPath;
    public string? ChooseSaveSkin(string filter, string title, string defaultExtension) => SavePath;
    public void ApplySkinData(LoginSkinData skin) => Applied = true;
    public void CaptureSkinData(LoginSkinData skin) { }
    public void ShowInformation(string message, string title) { }
    public byte[]? LoadSkinResource(string resourceName) => null;
    public Control? CreateEditorSurface(TFrmLoginSkin form, LoginSkinData skin) => null;
}
