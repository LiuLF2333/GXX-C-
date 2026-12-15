using System.Buffers.Binary;
using System.Text.Json;
using GameOfGeeM2.CSharp.MicroServer;
using GameOfGeeM2.CSharp.MircroServer;

string gameRoot = FindGameRoot();
ValidateAssignment(gameRoot);
ValidateSourceEvidence(gameRoot);
ValidateProtectFileManager();
ValidateShareData();
ValidateQqwryLookup();
ValidatePortHeader();
ValidateGateCountNarrowing();
ValidateAsyncCallCandidates();
Console.WriteLine("Wave13 manifest_076 Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "MircroServer", "DelphiSource", "uPortListener.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateAssignment(string root)
{
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "076");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["MircroServer\\DelphiSource\\uPortListener.pas"] = ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uPortListener.cs"],
        ["MircroServer\\DelphiSource\\uProtectFileManager.pas"] = ["CSharpPort\\staged\\MicroServer\\uProtectFileManager.cs"],
        ["MircroServer\\DelphiSource\\uQqwryLookup.pas"] = ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uQqwryLookup.cs"],
        ["MircroServer\\DelphiSource\\uShareData.pas"] = ["CSharpPort\\staged\\MicroServer\\uShareData.cs"],
        ["RunGate-NewIOCP2\\AsyncCalls.pas"] =
        [
            "CSharpPort\\staged\\Client-HGE\\AsyncCalls.cs",
            "CSharpPort\\staged\\M2Engine\\AsyncCalls.cs",
            "CSharpPort\\staged\\RunGate-NewIOCP2\\AsyncCalls.cs"
        ]
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 076 contains exactly its five assigned Pascal sources");
    int candidateCount = 0;
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? wanted) && candidates.SequenceEqual(wanted),
            $"task 076 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(root, source)), $"assigned Delphi source exists: {source}");
        foreach (string candidate in candidates)
        {
            Check(File.Exists(Path.Combine(root, candidate)), $"assigned candidate exists: {candidate}");
            candidateCount++;
        }
    }
    Check(candidateCount == 7, "all seven assigned staged candidates are covered");
}

