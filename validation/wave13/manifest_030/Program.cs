using System.Buffers.Binary;
using System.IO.Compression;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.Launcher;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using ReferenceDes = GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.UnitDes;
using LauncherDes = GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.UnitDes;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

CheckHashVectors();
CheckDesAgainstIndependentPort();
CheckCompressionContracts();
CheckLauncherRecordAndPayload();
await CheckLauncherConfigForm();
Console.WriteLine("Wave13 manifest 030 checks passed.");

static void CheckHashVectors()
{
    Bytes(Convert.FromHexString("DA39A3EE5E6B4B0D3255BFEF95601890AFD80709"), UnitHash.Hash(Array.Empty<byte>()), "SHA-1 empty");
    Bytes(Convert.FromHexString("A9993E364706816ABA3E25717850C26C9CD0D89D"), UnitHash.Hash("abc"u8), "SHA-1 short");
    Bytes(Convert.FromHexString("2FD4E1C67A2D28FCED849EE1BB76E7391B93EB12"),
        UnitHash.Hash("The quick brown fox jumps over the lazy dog"u8), "SHA-1 full block");
    byte[] longInput = Enumerable.Range(0, 4097).Select(i => (byte)(i * 37)).ToArray();
    Bytes(SHA1.HashData(longInput), UnitHash.Hash(longInput), "SHA-1 multiple blocks");

    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    Encoding ansi = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
    Bytes(UnitHash.Hash(ansi.GetBytes("传奇登录器")), UnitHash.Hash("传奇登录器"), "ANSI string hash");

    Span<byte> digest = stackalloc byte[24];
    digest.Fill(0xCC);
    UnitHash.Hash("abc"u8, digest);
    Bytes(Convert.FromHexString("A9993E364706816ABA3E25717850C26C9CD0D89D"), digest[..20], "digest span");
    Check(digest[20..].IndexOfAnyExcept((byte)0xCC) < 0, "hash must not write past its 20-byte digest");
    Equal(0x78563412u, UnitHash.SwapDWord(0x12345678), "SwapDWord");
    Equal((ushort)0x2470, UnitHash.LRot16(0x8123, 5), "LRot16");
    Equal((ushort)0x1C09, UnitHash.RRot16(0x8123, 5), "RRot16");
    Equal(BitOperations.RotateLeft(0x81234567u, 11), UnitHash.LRot32(0x81234567, 11), "LRot32");
    Equal(BitOperations.RotateRight(0x81234567u, 11), UnitHash.RRot32(0x81234567, 11), "RRot32");

    byte[] left = [0x00, 0xFF, 0x55];
    UnitHash.XorBlock(left, [0xFF, 0x0F, 0x55], left.Length);
    Bytes([0xFF, 0xF0, 0x00], left, "XorBlock");
    UnitHash.XorBlock(left, [0x01], 0);
    UnitHash.XorBlock(left, [0x01], -1);
    Bytes([0xFF, 0xF0, 0x00], left, "nonpositive XorBlock is a no-op");
    Check(UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 1), "CompareMemory prefix");
    Check(!UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 2), "CompareMemory mismatch");
    Check(UnitHash.CompareMemory([], [], 0) && UnitHash.CompareMemory([], [], -1), "nonpositive CompareMemory is true");
}

static void CheckDesAgainstIndependentPort()
{
    byte[][] keys = [Encoding.ASCII.GetBytes("3230393649"), Encoding.ASCII.GetBytes("-1064573647"), [], Enumerable.Range(0, 64).Select(i => (byte)i).ToArray()];
    int[] lengths = [0, 1, 7, 8, 19, 20, 21, 39, 40, 41, 79, 121];
    foreach (byte[] key in keys)
    foreach (int length in lengths)
    {
        byte[] input = Enumerable.Range(0, length).Select(i => (byte)(i * 29 + length)).ToArray();
        byte[] referenceCipher = ReferenceDes.EncryptDes(input, key);
        byte[] candidateCipher = LauncherDes.EncryptDes(input, key);
        Bytes(referenceCipher, candidateCipher, $"DES encrypt key={Convert.ToHexString(key)} length={length}");
        Bytes(input, LauncherDes.DecryptDes(referenceCipher, key), $"DES decrypt length={length}");
        Bytes(input, ReferenceDes.DecryptDes(candidateCipher, key), $"reference decrypt length={length}");

        foreach (KeyVariant variant in Enum.GetValues<KeyVariant>())
            CheckKeySetupAndCbc(key, input, variant);
    }

    CheckTripleCbc();
    CheckHexAndTextWrappers();
}

