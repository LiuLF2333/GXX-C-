using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.SelGate;

ValidateManifestAndCoverage();
ValidateSourceAttribution();
ValidateLoginGateConfig();
ValidateLoginGateCommunicationHelpers();
ValidateFixedMemoryPool();
ValidateClientThreadContracts();

Console.WriteLine("Wave13 manifest_084 strict Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void ValidateManifestAndCoverage()
{
    using JsonDocument document = JsonDocument.Parse(Read("audit-assignments.json"));
    JsonElement assignment = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(task => task.GetProperty("id").GetString() == "084");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [@"SelGate\ClientThread.pas"] =
        [@"CSharpPort\staged\LoginGate\ClientThread.cs", @"CSharpPort\staged\SelGate\ClientThread.cs"],
        [@"SelGate\ConfigManager.pas"] =
        [@"CSharpPort\staged\LoginGate\ConfigManager.cs", @"CSharpPort\staged\SelGate\ConfigManager.cs"],
        [@"SelGate\FixedMemoryPool.pas"] = [@"CSharpPort\staged\SelGate\FixedMemoryPool.cs"],
        [@"SelGate\FuncForComm.pas"] = [@"CSharpPort\staged\LoginGate\FuncForComm.cs"],
        [@"SelGate\GeneralConfig.pas"] = [@"CSharpPort\staged\M2Engine\Forms\GeneralConfig.cs"]
    };

    JsonElement[] files = assignment.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 084 has exactly five Delphi sources");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"assigned source is expected: {source}");
        string[] actual = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "sources", SourceLinkName(source))),
            $"Delphi source is available: {source}");
        foreach (string candidate in actual)
            Check(File.Exists(Path.Combine(RepoRoot(), candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"staged candidate is available: {candidate}");
    }

    string validationRoot = Path.Combine(RepoRoot(), "CSharpPort", "validation");
    Check(!Directory.Exists(Path.Combine(validationRoot, "wave12", "084")),
        "wave12 has no task 084 validator");

    // These referenced strict builds compile the LoginGate alternate candidates,
    // SelGate transport/configuration project, and the M2Engine GeneralConfig candidate.
    Check(File.ReadAllText(Path.Combine(validationRoot, "wave13", "manifest_032", "Manifest032.Check.csproj"))
            .Contains("staged/LoginGate/ClientThread.cs", StringComparison.Ordinal) &&
          File.ReadAllText(Path.Combine(validationRoot, "wave13", "manifest_032", "Manifest032.Check.csproj"))
            .Contains("staged/LoginGate/ConfigManager.cs", StringComparison.Ordinal) &&
          File.ReadAllText(Path.Combine(validationRoot, "wave13", "manifest_032", "Manifest032.Check.csproj"))
            .Contains("staged/LoginGate/FuncForComm.cs", StringComparison.Ordinal),
        "existing task 032 validator compiles the LoginGate task 084 candidates");
    Check(File.ReadAllText(Path.Combine(RepoRoot(), "CSharpPort", "SelGate.Port.csproj"))
            .Contains("staged\\SelGate\\ClientThread.cs", StringComparison.Ordinal) &&
          File.ReadAllText(Path.Combine(RepoRoot(), "CSharpPort", "SelGate.Port.csproj"))
            .Contains("staged\\SelGate\\ConfigManager.cs", StringComparison.Ordinal),
        "SelGate strict port project compiles the SelGate task 084 candidates");
    Check(File.ReadAllText(Path.Combine(validationRoot, "wave13", "manifest_046", "Manifest046.Check.csproj"))
            .Contains("staged/M2Engine/Forms/GeneralConfig.cs", StringComparison.Ordinal),
        "existing task 046 validator compiles the GeneralConfig candidate mapped by task 084");
}

