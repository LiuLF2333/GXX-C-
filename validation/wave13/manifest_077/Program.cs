using System.Runtime.InteropServices;
using System.Text.Json;
using BagItemList = GameOfGeeM2.CSharp.RunGateNewIocp2.TBagItemList;
using BagItemRecord = GameOfGeeM2.CSharp.RunGateNewIocp2.TBagItemRecord;
using CommonEDcode = GameOfGeeM2.CSharp.Common.EDcode;
using ClientHgeDesUtils = GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils;
using LauncherDesUtils = GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.DesUtils;
using LoginGateDesUtils = GameOfGeeM2.CSharp.LoginGate.DesUtils;
using LoginGateEDcode = GameOfGeeM2.CSharp.LoginGate.EDcode;
using M2EngineDesUtils = GameOfGeeM2.CSharp.M2Engine.DesUtils;
using MircroServerDesUtils = GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.DesUtils;
using RunGateDesNew2 = GameOfGeeM2.CSharp.RunGateNewIocp2.DesNew2;
using RunGateDesUtils = GameOfGeeM2.CSharp.RunGateNewIocp2.DesUtils;
using RunGateEDcode = GameOfGeeM2.CSharp.RunGateNewIocp2.EDcode;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string gameRoot = FindGameRoot();
ValidateAssignment(gameRoot);
ValidateSourceEvidence(gameRoot);
ValidateBagItemList();
ValidateSixBitCodec();
ValidateCandidateSurfaces();
Console.WriteLine("Wave13 manifest 077 strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "RunGate-NewIOCP2", "BagItemList.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateAssignment(string root)
{
    string manifestPath = Path.Combine(AppContext.BaseDirectory, "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "077");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2\\BagItemList.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\BagItemList.cs"],
        ["RunGate-NewIOCP2\\DesNew2.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\DesNew2.cs"],
        ["RunGate-NewIOCP2\\DesUtils.pas"] =
        [
            "CSharpPort\\staged\\Client-HGE\\ReadResources\\DesUtils.cs",
            "CSharpPort\\staged\\Launcher\\ClientDatBuilder\\DesUtils.cs",
            "CSharpPort\\staged\\LoginGate\\DesUtils.cs",
            "CSharpPort\\staged\\M2Engine\\DesUtils.cs",
            "CSharpPort\\staged\\MircroServer\\vendor\\crypto\\DesUtils.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\DesUtils.cs"
        ],
        ["RunGate-NewIOCP2\\DllUpdateCommon.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\DllUpdateCommon.cs"],
        ["RunGate-NewIOCP2\\EDcode.pas"] =
        [
            "CSharpPort\\staged\\Common\\EDcode.cs",
            "CSharpPort\\staged\\LoginGate\\EDcode.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\EDcode.cs"
        ]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 077 has exactly five assigned Pascal sources");
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(seen.Add(source), $"task 077 does not repeat source {source}");
        Check(expected.TryGetValue(source, out string[]? expectedCandidates), $"task 077 source is assigned: {source}");
        Check(candidates.SequenceEqual(expectedCandidates!), $"candidate list is exact for {source}");
        Check(File.Exists(Resolve(root, source)), $"Pascal source exists: {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Resolve(root, candidate)), $"assigned candidate exists: {candidate}");
    }
    Check(seen.SetEquals(expected.Keys), "task 077 includes each assigned source exactly once");
}

static string Resolve(string root, string relative) => Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar));

