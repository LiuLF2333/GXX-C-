using System.Buffers.Binary;
using System.Text.Json;
using ClientHgeDes = GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils;
using EngineDes = GameOfGeeM2.CSharp.M2Engine.DesUtils;
using EngineHooks = GameOfGeeM2.CSharp.M2Engine.EHookLIB;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.MapEnvironment;
using LauncherDes = GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.DesUtils;
using LoginDes = GameOfGeeM2.CSharp.LoginGate.DesUtils;
using RunGateDes = GameOfGeeM2.CSharp.RunGateNewIocp2.DesUtils;
using RunGateHooks = GameOfGeeM2.CSharp.RunGateNewIocp2.EHookLIB;
using VendorDes = GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.DesUtils;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string gameRoot = FindGameRoot();
ValidateManifest(gameRoot);
ValidateSourceEvidence(gameRoot);
ValidateFilterTexts();
ValidateMapDecoder();
ValidateInstructionDecoders();
ValidateDesSurface();
Console.WriteLine("Wave13 manifest 042 strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "DataManage.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateManifest(string root)
{
    string manifestPath = Path.Combine(AppContext.BaseDirectory, "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "042");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["M2Engine\\DataManage.pas"] = ["CSharpPort\\staged\\M2Engine\\DataManage.cs"],
        ["M2Engine\\DesUtils.pas"] =
        [
            "CSharpPort\\staged\\Client-HGE\\ReadResources\\DesUtils.cs",
            "CSharpPort\\staged\\Launcher\\ClientDatBuilder\\DesUtils.cs",
            "CSharpPort\\staged\\LoginGate\\DesUtils.cs",
            "CSharpPort\\staged\\M2Engine\\DesUtils.cs",
            "CSharpPort\\staged\\MircroServer\\vendor\\crypto\\DesUtils.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\DesUtils.cs"
        ],
        ["M2Engine\\EHookLIB.pas"] =
        [
            "CSharpPort\\staged\\M2Engine\\EHookLIB.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\EHookLIB.cs"
        ],
        ["M2Engine\\Envir.pas"] = ["CSharpPort\\staged\\M2Engine\\Envir.cs"],
        ["M2Engine\\FilterTexts.pas"] = ["CSharpPort\\staged\\M2Engine\\FilterTexts.cs"]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 042 has exactly five assigned Pascal sources");
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(seen.Add(source), $"task 042 does not repeat source {source}");
        Check(expected.TryGetValue(source, out string[]? expectedCandidates), $"task 042 source is assigned: {source}");
        Check(candidates.SequenceEqual(expectedCandidates!), $"candidate list is exact for {source}");

        string sourcePath = Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar));
        Check(File.Exists(sourcePath), $"Pascal source exists: {source}");
        foreach (string candidate in candidates)
        {
            string candidatePath = Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar));
            Check(File.Exists(candidatePath), $"assigned candidate exists: {candidate}");
        }
    }
    Check(seen.SetEquals(expected.Keys), "task 042 includes each assigned source exactly once");
}