static void CheckKeySetupAndCbc(byte[] key, byte[] input, KeyVariant variant)
{
    byte[] candidateChain = Enumerable.Repeat((byte)0xA5, 24).ToArray();
    byte[] referenceChain = Enumerable.Repeat((byte)0xA5, 24).ToArray();
    Span<uint> candidateKeyData = stackalloc uint[34];
    candidateKeyData.Fill(0xDEADBEEF);
    switch (variant)
    {
        case KeyVariant.Default: LauncherDes.GetKeyData(key, candidateChain, candidateKeyData); break;
        case KeyVariant.Pak: LauncherDes.GetKeyDataPak(key, candidateChain, candidateKeyData); break;
        case KeyVariant.Pak2: LauncherDes.GetKeyDataPak2(key, candidateChain, candidateKeyData); break;
    }
    ReferenceDes.KeyData referenceKey = variant switch
    {
        KeyVariant.Default => ReferenceDes.GetKeyData(key, referenceChain),
        KeyVariant.Pak => ReferenceDes.GetKeyDataPak(key, referenceChain),
        _ => ReferenceDes.GetKeyDataPak2(key, referenceChain)
    };
    Bytes(referenceChain, candidateChain, $"{variant} initial CBC chain");
    Equal((byte)0xA5, candidateChain[20], $"{variant} preserves chain tail");
    Check(candidateKeyData[32] == 0xDEADBEEF && candidateKeyData[33] == 0xDEADBEEF,
        $"{variant} key setup writes exactly one 32-word schedule");

    byte[] actual = Enumerable.Repeat((byte)0xCC, input.Length + 5).ToArray();
    byte[] expected = Enumerable.Repeat((byte)0xCC, input.Length + 5).ToArray();
    LauncherDes.EncryptCBC(input, actual, candidateChain, candidateKeyData);
    ReferenceDes.EncryptCBC(input, expected, input.Length, referenceChain, referenceKey);
    Bytes(expected, actual, $"{variant} CBC encryption and output tail");
    Bytes(referenceChain, candidateChain, $"{variant} CBC encryption final chain");

    candidateChain = Enumerable.Repeat((byte)0xA5, 24).ToArray();
    referenceChain = Enumerable.Repeat((byte)0xA5, 24).ToArray();
    switch (variant)
    {
        case KeyVariant.Default: LauncherDes.GetKeyData(key, candidateChain, candidateKeyData); break;
        case KeyVariant.Pak: LauncherDes.GetKeyDataPak(key, candidateChain, candidateKeyData); break;
        case KeyVariant.Pak2: LauncherDes.GetKeyDataPak2(key, candidateChain, candidateKeyData); break;
    }
    referenceKey = variant switch
    {
        KeyVariant.Default => ReferenceDes.GetKeyData(key, referenceChain),
        KeyVariant.Pak => ReferenceDes.GetKeyDataPak(key, referenceChain),
        _ => ReferenceDes.GetKeyDataPak2(key, referenceChain)
    };
    Array.Fill(actual, (byte)0xCC);
    Array.Fill(expected, (byte)0xCC);
    ReferenceDes.EncryptCBC(input, expected, input.Length, referenceChain, referenceKey);
    LauncherDes.DecryptCBC(expected.AsSpan(0, input.Length), actual, candidateChain, candidateKeyData);
    Bytes(input, actual.AsSpan(0, input.Length), $"{variant} CBC decryption");
    byte[] referencePlain = new byte[input.Length];
    referenceChain = Enumerable.Repeat((byte)0xA5, 24).ToArray();
    referenceKey = variant switch
    {
        KeyVariant.Default => ReferenceDes.GetKeyData(key, referenceChain),
        KeyVariant.Pak => ReferenceDes.GetKeyDataPak(key, referenceChain),
        _ => ReferenceDes.GetKeyDataPak2(key, referenceChain)
    };
    ReferenceDes.DecryptCBC(expected, referencePlain, input.Length, referenceChain, referenceKey);
    Bytes(input, referencePlain, $"{variant} reference CBC decryption");
    Bytes(referenceChain, candidateChain, $"{variant} CBC decryption final chain");
}

