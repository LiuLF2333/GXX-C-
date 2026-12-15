using System.Runtime.InteropServices;
using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.SelGate;

string gameRoot = FindGameRoot();
ValidateManifestAndCandidateCoverage(gameRoot);
ValidateFixedMemoryPool();
ValidateAddressCounters();
ValidateGeneralConfigScope(gameRoot);
ValidateIocpDeclarations(gameRoot);
Console.WriteLine("Wave13 manifest_034 Release checks passed; LoginGate GeneralConfig candidate gap is recorded.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "CSharpPort", "validation", "wave11", "audit-assignments.json")) &&
            File.Exists(Path.Combine(directory.FullName, "LoginGate", "FixedMemoryPool.pas")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateManifestAndCandidateCoverage(string root)
{
    string manifestPath = Path.Combine(root, "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "034");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["LoginGate\\FixedMemoryPool.pas"] = ["CSharpPort\\staged\\SelGate\\FixedMemoryPool.cs"],
        ["LoginGate\\FuncForComm.pas"] = ["CSharpPort\\staged\\LoginGate\\FuncForComm.cs"],
        ["LoginGate\\GeneralConfig.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\GeneralConfig.cs"],
        ["LoginGate\\IOCPManager.pas"] = ["CSharpPort\\staged\\LoginGate\\IOCPManager.cs", "CSharpPort\\staged\\SelGate\\IOCPManager.cs"],
        ["LoginGate\\IOCPTypeDef.pas"] = ["CSharpPort\\staged\\LoginGate\\IOCPTypeDef.cs", "CSharpPort\\staged\\SelGate\\IOCPTypeDef.cs"]
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == 5, "manifest_034 contains exactly the five assigned sources");
    Check(files.Select(file => file.GetProperty("source").GetString()!).Distinct(StringComparer.Ordinal).Count() == 5,
        "manifest_034 source entries are unique");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"source mapping exists for {source}");
        string[] actual = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"candidate order and mapping are exact for {source}");
        Check(File.Exists(Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar))),
            $"assigned Pascal source exists: {source}");
        foreach (string candidate in actual)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"assigned staged candidate exists: {candidate}");
    }
}

static void ValidateFixedMemoryPool()
{
    using var pool = new TFixedMemoryPool(8, 2);
    byte[] first = pool.GetMemory(out uint firstId) ?? throw new InvalidOperationException("first pool allocation failed");
    byte[] second = pool.GetMemory(out uint secondId) ?? throw new InvalidOperationException("second pool allocation failed");
    Check(firstId == 1 && secondId == 2 && pool.InUseBlock == 2, "pool assigns stable one-based IDs and counts live blocks");
    Check(pool.GetMemoryFromID(firstId) is byte[] resolved && ReferenceEquals(first, resolved),
        "pool resolves the original live buffer by ID");
    Check(pool.FreeMemory(first) && !pool.FreeMemory(first), "pool frees a recognized block once");
    int callbacks = 0;
    pool.OnDestroyEvent = (_, _) => callbacks++;
    pool.ClearMemPool();
    Check(callbacks == 1 && pool.InUseBlock == 0 && pool.MaxInUseBlock == 0,
        "clear callback visits remaining live block and resets use counters");
}

static void ValidateAddressCounters()
{
    using var addresses = new TAddressListEx();
    TAddressInfo first = addresses.Add("192.0.2.7");
    _ = addresses.Add("192.0.2.7");
    Check(addresses.Count == 2 && ReferenceEquals(addresses.Find("192.0.2.7"), first),
        "address list retains source duplicate-entry behavior and returns first match");
    addresses.Delete(first);
    Check(addresses.Count == 1 && addresses.Find("192.0.2.7") is not null,
        "address list deletes the matching record by identity");
}

static void ValidateGeneralConfigScope(string root)
{
    string source = Read(root, "LoginGate/GeneralConfig.pas");
    string candidate = Read(root, "CSharpPort/staged/M2Engine/Forms/GeneralConfig.cs");
    Check(source.Contains("TfrmGeneralConfig", StringComparison.Ordinal) &&
          source.Contains("speGateIdxChange", StringComparison.Ordinal) &&
          source.Contains("EditServerIPaddrChange", StringComparison.Ordinal),
        "LoginGate GeneralConfig source contains its gate-index and endpoint handlers");
    Check(candidate.Contains("GeneralConfigForm", StringComparison.Ordinal) &&
          !candidate.Contains("speGateIdx", StringComparison.Ordinal) &&
          !candidate.Contains("EditServerIPaddr", StringComparison.Ordinal),
        "manifest candidate is the distinct M2Engine settings form; LoginGate gateway-editor behavior is an explicit mapping gap");
}

static void ValidateIocpDeclarations(string root)
{
    string managerSource = Read(root, "LoginGate/IOCPManager.pas");
    string managerPort = Read(root, "CSharpPort/staged/LoginGate/IOCPManager.cs");
    Check(managerSource.Contains("MAX_SERVER_COUNT", StringComparison.Ordinal) &&
          managerSource.Contains("if FIsStarted then", StringComparison.Ordinal) &&
          managerSource.Contains("procedure TIOCPServer.StopService", StringComparison.Ordinal),
        "IOCP source declares the bounded manager and start/stop service lifecycle");
    Check(managerPort.Contains("MAX_SERVER_COUNT", StringComparison.Ordinal) &&
          managerPort.Contains("public void StartService()", StringComparison.Ordinal) &&
          managerPort.Contains("public void StopService()", StringComparison.Ordinal) &&
          typeof(FuncForComm).Assembly.GetType("GameOfGeeM2.CSharp.LoginGate.TIOCPServer") is not null,
        "LoginGate IOCP manager candidate and lifecycle compile into the validator dependency");

    string typeSource = Read(root, "LoginGate/IOCPTypeDef.pas");
    string loginTypePort = Read(root, "CSharpPort/staged/LoginGate/IOCPTypeDef.cs");
    string selTypePort = Read(root, "CSharpPort/staged/SelGate/IOCPTypeDef.cs");
    Check(typeSource.Contains("function PostIOCPSend(const PIOCPData: PIOCPCommObj; var ErrCode: Integer)", StringComparison.Ordinal) &&
          typeSource.Contains("ErrCode := iRc", StringComparison.Ordinal),
        "LoginGate Pascal send routine reports the error even for WSA_IO_PENDING");
    Check(loginTypePort.Contains("return errCode == WsaIoPending", StringComparison.Ordinal) &&
          loginTypePort.Contains("out int errCode", StringComparison.Ordinal) &&
          selTypePort.Contains("public static bool PostIOCPSend(ref TIOCPCommObj data)", StringComparison.Ordinal),
        "LoginGate and SelGate candidate signatures retain their distinct source contracts");
    Check(Marshal.OffsetOf<GameOfGeeM2.CSharp.LoginGate.TIOCPCommObj>(
            nameof(GameOfGeeM2.CSharp.LoginGate.TIOCPCommObj.Socket)).ToInt32() ==
          Marshal.SizeOf<GameOfGeeM2.CSharp.LoginGate.WSAOVERLAPPED>(),
        "managed IOCP record keeps the socket following the pointer-sized OVERLAPPED layout");
}

static string Read(string root, string relative) =>
    File.ReadAllText(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)))
        .Replace("\r\n", "\n", StringComparison.Ordinal);