static void ValidateSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
    string dataManage = Read("M2Engine/DataManage.pas");
    Check(dataManage.Contains("CreateAccessDB(FileName, False)", StringComparison.Ordinal) &&
          dataManage.Contains("AccessCreateTable(FileName, g_sShopItemTable, g_sShopItemField)", StringComparison.Ordinal) &&
          dataManage.Contains("CreateAccessIndex(FileName, g_sShopItemTable, 'iFLD_ITEMNAME', 'FLD_ITEMNAME', True, True)", StringComparison.Ordinal),
        "DataManage source establishes the create database/table/index defaults");
    Check(dataManage.Contains("if Table = TableList.Strings[I] then", StringComparison.Ordinal) &&
          dataManage.Contains("DBQry.SQL.Clear", StringComparison.Ordinal) &&
          dataManage.Contains("DBQry.FieldByName(Field)", StringComparison.Ordinal),
        "DataManage source establishes exact table lookup and query forwarding");

    string filterSource = Read("M2Engine/FilterTexts.pas");
    Check(filterSource.Contains("TextChars = [#32 .. #255]", StringComparison.Ordinal) &&
          filterSource.Contains("sNewMsg := TrimAll(sNewMsg)", StringComparison.Ordinal) &&
          filterSource.Contains("CompareText(sMsg, FilterMsg.Msg)", StringComparison.Ordinal) &&
          filterSource.Contains("GetValidStr3(sLineText, sMsg, [#9])", StringComparison.Ordinal),
        "FilterTexts source establishes normalization, case-insensitive lookup, and tab loading");

    string envir = Read("M2Engine/Envir.pas");
    Check(envir.Contains("MapCellArray[nX * m_nHeight + nY]", StringComparison.Ordinal) &&
          envir.Contains("LoadEIMapData(nHandle)", StringComparison.Ordinal) &&
          envir.Contains("ReturnMapBuffer[n24 + nH].btDoorIndex and $80", StringComparison.Ordinal) &&
          envir.Contains("NewMapBuffer[n24 + nH].btDoorIndex and $80", StringComparison.Ordinal),
        "Envir source establishes column-major indexing, EI dispatch, and door markers");

    string hookSource = Read("M2Engine/EHookLIB.pas");
    string runGateHookSource = Read("RunGate-NewIOCP2/EHookLIB.pas");
    Check(hookSource.Contains("function GetAsmSize(Start: Pointer; var Size: Byte): Boolean", StringComparison.Ordinal) &&
          hookSource.Contains("AsmConst[OpCode]", StringComparison.Ordinal) &&
          hookSource.Contains("function GetFunctionSize(Addr, MaxSize: DWord): DWord", StringComparison.Ordinal),
        "M2Engine EHookLIB source declares the bounded instruction inspection API");
    Check(runGateHookSource.Contains("function GetAsmSize(Start: Pointer; var Size: Byte): Boolean", StringComparison.Ordinal) &&
          runGateHookSource.Contains("AsmConst[OpCode]", StringComparison.Ordinal),
        "RunGate EHookLIB source retains the same instruction decoder table");

    string crypto = Read("M2Engine/DesUtils.pas");
    string cryptoPort = Read("CSharpPort/staged/M2Engine/DesUtils.cs");
    Check(crypto.Contains("DoInit(@KeyB, @KeyData)", StringComparison.Ordinal) &&
          crypto.Contains("Move(KeyA, Key64[0], SizeOf(KeyA))", StringComparison.Ordinal) &&
          cryptoPort.Contains("out-of-bounds stack read", StringComparison.OrdinalIgnoreCase),
        "M2Engine crypto's source-defined out-of-bounds key read remains documented and unclaimed");

    string[] desCandidates =
    [
        "CSharpPort/staged/Client-HGE/ReadResources/DesUtils.cs",
        "CSharpPort/staged/Launcher/ClientDatBuilder/DesUtils.cs",
        "CSharpPort/staged/LoginGate/DesUtils.cs",
        "CSharpPort/staged/M2Engine/DesUtils.cs",
        "CSharpPort/staged/MircroServer/vendor/crypto/DesUtils.cs",
        "CSharpPort/staged/RunGate-NewIOCP2/DesUtils.cs"
    ];
    foreach (string candidate in desCandidates)
        Check(Read(candidate).Contains("public static class DesUtils", StringComparison.Ordinal),
            $"crypto candidate declares the staged utility type: {candidate}");
}

static void ValidateFilterTexts()
{
    Check(TFilterTexts.TrimAll("  a\r\n中éÿ  ") == "aéÿ", "TrimAll retains only source characters U+0020..U+00FF after trimming");
    var host = new FilterHost { Exists = true, Lines = ["; comment", "bad\tgood", "x\t", "\tblank\tignored"] };
    var filters = new TFilterTexts(host);
    Check(filters.Add("  Foo\t中 ", "Bar") && filters.Find(" foo "), "Add and Find normalize and compare without case");
    Check(!filters.Add("FOO", "duplicate"), "Add rejects an existing case-insensitive filter");
    Check(filters.Add("bad", "good"), "Add records a source filter replacement");
    Check(filters.Filter("A BAD message", out string filtered) && filtered == "A good message", "Filter applies source substring replacement");
    Check(filters.Filter("cost $10", out filtered) && filtered == "cost 10", "Filter removes dollar markers");
    filters.LoadFromFile();
    Check(filters.Count == 5 && filters.RecordCount == 5, "LoadFromFile appends source rows and skips comments");
    Check(filters[3].Msg == "x" && filters[3].Replace.Length == 0 && filters[4].Msg == "blank",
        "LoadFromFile preserves empty replacement and GetValidStr3 tab behavior");
    filters.SaveToFile();
    Check(host.Written?.Count == filters.Count && host.Written[0] == "Foo\tBar", "SaveToFile writes ordered tab-separated rows");
}