static void ValidateSourceAttribution()
{
    string selGateGeneral = Read("sources/SelGate.GeneralConfig.pas");
    string m2General = File.ReadAllText(Path.Combine(RepoRoot(), "CSharpPort", "staged", "M2Engine", "Forms", "GeneralConfig.cs"));
    string m2GeneralPas = File.ReadAllText(Path.Combine(RepoRoot(), "M2Engine", "Forms", "GeneralConfig.pas"));

    Check(selGateGeneral.Contains("speGateCount", StringComparison.Ordinal) &&
          selGateGeneral.Contains("m_xGameGateList", StringComparison.Ordinal) &&
          selGateGeneral.Contains("g_pConfig.SaveConfig(0)", StringComparison.Ordinal),
        "SelGate Delphi source is a gateway-count/list editor that saves the SelGate config");
    Check(m2GeneralPas.Contains("EditGateAddr", StringComparison.Ordinal) &&
          m2GeneralPas.Contains("MsgSrvAddr", StringComparison.Ordinal) &&
          m2General.Contains("GateAddress", StringComparison.Ordinal) &&
          m2General.Contains("MessageServerAddress", StringComparison.Ordinal) &&
          !m2General.Contains("speGateCount", StringComparison.Ordinal),
        "the mapped GeneralConfig candidate is the M2Share network-settings form, not the SelGate gateway form");
}

static void ValidateLoginGateConfig()
{
    var ini = new MemoryIni();
    using var config = new GameOfGeeM2.CSharp.LoginGate.TConfigMgr(ini);
    Check(config.m_nGateCount == 1 && config.m_xGameGateList[1].nServerPort == 5500 &&
          config.m_xGameGateList[1].nGatePort == 7000,
        "LoginGate configuration retains its own one-based defaults");

    config.LoadConfig();
    Check(config.m_nGateCount == 1 && config.m_xGameGateList[32].nGatePort == 7031 &&
          ini.ReadString("LoginGate", "ClientSoftVer", "") == "",
        "missing LoginGate profile keeps default gates and writes string defaults");

    ini.WriteInteger("LoginGate", "Count", 2);
    ini.WriteString("LoginGate", "ServerAddr1", "192.0.2.10");
    ini.WriteInteger("LoginGate", "ServerPort1", 5600);
    ini.WriteInteger("LoginGate", "GatePort1", 7100);
    ini.WriteString("LoginGate", "ServerAddr2", "192.0.2.11");
    ini.WriteInteger("LoginGate", "ServerPort2", 5601);
    ini.WriteInteger("LoginGate", "GatePort2", 7101);
    config.LoadConfig();
    Check(config.m_nGateCount == 2 && config.GetGate(2).sServerAdress == "192.0.2.11" &&
          config.GetGate(3).nGatePort == 7102,
        "numbered LoginGate rows load and remaining rows inherit the first gateway's port sequence");

    config.SaveConfig(0);
    Check(ini.ReadInteger("LoginGate", "Count", 0) == 2 &&
          ini.ReadString("LoginGate", "ServerAddr", "") == "192.0.2.10",
        "LoginGate saves numbered gateways and the legacy first-gateway alias");
}

static void ValidateLoginGateCommunicationHelpers()
{
    Check(GameOfGeeM2.CSharp.LoginGate.FuncForComm.FormatRate(1, 1024) == "↑1B  ↓1024B",
        "LoginGate traffic-rate formatter preserves source threshold units");
    using var addresses = new TAddressListEx();
    TAddressInfo first = addresses.Add("192.0.2.1");
    _ = addresses.Add("192.0.2.1");
    Check(addresses.Count == 2 && ReferenceEquals(addresses.Find("192.0.2.1"), first),
        "LoginGate address list allows duplicate entries and returns the first match");
    addresses.Delete(first);
    Check(addresses.Count == 1 && addresses.Find("192.0.2.1") is not null,
        "LoginGate address deletion removes only the selected entry");
}