static void CheckTripleCbc()
{
    byte[][] keys = [Encoding.ASCII.GetBytes("first key"), Encoding.ASCII.GetBytes("second key"), Encoding.ASCII.GetBytes("third key")];
    Span<uint> schedules = stackalloc uint[96];
    var referenceSchedules = keys.Select(key => ReferenceDes.GetKeyData(key, new byte[20])).ToArray();
    for (int index = 0; index < keys.Length; index++)
    {
        Span<uint> schedule = schedules.Slice(index * 32, 32);
        LauncherDes.GetKeyData(keys[index], new byte[20], schedule);
    }

    foreach (int length in new[] { 0, 1, 19, 20, 21, 40, 61 })
    {
        byte[] input = Enumerable.Range(0, length).Select(i => (byte)(255 - i * 7)).ToArray();
        byte[] candidateChain = Enumerable.Range(0, 20).Select(i => (byte)(i * 3 + 1)).ToArray();
        byte[] referenceChain = candidateChain.ToArray();
        byte[] actual = new byte[length];
        byte[] expected = new byte[length];
        var referenceKey3 = new ReferenceDes.KeyData3(
            referenceSchedules[0].Key, referenceSchedules[1].Key, referenceSchedules[2].Key);
        LauncherDes.EncryptCBC3(input, actual, candidateChain, schedules);
        ReferenceDes.EncryptCBC3(input, expected, length, referenceChain, referenceKey3);
        Bytes(expected, actual, $"CBC3 encryption length={length}");
        Bytes(referenceChain, candidateChain, $"CBC3 final chain length={length}");

        candidateChain = Enumerable.Range(0, 20).Select(i => (byte)(i * 3 + 1)).ToArray();
        referenceChain = candidateChain.ToArray();
        byte[] decrypted = new byte[length];
        LauncherDes.DecryptCBC3(expected, decrypted, candidateChain, schedules);
        Bytes(input, decrypted, $"CBC3 decryption length={length}");
        byte[] referenceDecrypted = new byte[length];
        ReferenceDes.DecryptCBC3(expected, referenceDecrypted, length, referenceChain, referenceKey3);
        Bytes(input, referenceDecrypted, $"reference CBC3 decryption length={length}");
        Bytes(referenceChain, candidateChain, $"CBC3 decrypt final chain length={length}");

        byte[] aliased = input.ToArray();
        candidateChain = Enumerable.Range(0, 20).Select(i => (byte)(i * 3 + 1)).ToArray();
        LauncherDes.EncryptCBC3(aliased, aliased, candidateChain, schedules);
        Bytes(expected, aliased, $"CBC3 in-place encryption length={length}");
    }
}

static void CheckHexAndTextWrappers()
{
    const string key = "3230393649";
    const string text = "launcher cipher fixture";
    string hex = LauncherDes.EncryStringHex(text, key);
    Equal(Convert.ToHexString(LauncherDes.EncryptDes(Encoding.Default.GetBytes(text), Encoding.Default.GetBytes(key))).ToLowerInvariant(), hex,
        "hex encoding wrapper");
    Equal(text, LauncherDes.DecryStringHex(hex, key), "hex decrypt wrapper");
    Equal(text, LauncherDes.DecryptStrDes(LauncherDes.EncryptStrDes(text, key), key), "string DES wrapper");
    byte[] ansiText = Encoding.Default.GetBytes(text);
    string binaryInput = Encoding.Default.GetString(ansiText);
    byte[] expectedCipher = LauncherDes.EncryptDes(Encoding.Default.GetBytes(binaryInput), Encoding.Default.GetBytes(key));
    Equal(Convert.ToHexString(expectedCipher).ToLowerInvariant(), LauncherDes.EncryStringHex(binaryInput, key),
        "hex wrapper preserves ciphertext bytes through invalid ANSI sequences");
    Equal(LauncherDes.DecryptStrDes(new string('\0', 3), key), LauncherDes.DecryStringHex("not-hex", key),
        "legacy hex decoder treats invalid nibbles as zero and drops an odd nibble");
}