static void ValidateMapDecoder()
{
    byte[] legacy = new byte[52 + 12];
    BinaryPrimitives.WriteUInt16LittleEndian(legacy, 1);
    BinaryPrimitives.WriteUInt16LittleEndian(legacy.AsSpan(2), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(legacy.AsSpan(52), 0x8001);
    legacy[52 + 6] = 0x85;
    DecodedMapFile map = EnvirMapDecoder.Decode(legacy);
    Check(map.Format == MapFileFormat.Legacy && map.GetCellFlag(0, 0) == 1, "Envir decodes legacy blocked cells");
    Check(map.Doors.Single().Index == 5, "Envir extracts the source door index from high-bit door markers");

    byte[] ei = new byte[28 + 3 + (4 * 14)];
    BinaryPrimitives.WriteUInt16LittleEndian(ei.AsSpan(22), 2);
    BinaryPrimitives.WriteUInt16LittleEndian(ei.AsSpan(24), 2);
    ei[31] = 1;
    ei[31 + 9] = 0x84;
    DecodedMapFile eiMap = EnvirMapDecoder.Decode(ei);
    Check(eiMap.Format == MapFileFormat.EiMap && eiMap.GetCellFlag(0, 0) == 0 &&
          eiMap.Doors.Single().Index == 4, "Envir decodes EI flags and doors using the assigned source branch");
}

static void ValidateInstructionDecoders()
{
    byte[] nop = [0x90];
    Check(EngineHooks.GetAsmSize(nop, out byte engineSize) && engineSize == 1, "M2Engine GetAsmSize decodes a one-byte instruction");
    Check(RunGateHooks.GetAsmSize(nop, out byte runGateSize) && runGateSize == 1, "RunGate GetAsmSize decodes a one-byte instruction");
    byte[] moveImmediate = [0xB8, 0x01, 0x02, 0x03, 0x04];
    Check(EngineHooks.GetAsmSize(moveImmediate, out engineSize) && engineSize == 5, "M2Engine GetAsmSize decodes a 32-bit immediate");
    Check(RunGateHooks.GetAsmSize(moveImmediate, out runGateSize) && runGateSize == 5, "RunGate GetAsmSize decodes a 32-bit immediate");
    byte[] truncated = [0xB8, 0x01];
    Check(!EngineHooks.GetAsmSize(truncated, out _) && !RunGateHooks.GetAsmSize(truncated, out _),
        "managed instruction readers reject truncated buffers without native memory access");
}

static void ValidateDesSurface()
{
    Type readOnlyBytes = typeof(ReadOnlySpan<byte>);
    Type writableBytes = typeof(Span<byte>);
    Check(typeof(ClientHgeDes).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(string)]) is not null,
        "Client-HGE crypto candidate exposes its source-compatible encrypt entry point");
    Check(typeof(LauncherDes).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(string)]) is not null,
        "Launcher crypto candidate exposes its source-compatible encrypt entry point");
    Check(typeof(LoginDes).GetMethod("EncryptDes_New", [readOnlyBytes, writableBytes, typeof(int), typeof(string)]) is not null,
        "LoginGate crypto candidate exposes its source-compatible encrypt entry point");
    Check(typeof(EngineDes).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(int), readOnlyBytes]) is not null,
        "M2Engine crypto candidate exposes its source-compatible encrypt entry point");
    Check(typeof(VendorDes).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(int), typeof(string)]) is not null,
        "MircroServer crypto candidate exposes its source-compatible encrypt entry point");
    Check(typeof(RunGateDes).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, readOnlyBytes]) is not null,
        "RunGate crypto candidate exposes its source-compatible encrypt entry point");
}

sealed class FilterHost : IFilterTextsHost
{
    public string FilterListPath => "memory/FilterMsgList.txt";
    public bool Exists { get; init; }
    public IReadOnlyList<string> Lines { get; init; } = [];
    public List<string>? Written { get; private set; }
    public bool FileExists(string path) => Exists;
    public IReadOnlyList<string> ReadAllLines(string path) => Lines;
    public void WriteAllLines(string path, IReadOnlyList<string> lines) => Written = lines.ToList();
}