static void ValidateFixedMemoryPool()
{
    int destroyed = 0;
    using (var pool = new TFixedMemoryPool(8, 2) { OnDestroyEvent = (_, _) => destroyed++ })
    {
        byte[] buffer = pool.GetMemory(out uint id) ?? throw new InvalidOperationException("FAILED: initial pool allocation");
        buffer[0] = 0x5a;
        Check(id != 0 && ReferenceEquals(buffer, pool.GetMemoryFromID(id)) && pool.InUseBlock == 1,
            "fixed pool returns a stable one-based ID and buffer");
        Check(pool.IsUserMemory(buffer)?.MemNode.Index == id && pool.GetMemoryId(buffer) == id,
            "fixed pool reverse lookup uses the exact returned buffer");
    }
    Check(destroyed == 1, "fixed pool disposal reports each outstanding block once");
}

static void ValidateClientThreadContracts()
{
    var loginHost = new LoginThreadHost();
    using (var client = new GameOfGeeM2.CSharp.LoginGate.TClientThread(loginHost))
    {
        Check(!client.Active && client.m_tSockThreadStutas == ClientSocketThreadStatus.Connecting &&
              client.SendStagingBuffer.Length == GameOfGeeM2.CSharp.LoginGate.TClientThread.TemporaryBufferLength + 64 &&
              client.ReceiveStagingBuffer.Length == GameOfGeeM2.CSharp.LoginGate.TClientThread.TemporaryBufferLength + 64,
            "LoginGate thread starts inactive with source-sized staging buffers");
    }

    using (var client = new GameOfGeeM2.CSharp.SelGate.TClientThread())
    {
        Check(!client.Active && client.ThreadStatus == TSockThreadStutas.stConnecting &&
              client.m_pszSendBuf.Length == ClientThreadConstants.TemporaryBufferLength + ClientThreadConstants.ReadBufferPadding &&
              client.m_pszRecvBuf.Length == ClientThreadConstants.TemporaryBufferLength + ClientThreadConstants.ReadBufferPadding,
            "SelGate thread starts inactive with source-sized scratch buffers");
    }
}

static string Read(string relative) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, relative));
static string SourceLinkName(string source) => source switch
{
    @"SelGate\ClientThread.pas" => "SelGate.ClientThread.pas",
    @"SelGate\ConfigManager.pas" => "SelGate.ConfigManager.pas",
    @"SelGate\FixedMemoryPool.pas" => "SelGate.FixedMemoryPool.pas",
    @"SelGate\FuncForComm.pas" => "SelGate.FuncForComm.pas",
    @"SelGate\GeneralConfig.pas" => "SelGate.GeneralConfig.pas",
    _ => throw new InvalidOperationException("Unexpected source in task 084: " + source)
};

static string RepoRoot() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../.."));

sealed class LoginThreadHost : ILoginGateClientThreadHost
{
    public System.Text.Encoding LegacyEncoding => System.Text.Encoding.Latin1;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(GameOfGeeM2.CSharp.LoginGate.TClientThread client, bool connected) { }
    public void ClientClosed(GameOfGeeM2.CSharp.LoginGate.TClientThread client) { }
    public void SetSocketStatus(GameOfGeeM2.CSharp.LoginGate.TClientThread client, ClientSocketThreadStatus status) { }
}

sealed class MemoryIni : ILoginGateIniFile
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public string ReadString(string section, string ident, string defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) ? value : defaultValue;
    public void WriteString(string section, string ident, string value) => _values[(section, ident)] = value;
    public int ReadInteger(string section, string ident, int defaultValue) =>
        int.TryParse(ReadString(section, ident, ""), out int value) ? value : defaultValue;
    public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString());
    public bool ReadBool(string section, string ident, bool defaultValue) =>
        int.TryParse(ReadString(section, ident, ""), out int value) ? value != 0 : defaultValue;
    public void WriteBool(string section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");
    public double ReadFloat(string section, string ident, double defaultValue) =>
        double.TryParse(ReadString(section, ident, ""), out double value) ? value : defaultValue;
    public void WriteFloat(string section, string ident, double value) => WriteString(section, ident, value.ToString());
    public void Dispose() { }
}