static void ValidateSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Resolve(root, relative));

    string bagSource = Read("RunGate-NewIOCP2/BagItemList.pas");
    string bagPort = Read("CSharpPort/staged/RunGate-NewIOCP2/BagItemList.cs");
    Check(bagSource.Contains("TBagItem = packed record", StringComparison.Ordinal) &&
          bagSource.Contains("FList.Insert(Index, Result)", StringComparison.Ordinal) &&
          bagSource.Contains("if not Duplicates then L := I", StringComparison.Ordinal),
        "BagItemList source establishes a packed item, sorted insertion, and duplicate search mode");
    Check(bagPort.Contains("[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 16)]", StringComparison.Ordinal) &&
          bagPort.Contains("public bool Duplicates", StringComparison.Ordinal),
        "BagItemList port declares the packed layout and duplicate property");

    string new2 = Read("RunGate-NewIOCP2/DesNew2.pas");
    string new2Port = Read("CSharpPort/staged/RunGate-NewIOCP2/DesNew2.cs");
    Check(new2.Contains("BS = 20", StringComparison.Ordinal) &&
          new2.Contains("procedure DecryptDes_New2", StringComparison.Ordinal) &&
          new2Port.Contains("BlockSize = 20", StringComparison.Ordinal) &&
          new2Port.Contains("DecryptDesNew2", StringComparison.Ordinal),
        "DesNew2 source and candidate expose the 20-byte decrypt-only transform");

    string des = Read("RunGate-NewIOCP2/DesUtils.pas");
    Check(des.Contains("BS = 20", StringComparison.Ordinal) &&
          des.Contains("procedure EncryptDes_New", StringComparison.Ordinal) &&
          des.Contains("procedure DecryptDes_New", StringComparison.Ordinal),
        "RunGate DesUtils source declares both transforms over its 20-byte chaining block");

    string edSource = Read("RunGate-NewIOCP2/EDcode.pas");
    string edPort = Read("CSharpPort/staged/RunGate-NewIOCP2/EDcode.cs");
    Check(edSource.Contains("EDCODEBEIJING = 0", StringComparison.Ordinal) &&
          edSource.Contains("Result := Encode6BitBuf_N(Src, Dest, SrcLen, DestLen)", StringComparison.Ordinal) &&
          edSource.Contains("Result := Decode6BitBuf_N(Src, Dest, SrcLen, DestLen)", StringComparison.Ordinal),
        "RunGate EDcode source selects the plain N codec by default");
    Check(edPort.Contains("Encode6BitPlain", StringComparison.Ordinal) &&
          edPort.Contains("Decode6BitPlain", StringComparison.Ordinal),
        "RunGate EDcode candidate has managed plain codec implementations");

    string dllSource = Read("RunGate-NewIOCP2/DllUpdateCommon.pas");
    string dllPort = Read("CSharpPort/staged/RunGate-NewIOCP2/DllUpdateCommon.cs");
    string interfaceSection = dllSource.Split("implementation", StringSplitOptions.None)[0];
    Check(!interfaceSection.Contains("procedure ", StringComparison.OrdinalIgnoreCase) &&
          !interfaceSection.Contains("function ", StringComparison.OrdinalIgnoreCase) &&
          !interfaceSection.Contains("type\n", StringComparison.OrdinalIgnoreCase) &&
          !interfaceSection.Contains("const\n", StringComparison.OrdinalIgnoreCase) &&
          dllPort.Contains("namespace GameOfGeeM2.CSharp.RunGateNewIocp2;", StringComparison.Ordinal),
        "DllUpdateCommon source declares no API and candidate remains an empty namespace marker");
}

static void ValidateBagItemList()
{
    Check(Marshal.SizeOf<BagItemRecord>() == 16, "TBagItem packed layout is 16 bytes");
    using var items = new BagItemList(4);
    Check(items.Capacity >= 4, "constructor reserves at least the requested capacity");
    var thirty = items.Add(30);
    thirty.StdMode = 7;
    var ten = items.Add(10);
    var twenty = items.Add(20);
    Check(items.Find(30) == thirty && ((GameOfGeeM2.CSharp.RunGateNewIocp2.TBagItem)ten).MakeIndex == 10,
        "Add inserts in sorted order and Find returns the stored mutable object");
    Check(((GameOfGeeM2.CSharp.RunGateNewIocp2.TBagItem)twenty).MakeIndex == 20,
        "interior insertion retains its key");
    Check(ReferenceEquals(thirty, items.Add(30)) && thirty.StdMode == 7,
        "Add of an existing key returns its original item without clearing fields");
    items.Duplicates = true;
    Check(ReferenceEquals(thirty, items.Add(30)), "Add still suppresses an existing key when Duplicates is set");
    items.Remove(20);
    Check(items.Find(20) is null, "Remove by key removes the matching item");
    items.Delete(-1);
    items.Delete(99);
    Check(items.Count == 2, "Delete ignores indexes outside the list");
    items.Clear();
    Check(items.Count == 0, "Clear empties the item index");
}