static void ValidateSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Path.Combine(root, relative)).Replace("\r\n", "\n", StringComparison.Ordinal);
    string portSource = Read("MircroServer/DelphiSource/uPortListener.pas");
    string portCandidate = Read("CSharpPort/staged/MircroServer/DelphiSource/uPortListener.cs");
    Check(portSource.Contains("MICRO_HEADER_SIZE", StringComparison.Ordinal) &&
          portSource.Contains("CM_UPDATEBUFFER", StringComparison.Ordinal) &&
          portSource.Contains("WM_UPDATE_STOP", StringComparison.Ordinal) &&
          portCandidate.Contains("public const int Size = 20", StringComparison.Ordinal) &&
          portCandidate.Contains("ReadUInt32LittleEndian(source[16..])", StringComparison.Ordinal) &&
          portCandidate.Contains("public sealed class PortListener", StringComparison.Ordinal),
        "listener source framing and request handling have a compiled C# counterpart");

    string protectSource = Read("MircroServer/DelphiSource/uProtectFileManager.pas");
    string protectCandidate = Read("CSharpPort/staged/MicroServer/uProtectFileManager.cs");
    Check(protectSource.Contains("Format('file%.3d'", StringComparison.Ordinal) &&
          protectSource.Contains("Ini.WriteInteger(Key, IntToStr(J + 1), Rec.Items(J))", StringComparison.Ordinal) &&
          protectSource.Contains("Ini.ReadSectionValues(Key, L)", StringComparison.Ordinal) &&
          protectCandidate.Contains("private static string FileKey(int number)", StringComparison.Ordinal) &&
          protectCandidate.Contains("ini.ReadSectionValues(key)", StringComparison.Ordinal),
        "protect-file persistence preserves Delphi section/key layout");

    string qqSource = Read("MircroServer/DelphiSource/uQqwryLookup.pas");
    string qqCandidate = Read("CSharpPort/staged/MircroServer/DelphiSource/uQqwryLookup.cs");
    Check(qqSource.Contains("Area := Trim(List[2]) + Trim(List[3])", StringComparison.Ordinal) &&
          qqSource.Contains("if Mode = 1 then", StringComparison.Ordinal) &&
          qqCandidate.Contains("ReadUInt24", StringComparison.Ordinal) &&
          qqCandidate.Contains("fields[2].Trim() + fields[3].Trim()", StringComparison.Ordinal) &&
          qqCandidate.Contains("byte[] directCountry = ReadCString(recordOffset + 4)", StringComparison.Ordinal),
        "QQWry candidate preserves offset width, direct record mode, and output concatenation");

    string shareSource = Read("MircroServer/DelphiSource/uShareData.pas");
    string shareCandidate = Read("CSharpPort/staged/MicroServer/uShareData.cs");
    Check(shareSource.Contains("Byte(NativeInt(AList.Objects[I])) = Ord(skPak)", StringComparison.Ordinal) &&
          shareSource.Contains("FileName := AAppPath + 'pak.txt'", StringComparison.Ordinal) &&
          shareSource.Contains("ADict.AddOrSetValue(LowerCase(Head), Pwd)", StringComparison.Ordinal) &&
          shareCandidate.Contains("(byte)entry.Kind == (byte)ShareKind.Pak", StringComparison.Ordinal) &&
          shareCandidate.Contains("path + \"pak.txt\"", StringComparison.Ordinal) &&
          shareCandidate.Contains("head.ToLower(CultureInfo.CurrentCulture)", StringComparison.Ordinal),
        "shared-resource kind, pak.txt path, and lower-case password keys follow the Delphi source");

    string asyncSource = Read("RunGate-NewIOCP2/AsyncCalls.pas");
    Check(asyncSource.Contains("procedure SetMaxAsyncCallThreads(MaxThreads: Integer)", StringComparison.Ordinal) &&
          asyncSource.Contains("function AsyncCallEx(Proc: TAsyncCallArgRecordProc; var Arg", StringComparison.Ordinal) &&
          asyncSource.Contains("function MsgAsyncMultiSyncEx", StringComparison.Ordinal),
        "Delphi AsyncCalls declarations identify thread, record, and message-aware wait behavior");
    string[] asyncPorts =
    [
        "CSharpPort/staged/Client-HGE/AsyncCalls.cs",
        "CSharpPort/staged/M2Engine/AsyncCalls.cs",
        "CSharpPort/staged/RunGate-NewIOCP2/AsyncCalls.cs"
    ];
    foreach (string relative in asyncPorts)
    {
        string candidate = Read(relative);
        Check(candidate.Contains("SetMaxAsyncCallThreads", StringComparison.Ordinal) &&
              candidate.Contains("public static class AsyncCalls", StringComparison.Ordinal) &&
              candidate.Contains("AsyncCall", StringComparison.Ordinal),
            $"{relative} carries the assigned async facade surface");
    }
    Check(Read(asyncPorts[0]).Contains("AsyncCallEx<T>", StringComparison.Ordinal) &&
          Read(asyncPorts[0]).Contains("MsgAsyncMultiSyncEx", StringComparison.Ordinal) &&
          Read(asyncPorts[1]).Contains("AsyncMultiSyncEx", StringComparison.Ordinal) &&
          Read(asyncPorts[2]).Contains("AsyncCallEx<T>", StringComparison.Ordinal) &&
          Read(asyncPorts[2]).Contains("MsgAsyncMultiSyncEx", StringComparison.Ordinal),
        "each async candidate retains its source-supported specialized wait or by-reference API");
}

