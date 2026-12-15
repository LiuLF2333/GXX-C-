using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}; expected {expected}, got {actual}");
}

string root = FindGameRoot();
CheckManifestAndSourceEvidence(root);
CheckConfigManager();
CheckDesUtils();
CheckEdcode();
await CheckClientThreadAsync();
Console.WriteLine("Wave13 manifest task 033 strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "LoginGate", "ClientThread.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}

static void CheckManifestAndSourceEvidence(string root)
{
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "033");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["LoginGate\\ClientThread.pas"] = ["CSharpPort\\staged\\LoginGate\\ClientThread.cs", "CSharpPort\\staged\\SelGate\\ClientThread.cs"],
        ["LoginGate\\ConfigManager.pas"] = ["CSharpPort\\staged\\LoginGate\\ConfigManager.cs", "CSharpPort\\staged\\SelGate\\ConfigManager.cs"],
        ["LoginGate\\DesUtils.pas"] =
        [
            "CSharpPort\\staged\\Client-HGE\\ReadResources\\DesUtils.cs",
            "CSharpPort\\staged\\Launcher\\ClientDatBuilder\\DesUtils.cs",
            "CSharpPort\\staged\\LoginGate\\DesUtils.cs",
            "CSharpPort\\staged\\M2Engine\\DesUtils.cs",
            "CSharpPort\\staged\\MircroServer\\vendor\\crypto\\DesUtils.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\DesUtils.cs"
        ],
        ["LoginGate\\EDcode.pas"] = ["CSharpPort\\staged\\Common\\EDcode.cs", "CSharpPort\\staged\\LoginGate\\EDcode.cs", "CSharpPort\\staged\\RunGate-NewIOCP2\\EDcode.cs"],
        ["LoginGate\\EDcode1.pas"] = ["CSharpPort\\staged\\LoginGate\\EDcode1.cs"]
    };

    JsonElement[] assignments = task.GetProperty("files").EnumerateArray().ToArray();
    Check(assignments.Length == expected.Count, "task 033 contains exactly five source assignments");
    foreach (JsonElement assignment in assignments)
    {
        string source = assignment.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"known task 033 source {source}");
        string[] actual = assignment.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"exact candidate mapping for {source}");
        foreach (string candidate in actual)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))), $"candidate exists: {candidate}");
    }

    string clientPas = ReadSource("Delphi_LoginGate_ClientThread.pas");
    string configPas = ReadSource("Delphi_LoginGate_ConfigManager.pas");
    string desPas = ReadSource("Delphi_LoginGate_DesUtils.pas");
    string edcodePas = ReadSource("Delphi_LoginGate_EDcode.pas");
    string edcode1Pas = ReadSource("Delphi_LoginGate_EDcode1.pas");
    Check(clientPas.Contains("READ_PACKET_LEN = 32 * 1024", StringComparison.Ordinal) &&
          clientPas.Contains("SEND_BUFFER_LEN = 512 * 1024", StringComparison.Ordinal) &&
          clientPas.Contains("procedure TClientThread.ReaderDone", StringComparison.Ordinal),
        "LoginGate Delphi socket source defines the packet/send limits and ReaderDone contract");
    Check(configPas.Contains("sServerAdress: string[15]", StringComparison.Ordinal) &&
          configPas.Contains("7000 + i - 1", StringComparison.Ordinal) &&
          configPas.Contains("if m_nClientTimeOutTime < 10 * 1000", StringComparison.Ordinal),
        "LoginGate Delphi config source defines short address, port defaults and timeout clamp");
    Check(desPas.Contains("BS = 20", StringComparison.Ordinal) &&
          desPas.Contains("KeyA := $DBC66688", StringComparison.Ordinal) &&
          desPas.Contains("if (Size mod BS) <> 0 then", StringComparison.Ordinal),
        "LoginGate Delphi DES source defines its key derivation and partial-record handling");
    Check(edcodePas.Contains("Result := Encode6BitBuf_N", StringComparison.Ordinal) &&
          edcodePas.Contains("Result := Decode6BitBuf_N", StringComparison.Ordinal),
        "LoginGate EDcode source selects the N six-bit codec by default");
    Check(edcode1Pas.Contains("function Encode6BitBuf(Src, Dest: PChar", StringComparison.Ordinal) &&
          edcode1Pas.Contains("function zLibDecompressBuffer", StringComparison.Ordinal),
        "LoginGate EDcode1 source exposes its legacy codec and zlib API");

    string clientCs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginGate", "ClientThread.cs"));
    string configCs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginGate", "ConfigManager.cs"));
    string desCs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginGate", "DesUtils.cs"));
    string edcodeCs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginGate", "EDcode.cs"));
    string edcode1Cs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "LoginGate", "EDcode1.cs"));
    Check(clientCs.Contains("ReadPacketLength = 32 * 1024", StringComparison.Ordinal) &&
          clientCs.Contains("SendBufferLength = 512 * 1024", StringComparison.Ordinal) &&
          clientCs.Contains("public void ReaderDone(uint ioLength)", StringComparison.Ordinal),
        "selected LoginGate socket candidate carries the matching API and capacities");
    Check(configCs.Contains("new TGameGateList(\"127.0.0.1\", 5500, 7000 + i - 1)", StringComparison.Ordinal) &&
          !configCs.Contains("5100", StringComparison.Ordinal),
        "selected LoginGate config candidate keeps LoginGate-specific defaults instead of SelGate defaults");
    Check(desCs.Contains("private const int RecordSize = 20", StringComparison.Ordinal) &&
          desCs.Contains("private static byte[] DeriveDesKey", StringComparison.Ordinal),
        "selected LoginGate DES candidate preserves the legacy 20-byte format/key helper");
    Check(edcodeCs.Contains("Encode6BitBufN(source)", StringComparison.Ordinal) &&
          edcodeCs.Contains("Decode6BitBufN(source)", StringComparison.Ordinal),
        "selected LoginGate EDcode candidate selects the source's N codec");
    Check(edcode1Cs.Contains("public static class EDcode1", StringComparison.Ordinal) &&
          edcode1Cs.Contains("EDcode.ZLibDecompressBuffer(value)", StringComparison.Ordinal),
        "selected EDcode1 candidate retains its separately named facade");

    string ReadSource(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void CheckConfigManager()
{
    var ini = new MemoryIni();
    using (var config = new TConfigMgr(ini))
    {
        Equal(1, config.m_nGateCount, "LoginGate constructor count");
        Equal("127.0.0.1", config.GetGate(1).sServerAdress, "LoginGate constructor address");
        Equal(5500, config.GetGate(1).nServerPort, "LoginGate constructor server port");
        Equal(7000, config.GetGate(1).nGatePort, "LoginGate constructor gateway port");
        Equal(32, config.m_xGameGateList.Length - 1, "one-based LoginGate array capacity");

        config.LoadConfig();
        Equal(1, config.m_nGateCount, "missing LoginGate count falls back to one");
        Equal(7001, config.GetGate(2).nGatePort, "legacy single-gate mode increments the remaining ports");
        Check(ini.Contains("LoginGate", "ServerAddr"), "legacy server address default was seeded");

        config.m_nGateCount = 2;
        config.m_szTitle = "saved";
        config.m_xGameGateList[1] = new TGameGateList("10.0.0.1", 5511, 7011);
        config.m_xGameGateList[2] = new TGameGateList("10.0.0.2", 5522, 7022);
        config.SaveConfig(0);
        Equal("10.0.0.1", ini.String("LoginGate", "ServerAddr"), "gate one legacy alias is saved");
        Equal("10.0.0.2", ini.String("LoginGate", "ServerAddr2"), "numbered gate address is saved");
        int writes = ini.WriteCount;
        config.SaveConfig(2);
        config.SaveConfig(99);
        Equal(writes, ini.WriteCount, "empty type two and unknown save modes are no-ops");
    }

    var numbered = new MemoryIni();
    numbered.SetInt("LoginGate", "Count", 2);
    numbered.SetString("LoginGate", "ServerAddr1", "192.0.2.1");
    numbered.SetInt("LoginGate", "GatePort1", 7020);
    numbered.SetString("LoginGate", "ServerAddr2", "192.0.2.2");
    numbered.SetInt("Integer", "ClientTimeOutTime3", 5_000);
    using (var config = new TConfigMgr(numbered))
    {
        config.LoadConfig();
        Equal(10_000, config.m_nClientTimeOutTime, "timeout is clamped to ten seconds");
        Equal(10_000, numbered.Int("Integer", "ClientTimeOutTime3"), "clamped timeout is persisted");
        Equal("192.0.2.2", config.GetGate(2).sServerAdress, "numbered LoginGate profile is loaded");
        Equal("192.0.2.1", config.GetGate(3).sServerAdress, "unused gateways inherit gate one's address");
        Equal(7022, config.GetGate(3).nGatePort, "unused ports derive from gate one's port");
    }

    using var helpers = new TConfigMgr(new MemoryIni());
    Equal("fallback", helpers.ReadString("s", "empty", "fallback"), "empty string default");
    Equal(-7, helpers.ReadInteger("s", "negative", -7), "negative INI integers seed the requested default");
    Check(helpers.ReadBool("s", "bool", true), "missing boolean returns its default");
}

static void CheckDesUtils()
{
    byte[] input = Enumerable.Range(0, 64).Select(i => (byte)(i * 37 + 11)).ToArray();
    const string key = "KnownAnswerKey";
    foreach (int length in new[] { 0, 1, 7, 8, 19, 20, 21, 39, 40, 41, 64 })
    {
        byte[] plain = input.AsSpan(0, length).ToArray();
        byte[] cipher = DesUtils.EncryptDes_New(plain, key);
        byte[] decrypted = DesUtils.DecryptDes_New(cipher, key);
        Check(decrypted.AsSpan().SequenceEqual(plain), $"LoginGate DES full and partial record round-trip at {length} bytes");

        byte[] inPlace = plain.ToArray();
        DesUtils.EncryptDes_New(inPlace, inPlace, length, key);
        Check(inPlace.AsSpan().SequenceEqual(cipher), $"LoginGate DES supports in-place transformation at {length} bytes");
    }

    byte[] boundedOutput = Enumerable.Repeat((byte)0xA5, input.Length + 3).ToArray();
    DesUtils.EncryptDes_New(input, boundedOutput, 21, key);
    Check(boundedOutput.AsSpan(21).ToArray().All(value => value == 0xA5), "LoginGate DES leaves bytes beyond requested size untouched");
}

static void CheckEdcode()
{
    Check(EDcode.Encode6BitBuf("abc"u8).SequenceEqual(new byte[] { 0x54, 0x52, 0x45, 0x5F }),
        "LoginGate source N codec reference vector");
    Check(EDcode1.Encode6BitBuf(new byte[] { 0xFF }).SequenceEqual(new byte[] { 0x7B, 0x6C }),
        "EDcode1 partial 6-bit tail vector");

    for (int length = 0; length <= 256; length++)
    {
        byte[] input = Enumerable.Range(0, length).Select(i => (byte)(i * 73 + length * 19)).ToArray();
        byte[] encoded = EDcode.Encode6BitBuf(input);
        Check(encoded.Length == EDcode.GetEncodeSize(length), $"EDcode output size at {length} bytes");
        Check(EDcode1.Encode6BitBuf(input).SequenceEqual(encoded), $"EDcode1 facade encoding at {length} bytes");
        Check(EDcode.Decode6BitBuf(encoded).SequenceEqual(input), $"EDcode six-bit round-trip at {length} bytes");
        Check(EDcode1.Decode6BitBuf(encoded).SequenceEqual(input), $"EDcode1 six-bit round-trip at {length} bytes");
    }

    byte[] payload = Enumerable.Range(0, 2048).Select(i => (byte)(i * i + 3 * i + 71)).ToArray();
    byte[] wire = EDcode1.ZLibEncodeBuffer(payload);
    Check(EDcode1.ZLibDecodeBuffer(wire).SequenceEqual(payload), "EDcode1 zlib and six-bit wire round-trip");
    Check(EDcode1.ZLibDecompressBuffer(EDcode1.ZLibCompressBuffer(payload)).SequenceEqual(payload),
        "EDcode1 raw zlib buffer round-trip");

    var message = EDcode1.MakeDefaultMsg(0x1234, unchecked((long)0x8877665544332211), 0x0102, 0x0304, 0x0506);
    Check(EDcode1.DecodeMessage(EDcode1.EncodeMessage(message)) == message, "EDcode1 packed default-message codec round-trip");
}

static async Task CheckClientThreadAsync()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task<Socket> accepted = listener.AcceptSocketAsync();
        await using var client = new TClientThread(new TestHost())
        {
            ServerIP = "127.0.0.1",
            ServerPort = port,
            DisconnectReConnect = false
        };

        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retainedPrefix = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completedFrame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.OnConnectEvent = (_, state) => { if (state) connected.TrySetResult(); };
        client.OnReadEvent = (sender, memory, _) =>
        {
            string received = Encoding.ASCII.GetString(memory.Span);
            if (received == "abc")
            {
                sender.ReaderDone(1);
                retainedPrefix.TrySetResult();
            }
            else if (received == "bcde")
            {
                sender.ReaderDone((uint)memory.Length);
                completedFrame.TrySetResult();
            }
        };

        client.Active = true;
        await connected.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using Socket server = await accepted.WaitAsync(TimeSpan.FromSeconds(5));
        await server.SendAsync("abc"u8.ToArray());
        await retainedPrefix.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await server.SendAsync("de"u8.ToArray());
        await completedFrame.Task.WaitAsync(TimeSpan.FromSeconds(5));

        client.SendBuffer("hi"u8);
        byte[] sent = new byte[2];
        int count = await server.ReceiveAsync(sent).WaitAsync(TimeSpan.FromSeconds(5));
        Check(count == 2 && sent.SequenceEqual("hi"u8.ToArray()), "LoginGate ClientThread sends bytes over its connected socket");
    }
    finally
    {
        listener.Stop();
    }
}