static void CheckCompressionContracts()
{
    byte[][] fixtures = [[], [0x7F], Encoding.UTF8.GetBytes("ClientData.dat compatibility"), Enumerable.Range(0, 4097).Select(i => (byte)(i * 11)).ToArray()];
    foreach (byte[] input in fixtures)
    {
        byte[] compressed = ZLibEx.Compress(input);
        Bytes(input, ZLibEx.Decompress(compressed), $"zlib roundtrip length={input.Length}");
        Bytes(input, Inflate(compressed, raw: false), "standard zlib can read managed output");
        Bytes(input, ZLibEx.Decompress(Deflate(input)), "managed zlib reads standard output");
        Bytes(input, ZLibEx.DecompressEx(ZLibEx.CompressEx(input)), "length-prefixed byte buffer");
        Equal(input.Length, BinaryPrimitives.ReadInt32LittleEndian(ZLibEx.CompressEx(input)), "length header little endian");
        byte[] output = new byte[input.Length + 4];
        output.AsSpan().Fill(0xCC);
        int written = ZLibEx.DecompressToUserBuffer(compressed, output);
        Equal(input.Length, written, "decompression user-buffer byte count");
        Bytes(input, output.AsSpan(0, written), "decompression user-buffer content");
        Check(output.AsSpan(written).IndexOfAnyExcept((byte)0xCC) < 0, "decompress user-buffer tail is preserved");

        byte[] raw = ZLibEx.CompressWeb(input);
        Bytes(input, ZLibEx.Decompress2(raw, -15), "raw-DEFLATE web wrapper");
        Bytes(input, Inflate(raw, raw: true), "standard raw-DEFLATE reader");
        Bytes(input, ZLibEx.Decompress2(Deflate(input, raw: true), -15), "raw-DEFLATE external input");
    }

    const string unicode = "压缩测试 🐉";
    Equal(unicode, ZLibEx.DecompressUnicode(ZLibEx.CompressUnicode(unicode)), "UTF-16 zlib text");
    Equal(unicode, ZLibEx.DecompressUnicodeEx(ZLibEx.CompressUnicodeEx(unicode)), "UTF-16 length-prefixed zlib text");
    Equal(0x11E60398u, ZLibEx.Adler32(Encoding.ASCII.GetBytes("Wikipedia")), "Adler-32 vector");
    Equal(0xCBF43926u, ZLibEx.Crc32(Encoding.ASCII.GetBytes("123456789")), "CRC-32 vector");

    byte[] webLevel = ZLibEx.Compress2("parameterized compression"u8, ZLibEx.CompressionLevel.Level9, 15, 9, ZLibEx.Strategy.Filtered);
    Bytes("parameterized compression"u8, ZLibEx.Decompress2(webLevel, 15), "Compress2 zlib framing");
    byte[] user = new byte[128];
    int compressedCount = ZLibEx.CompressToUserBuffer("to user buffer"u8, user);
    Bytes("to user buffer"u8, ZLibEx.Decompress(user.AsSpan(0, compressedCount)), "compression user buffer");
    Throws<InvalidOperationException>(() => ZLibEx.CompressToUserBuffer(new byte[4096], new byte[1]), "compression small destination");
    Throws<InvalidOperationException>(() => ZLibEx.DecompressToUserBuffer(ZLibEx.Compress(new byte[16]), new byte[2]), "decompression small destination");
    Throws<ArgumentOutOfRangeException>(() => ZLibEx.Compress2([], ZLibEx.CompressionLevel.Default, 15, 0), "zlib memory-level validation");

    using var destination = new MemoryStream();
    using (Stream compressor = ZLibEx.CreateCompressionStream(destination)) compressor.Write("stream contract"u8);
    Check(destination.CanWrite, "compression stream leaves destination open");
    destination.Position = 0;
    using Stream decompressor = ZLibEx.CreateDecompressionStream(destination);
    using var decoded = new MemoryStream();
    decompressor.CopyTo(decoded);
    Bytes("stream contract"u8, decoded.ToArray(), "stream helper payload");
    Check(destination.CanRead, "decompression stream leaves source open");
}