static void ValidateProtectFileManager()
{
    var files = new FakeIniFactory();
    using var manager = new ProtectFileManager("C:\\app", files);
    ProtectFile? beta = manager.Add("beta.pak");
    ProtectFile? alpha = manager.Add("Alpha.pak");
    Check(beta is not null && alpha is not null && manager.Items(0).Name == "Alpha.pak" &&
          manager.Add("ALPHA.PAK") is null, "protect files are sorted and duplicate names are case-insensitive");
    Check(alpha!.AddIndex(12) && alpha.AddIndex(3) && !alpha.AddIndex(12) &&
          alpha.Items(0) == 3 && alpha.Items(1) == 12, "protect-file image indexes are unique and sorted");
    manager.Save();
    Check(files.Ini.ReadInteger("setup", "count", -1) == 2 &&
          files.Ini.ReadString("setup", "file001", "") == "Alpha.pak" &&
          files.Ini.ReadSectionValues("file001").Count == 2,
        "save writes Delphi setup/fileNNN metadata and index sections");

    var restored = new ProtectFileManager("C:\\app", files);
    restored.Load();
    Check(restored.Count == 2 && restored.Items(0).Name == "Alpha.pak" &&
          restored.Items(0).Count == 2 && restored.Items(0).Items(0) == 3,
        "load restores sorted resource entries and saved indexes");
    restored.Dispose();
}

static void ValidateShareData()
{
    List<SharedResourceEntry>? shares = null;
    Dictionary<string, string>? passwords = null;
    UShareData.EnsureShareContainers(ref shares, ref passwords);
    shares!.Add(new SharedResourceEntry("Data\\ONE.PAK", ShareKind.Pak));
    shares.Add(new SharedResourceEntry("Data\\map.wzl", ShareKind.Wzl));
    var source = new FakePasswordFiles("C:\\app\\pak.txt", ["Data\\ONE.PAK|cipher", "ignored", "empty|", "Second|secret|tail"]);
    UShareData.LoadSharePasswords(shares, passwords, "C:\\app\\", source);
    Check(passwords!.Count == 3 && passwords["Data\\ONE.PAK"] == "" &&
          passwords["data\\one.pak"] == "cipher" && passwords["second"] == "secret|tail",
        "pak passwords seed pak entries, ignore malformed/empty rows, and keep text after first delimiter");
    var sinkItems = new List<SharedResourceEntry>();
    UShareData.AddSharedResource(new SharedResourceListSink(sinkItems), "x.pak", ShareKind.Pak);
    Check(sinkItems.Count == 1 && sinkItems[0].Kind == ShareKind.Pak, "share sink retains the one-byte category ordinal");
}

static void ValidateQqwryLookup()
{
    string path = Path.Combine(Path.GetTempPath(), "manifest076-qqwry-" + Guid.NewGuid().ToString("N") + ".dat");
    byte[] data = new byte[33];
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0, 4), 8);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4, 4), 8);
    data[8] = 0; data[9] = 0; data[10] = 0; data[11] = 0;
    data[12] = 15; data[13] = 0; data[14] = 0;
    data[15] = 255; data[16] = 255; data[17] = 255; data[18] = 255;
    "Country\0Area\0"u8.CopyTo(data.AsSpan(19));
    File.WriteAllBytes(path, data);
    try
    {
        using var lookup = new QQWryLookup(path);
        Check(lookup.RecordCount == 1 && lookup.Lookup("1.2.3.4") == "CountryArea",
            "QQWry reads a single-record database and concatenates trimmed country and area");
    }
    finally
    {
        File.Delete(path);
    }
}

static void ValidatePortHeader()
{
    byte[] bytes = new byte[MicroClientHeader.Size];
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), MicroClientHeader.SocketFlag);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 0x12345678);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8, 2), MicroProtocolIds.CmUpdateBuffer);
    bytes[10] = (byte)MicroDataType.ImagePak;
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12, 4), 17);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), 9);
    MicroClientHeader header = MicroClientHeader.Read(bytes);
    Check(header.MsgFlag == MicroClientHeader.SocketFlag && header.RequestId == 0x12345678 &&
          header.Ident == MicroProtocolIds.CmUpdateBuffer && header.DataType == MicroDataType.ImagePak &&
          header.Index == 17 && header.DataLength == 9,
        "listener header parser reads the source's 20-byte little-endian framing");
}