static void ValidateSixBitCodec()
{
    byte[] plain = [0, 1, 2, 3, 4, 5];
    byte[] expected = [0x3c, 0x3c, 0x40, 0x3e, 0x3c, 0x6c, 0x4c, 0x41];
    byte[] common = CommonEDcode.Encode6BitBuf(plain);
    byte[] login = LoginGateEDcode.Encode6BitBuf(plain);
    byte[] runGate = new byte[RunGateEDcode.GetEncodeSize(plain.Length)];
    int runGateLength = RunGateEDcode.Encode6BitBuf(plain, runGate);
    Check(common.SequenceEqual(expected), "Common EDcode N codec emits the Delphi source-derived six-bit vector");
    Check(login.SequenceEqual(expected), "LoginGate EDcode N codec emits the same protocol vector");
    Check(runGateLength == expected.Length && runGate.SequenceEqual(expected),
        "RunGate EDcode N codec emits the same protocol vector");
    Check(CommonEDcode.Decode6BitBuf(expected).SequenceEqual(plain), "Common EDcode decodes the six-bit vector");
    Check(LoginGateEDcode.Decode6BitBuf(expected).SequenceEqual(plain), "LoginGate EDcode decodes the six-bit vector");
    byte[] decoded = new byte[plain.Length];
    Check(RunGateEDcode.Decode6BitBuf(expected, decoded) == plain.Length && decoded.SequenceEqual(plain),
        "RunGate EDcode decodes the six-bit vector");

    byte[] invalid = [0x00, 0x3c];
    byte[] cleared = [1, 2, 3];
    Check(RunGateEDcode.Decode6BitBuf(invalid, cleared) == 0 && cleared.SequenceEqual(new byte[3]),
        "RunGate EDcode clears destination and reports zero when the source byte is outside the source alphabet");
}

static void ValidateCandidateSurfaces()
{
    Type readOnlyBytes = typeof(ReadOnlySpan<byte>);
    Type writableBytes = typeof(Span<byte>);
    Check(typeof(RunGateDesNew2).GetMethod("DecryptDesNew2", [readOnlyBytes, writableBytes, typeof(string)]) is not null,
        "DesNew2 candidate exposes its byte-span decrypt overload");
    Check(typeof(ClientHgeDesUtils).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(string)]) is not null,
        "Client-HGE DesUtils candidate exposes its string-key encrypt overload");
    Check(typeof(LauncherDesUtils).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(string)]) is not null,
        "Launcher DesUtils candidate exposes its string-key encrypt overload");
    Check(typeof(LoginGateDesUtils).GetMethod("EncryptDes_New", [readOnlyBytes, writableBytes, typeof(int), typeof(string)]) is not null,
        "LoginGate DesUtils candidate exposes its size-bearing source-compatible overload");
    Check(typeof(M2EngineDesUtils).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(int), readOnlyBytes]) is not null,
        "M2Engine DesUtils candidate exposes its size-bearing byte-key overload");
    Check(typeof(MircroServerDesUtils).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, typeof(int), typeof(string)]) is not null,
        "MircroServer DesUtils candidate exposes its size-bearing string-key overload");
    Check(typeof(RunGateDesUtils).GetMethod("EncryptDesNew", [readOnlyBytes, writableBytes, readOnlyBytes]) is not null,
        "RunGate DesUtils candidate exposes its byte-key encrypt overload");
    Check(typeof(CommonEDcode).GetMethod("ZLibCompressBuffer", [readOnlyBytes]) is not null,
        "Common EDcode candidate exposes the assigned compression API");
    Check(typeof(LoginGateEDcode).GetMethod("Encode6BitBuf", [readOnlyBytes]) is not null,
        "LoginGate EDcode candidate exposes its assigned codec API");
    Check(typeof(RunGateEDcode).GetMethod("ZLibCompressBuffer", [readOnlyBytes]) is not null,
        "RunGate EDcode candidate exposes its assigned compression API");
}