static void CheckLauncherRecordAndPayload()
{
    var parameters = new ClientLaunchParameters
    {
        WindowHandle = 0x12345678, GameLoginFileName = "Client.exe", ServerCaption = "沉默世界",
        ServerAddress = "127.0.0.1", ServerPort = 7000, MaxClientCount = 30,
        ScreenWidth = 1920, ScreenHeight = 1080, WindowMode = false, VSync = true,
        Version = ClientVersion.MirNewUi205, ClientDataFile = "ClientData.dat"
    };
    byte[] record = ClientParamCodec.Serialize(parameters, Encoding.GetEncoding(936));
    Equal(3333, Marshal.SizeOf<TLoginClientParam>(), "packed record layout");
    Equal(3333, record.Length, "serialized record size");
    Equal(0x12345678u, BinaryPrimitives.ReadUInt32LittleEndian(record), "packed window handle");
    Equal(10, record[4], "short-string length byte");
    Equal(7000, BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(462)), "packed server port offset");
    Equal((byte)5, record[2945], "packed enum byte offset");
    Equal((byte)14, record[3020], "packed ClientDataFile length");

    var codec = new LegacyLauncherPayloadCodec(() => 7);
    var key = codec.CreateRandomKey();
    Equal(0x07070707, key.Value, "four random key byte lanes");
    Equal("HHHH", key.DesKey, "key alphabet selection");
    string randomCipher = codec.EncodeRandomKey(key.Value);
    byte[] decodedRandom = GameOfGeeM2.CSharp.Common.Base64.Decode(
        GameOfGeeM2.CSharp.Common.EDcode.DecodeString(Encoding.ASCII.GetBytes(randomCipher)));
    byte[] randomPlain = new byte[decodedRandom.Length];
    GameOfGeeM2.CSharp.LoginGate.DesUtils.DecryptDes_New(decodedRandom, randomPlain, decodedRandom.Length, "3230393649");
    Equal(key.Value.ToString(CultureInfo.InvariantCulture), Encoding.ASCII.GetString(randomPlain), "random argument reverses to packed key");

    string payload = codec.EncodeClientParameters(record, key.DesKey);
    byte[] payloadCipher = GameOfGeeM2.CSharp.Common.Base64.Decode(
        GameOfGeeM2.CSharp.Common.EDcode.DecodeString(Encoding.ASCII.GetBytes(payload)));
    byte[] packedCompressed = LauncherDes.DecryptDes(payloadCipher, Encoding.ASCII.GetBytes(key.DesKey));
    Bytes(record, GameOfGeeM2.CSharp.Common.EDcode.ZLibDecompressBuffer(packedCompressed), "client launch payload record roundtrip");
}

static async Task CheckLauncherConfigForm()
{
    var host = new FakeConfigHost();
    using var form = new LauncherConfigForm(host);
    Check(form.IniPath.EndsWith("启动游戏.ini", StringComparison.Ordinal), "config form shared INI path");
    Check(form.ClientDirectory == host.ApplicationDirectory, "empty client path falls back to application directory");
    Equal(7000, form.CurrentConfig.Port, "default login port");
    Equal(3, form.CurrentConfig.MaxClient, "default multi-client count");

    form.SaveIni();
    Equal(7000, host.Integers[("Login", "Port")], "saved login port");
    Check(host.Booleans[("Login", "WindowMode")], "saved window-mode flag");
    Equal("鬼服传3UI.pak", host.Strings[("Pack", "PlanName")], "saved pack plan");

    host.Strings[("Login", "Host")] = "10.0.0.7";
    host.Integers[("Login", "Screen")] = 99;
    host.Integers[("Login", "Version")] = -1;
    host.ExistingFiles.UnionWith([form.IniPath, Path.Combine(host.ApplicationDirectory, "PackClientData.exe"),
        Path.Combine(host.ApplicationDirectory, "Launcher.exe"), Path.Combine(host.ApplicationDirectory, "ClientData.dat")]);
    using var reloaded = new LauncherConfigForm(host);
    Equal("10.0.0.7", reloaded.CurrentConfig.Host, "INI reload host");
    Equal(1, reloaded.CurrentConfig.Screen, "invalid display index fallback");
    Equal(3, reloaded.CurrentConfig.Version, "invalid version index fallback");
    await reloaded.PackAsync();
    Equal(TimeSpan.FromSeconds(60), host.LastPackerTimeout, "packer timeout contract");
    Equal(host.ApplicationDirectory, host.LastPackerClientDirectory, "packer receives client directory");
    Check(reloaded.LogLines.Any(line => line.Contains("ClientData.dat", StringComparison.Ordinal)), "packer result logging");
    reloaded.LaunchConfiguredLauncher();
    Equal(Path.Combine(host.ApplicationDirectory, "Launcher.exe"), host.LastLaunchPath, "launcher fallback path");
    reloaded.OpenClientDirectory();
    Equal(host.ApplicationDirectory, host.LastOpenedDirectory, "open-client-directory action");
}