static void ValidateGateCountNarrowing()
{
    var addConnections = typeof(MicroPortRuntime).GetMethod(
        "AddUpdateConnection", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
        ?? throw new MissingMethodException("MicroPortRuntime.AddUpdateConnection");
    addConnections.Invoke(null, [65537]);
    try
    {
        GateRecord? reply = null;
        using var session = new GateProtocolSession(record => reply = record);
        byte[] request = new byte[GateRecord.Size];
        new GateRecord(GateRecord.ExpectedMagic, GateRecord.RequestIdent, 0, 0, 0).Write(request);
        session.Receive(request);
        Check(reply is { Ident: GateRecord.ReplyIdent, Count: 1 },
            "gate update connection count narrows to Word modulo 65536 like Delphi");
    }
    finally
    {
        addConnections.Invoke(null, [-65537]);
    }
}

static void ValidateAsyncCallCandidates()
{
    var clientCall = GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncCall((Func<int>)(() => 11));
    var engineCall = GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncCall((Func<int>)(() => 22));
    var gateCall = GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncCall((Func<int>)(() => 33));
    Check(clientCall.Sync() == 11 && clientCall.Finished &&
          engineCall.Sync() == 22 && engineCall.Finished &&
          gateCall.Sync() == 33 && gateCall.Finished(),
        "each task 076 AsyncCalls candidate schedules and synchronizes a function");

    uint engineWait = GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncMultiSyncEx(
        [GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncCall((Func<int>)(() => 44))], [], waitAll: true);
    Check(engineWait == 0, "engine async candidate waits using its managed multi-call API");

    var clientValue = new GameOfGeeM2.CSharp.ClientHge.AsyncCalls.RefCell<int>(2);
    var clientRecordCall = GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncCallEx<int>(
        (ref int item) => { item += 2; return 0; }, clientValue);
    clientRecordCall.Sync();
    Check(clientValue.Value == 4, "client async candidate updates a ref-cell argument after synchronization");

    var value = new GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncValue<int>(4);
    var recordCall = GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncCallEx<int>(
        (ref int item) => { item += 3; return 0; }, value);
    recordCall.Sync();
    Check(value.Value == 7, "record-style async call exposes the updated mutable value after Sync");
}

sealed class FakeIniFactory : IProtectFileIniFactory
{
    public FakeIni Ini { get; } = new();
    public bool FileExists(string path) => true;
    public IProtectFileIni Open(string path) => Ini;
}

sealed class FakeIni : IProtectFileIni
{
    private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> ReadSections() => _sections.Keys.ToArray();
    public void EraseSection(string section) => _sections.Remove(section);
    public int ReadInteger(string section, string key, int defaultValue) =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out string? text) &&
        int.TryParse(text, out int result) ? result : defaultValue;
    public string ReadString(string section, string key, string defaultValue) =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out string? result) ? result : defaultValue;
    public IReadOnlyList<KeyValuePair<string, string>> ReadSectionValues(string section) =>
        _sections.TryGetValue(section, out var values) ? values.ToArray() : Array.Empty<KeyValuePair<string, string>>();
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void WriteString(string section, string key, string value)
    {
        if (!_sections.TryGetValue(section, out var values)) _sections.Add(section, values = new(StringComparer.OrdinalIgnoreCase));
        values[key] = value;
    }
    public void Dispose() { }
}

sealed class FakePasswordFiles(string expectedPath, IReadOnlyList<string> lines) : ISharePasswordFileSource
{
    public bool FileExists(string fileName) => fileName == expectedPath;
    public IReadOnlyList<string> ReadAllLines(string fileName) => lines;
}