sealed class TestHost : ILoginGateClientThreadHost
{
    public Encoding LegacyEncoding => Encoding.Latin1;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(TClientThread client, bool connected) { }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) { }
}

sealed class MemoryIni : ILoginGateIniFile
{
    private readonly Dictionary<(string Section, string Ident), string> _values = new();
    public int WriteCount { get; private set; }
    private static (string Section, string Ident) Key(string section, string ident) =>
        (section.ToUpperInvariant(), ident.ToUpperInvariant());
    public bool Contains(string section, string ident) => _values.ContainsKey(Key(section, ident));
    public void SetString(string section, string ident, string value) => _values[Key(section, ident)] = value;
    public void SetInt(string section, string ident, int value) => SetString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public string String(string section, string ident) => _values[Key(section, ident)];
    public int Int(string section, string ident) => int.Parse(String(section, ident), System.Globalization.CultureInfo.InvariantCulture);
    public string ReadString(string section, string ident, string defaultValue) =>
        _values.TryGetValue(Key(section, ident), out string? value) ? value : defaultValue;
    public void WriteString(string section, string ident, string value) { _values[Key(section, ident)] = value; WriteCount++; }
    public int ReadInteger(string section, string ident, int defaultValue) =>
        int.TryParse(ReadString(section, ident, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture)), out int value) ? value : defaultValue;
    public void WriteInteger(string section, string ident, int value) =>
        WriteString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public bool ReadBool(string section, string ident, bool defaultValue) => ReadInteger(section, ident, defaultValue ? 1 : 0) != 0;
    public void WriteBool(string section, string ident, bool value) => WriteInteger(section, ident, value ? 1 : 0);
    public double ReadFloat(string section, string ident, double defaultValue) =>
        double.TryParse(ReadString(section, ident, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) ? value : defaultValue;
    public void WriteFloat(string section, string ident, double value) =>
        WriteString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void Dispose() { }
}

// ConfigManager's enum is supplied by the LoginGate protocol integration in production.
// Keep this isolated validator independent from that wider application project.
namespace GameOfGeeM2.CSharp.LoginGate
{
    public enum BlockIpMethod { Disconnect = 0, TemporaryBlock = 1, PermanentBlock = 2 }
}