static byte[] Deflate(ReadOnlySpan<byte> data, bool raw = false)
{
    using var output = new MemoryStream();
    using (Stream compressor = raw
        ? new DeflateStream(output, CompressionLevel.SmallestSize, leaveOpen: true)
        : new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true)) compressor.Write(data);
    return output.ToArray();
}

static byte[] Inflate(ReadOnlySpan<byte> data, bool raw)
{
    using var source = new MemoryStream(data.ToArray());
    using Stream decoder = raw ? new DeflateStream(source, CompressionMode.Decompress) : new ZLibStream(source, CompressionMode.Decompress);
    using var result = new MemoryStream();
    decoder.CopyTo(result);
    return result.ToArray();
}

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string label)
{
    if (!expected.SequenceEqual(actual)) throw new InvalidOperationException($"{label}: byte arrays differ");
}

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}; got {actual}");
}

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + label);
}

static void Throws<T>(Action action, string label) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"{label}: expected {typeof(T).Name}");
}

enum KeyVariant { Default, Pak, Pak2 }

[StructLayout(LayoutKind.Sequential, Pack = 1)]
struct TLoginClientParam
{
    public uint Handle;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] GameLoginFileName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 101)] public byte[] ServerCaption;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 101)] public byte[] ServerAddress;
    public int ServerPort;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 101)] public byte[] UpdateAddress;
    public int UpdatePort;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 101)] public byte[] UpdatePassword;
    public uint ClientCrc;
    public uint LoginCrc;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2000)] public byte[] DomainName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] HomePage;
    public byte MaxClientCount;
    public ushort ScreenWidth;
    public ushort ScreenHeight;
    public byte BitCount;
    public byte WindowMode;
    public byte VSync;
    public byte Hardware;
    public byte Version;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 41)] public byte[] SemaphoreName;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 33)] public byte[] MachineId;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] ClientDataFile;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] ConfigUrlMd5;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 41)] public byte[] PromotionFlag;
}

sealed class FakeConfigHost : ILauncherConfigHost
{
    public string ApplicationDirectory { get; } = Path.Combine(Path.GetTempPath(), "manifest-030-launcher-config");
    public Dictionary<(string, string), string> Strings { get; } = new();
    public Dictionary<(string, string), int> Integers { get; } = new();
    public Dictionary<(string, string), bool> Booleans { get; } = new();
    public HashSet<string> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public TimeSpan LastPackerTimeout { get; private set; }
    public string? LastPackerClientDirectory { get; private set; }
    public string? LastLaunchPath { get; private set; }
    public string? LastOpenedDirectory { get; private set; }

    public bool FileExists(string path) => ExistingFiles.Contains(path);
    public bool DirectoryExists(string path) => true;
    public string? ChooseClientExecutable(string initialDirectory) => null;
    public string? ChooseSourceDirectory(string title) => null;
    public string ReadIniString(string path, string section, string key, string defaultValue) => Strings.GetValueOrDefault((section, key), defaultValue);
    public int ReadIniInteger(string path, string section, string key, int defaultValue) => Integers.GetValueOrDefault((section, key), defaultValue);
    public bool ReadIniBoolean(string path, string section, string key, bool defaultValue) => Booleans.GetValueOrDefault((section, key), defaultValue);
    public void WriteIniString(string path, string section, string key, string value) => Strings[(section, key)] = value;
    public void WriteIniInteger(string path, string section, string key, int value) => Integers[(section, key)] = value;
    public void WriteIniBoolean(string path, string section, string key, bool value) => Booleans[(section, key)] = value;
    public Task<LauncherPackResult> RunPackerAsync(string executable, string clientDirectory, string sourceDirectory,
        string planName, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        LastPackerClientDirectory = clientDirectory;
        LastPackerTimeout = timeout;
        return Task.FromResult(new LauncherPackResult("pack complete", string.Empty, false, 0));
    }
    public long GetFileSize(string path) => 128;
    public void ShowMessage(string message) { }
    public void OpenDirectory(string path) => LastOpenedDirectory = path;
    public void LaunchExecutable(string path, string workingDirectory) => LastLaunchPath = path;
    public void TerminateApplication() { }
}
