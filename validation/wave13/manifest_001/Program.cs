using System.IO.Compression;
using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Bass;

string gameRoot = FindGameRoot();
ValidateAssignmentManifest(gameRoot);
ValidateSourceEvidence(gameRoot);
ValidateHealthNumbers();
ValidateAxeMonFrames();
ValidateAsyncCallCandidates();
ValidateBassConstants();
ValidateEmbeddedBassPayload(gameRoot);
ValidateDllLoaderCandidate();
Console.WriteLine("Wave13 manifest_001 production-linked checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void ValidateAssignmentManifest(string root)
{
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(root, "CSharpPort", "validation", "wave11", "audit-assignments.json")));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "001");
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == 5, "manifest_001 is exactly the assigned five Pascal sources");

    int candidateCount = 0;
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(File.Exists(Path.Combine(root, source)), $"assigned Pascal source exists: {source}");
        foreach (JsonElement candidate in file.GetProperty("stagedCandidates").EnumerateArray())
        {
            string staged = candidate.GetString()!;
            Check(File.Exists(Path.Combine(root, staged)), $"assigned staged candidate exists: {staged}");
            candidateCount++;
        }
    }
    Check(candidateCount == 7, "all seven candidate files across the five sources are present");
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Client-HGE", "Actor.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Path.Combine(root, relative)).Replace("\r\n", "\n", StringComparison.Ordinal);
    string actorSource = Read("Client-HGE/Actor.pas");
    string actorPort = Read("CSharpPort/staged/Client-HGE/Actor.cs");
    Check(actorSource.Contains("NumberTypeIndexs:array[TNumberType] of Integer = (0, 1, 2, 3, 4, 14, 24, 34, 44, 54)", StringComparison.Ordinal) &&
          actorSource.Contains("NumberTypeCounts:array[TNumberType] of Integer = (1, 1, 1, 1, 10, 10, 10, 10, 10, 10)", StringComparison.Ordinal) &&
          actorSource.Contains("THealthNumberArray = array[0..64] of THealthNumber", StringComparison.Ordinal),
        "Actor source defines ten health-number groups over 65 slots");
    Check(actorPort.Contains("Capacity = 65", StringComparison.Ordinal) &&
          actorPort.Contains("Starts = { 0, 1, 2, 3, 4, 14, 24, 34, 44, 54 }", StringComparison.Ordinal) &&
          actorPort.Contains("Counts = { 1, 1, 1, 1, 10, 10, 10, 10, 10, 10 }", StringComparison.Ordinal),
        "Actor port retains source pool bounds and group layout");
    Check(actorSource.Contains("ndsStayFadeOut:begin", StringComparison.Ordinal) &&
          actorPort.Contains("case HealthNumberDrawStyle.StayFadeOut:", StringComparison.Ordinal),
        "Actor port contains the source's stay/fade animation branch");
    Check(actorSource.Contains("procedure TActor.ShowHealthNumber;", StringComparison.Ordinal) &&
          actorSource.Contains("HealthNumber.nHeight := 0;", StringComparison.Ordinal) &&
          actorPort.Contains("internal void ClearSurfaces()", StringComparison.Ordinal) &&
          actorPort.Split("internal void ClearSurfaces()", StringSplitOptions.None)[1]
              .Split("    }", StringSplitOptions.None)[0].Contains("Height = 0", StringComparison.Ordinal),
        "hidden health labels clear width, height, and image indexes like the source renderer");

    string asyncSource = Read("Client-HGE/AsyncCalls.pas");
    Check(asyncSource.Contains("procedure SetMaxAsyncCallThreads(MaxThreads: Integer)", StringComparison.Ordinal) &&
          asyncSource.Contains("function AsyncCallEx(Proc: TAsyncCallArgRecordProc; var Arg", StringComparison.Ordinal) &&
          asyncSource.Contains("function MsgAsyncMultiSyncEx", StringComparison.Ordinal),
        "AsyncCalls Pascal API evidence includes thread limits, record calls, and message-aware waits");
    string[] asyncPorts =
    [
        "CSharpPort/staged/Client-HGE/AsyncCalls.cs",
        "CSharpPort/staged/M2Engine/AsyncCalls.cs",
        "CSharpPort/staged/RunGate-NewIOCP2/AsyncCalls.cs"
    ];
    foreach (string relative in asyncPorts)
    {
        string port = Read(relative);
        Check(port.Contains("SetMaxAsyncCallThreads", StringComparison.Ordinal) &&
              port.Contains("AsyncCall", StringComparison.Ordinal),
            $"{relative} exposes the staged asynchronous-call facade");
    }

    string axeSource = Read("Client-HGE/AxeMon.pas");
    string axePort = Read("CSharpPort/staged/Client-HGE/AxeMon.cs");
    Check(axeSource.Contains("function TMon27_3.GetDefaultFrame", StringComparison.Ordinal) &&
          axeSource.Contains("function TFireDragonGuard.GetDefaultFrame", StringComparison.Ordinal) &&
          axeSource.Contains("function TMon38_X.GetDefaultFrame", StringComparison.Ordinal) &&
          axePort.Contains("Mon27_3", StringComparison.Ordinal) &&
          axePort.Contains("FireDragonGuard", StringComparison.Ordinal) &&
          axePort.Contains("Mon38_X", StringComparison.Ordinal),
        "AxeMon source overrides have corresponding selected pose strategies in the port");

    string bassSource = Read("Client-HGE/Bass/Bass.pas");
    string bassPort = Read("CSharpPort/staged/Client-HGE/Bass/Bass.cs");
    Check(bassSource.Contains("BASSVERSION = $204", StringComparison.Ordinal) &&
          bassPort.Contains("BASSVERSION = 0x204", StringComparison.Ordinal) &&
          bassSource.Contains("BASS_SAMPLE_LOOP = 4", StringComparison.Ordinal) &&
          bassPort.Contains("BASS_SAMPLE_LOOP = 4", StringComparison.Ordinal) &&
          bassSource.Contains("function BASS_SPEAKER_N(n: DWORD): DWORD", StringComparison.Ordinal) &&
          bassPort.Contains("BASS_SPEAKER_N(uint n)", StringComparison.Ordinal),
        "BASS version, sample flag, and speaker helper match the Pascal declarations");
    Check(bassSource.Contains("Stream := GetDllStream", StringComparison.Ordinal) &&
          bassSource.Contains("BassDllLoader.Load(Stream)", StringComparison.Ordinal) &&
          bassPort.Contains("NativeLibrary.Load(\"bass.dll\")", StringComparison.Ordinal) &&
          bassPort.Contains("BASSVERSION = 0x204", StringComparison.Ordinal),
        "scope gap recorded: the Pascal unit has additional native interop beyond declarations and payload, and its initialization path differs from the staged wrapper");

    string payloadSource = Read("Client-HGE/Bass/BassDllFiles.pas");
    string payloadPort = Read("CSharpPort/staged/Client-HGE/Bass/BassDllFiles.cs");
    Check(payloadSource.Contains("BassDllFile: array[0..97778 - 1] of Byte", StringComparison.Ordinal) &&
          payloadPort.Contains("CompressedLength = 97778", StringComparison.Ordinal) &&
          payloadPort.Contains("UncompressedLength = 100408", StringComparison.Ordinal),
        "embedded BASS DLL compressed and expanded lengths match the source declarations");
}

static void ValidateHealthNumbers()
{
    var pool = new HealthNumberPool();
    Check(pool.Add(HealthNumberType.Miss, -123, -1, 204, HealthNumberDrawStyle.FastExit,
        90, 70, 100, pluginEnabled: false, clientShowMoveLabel: false, userShowMoveLabel: false),
        "the miss number is accepted before ordinary feature gates");
    HealthNumberSnapshot miss = pool.Snapshot()[(int)HealthNumberType.Miss];
    Check(miss.Text == "123" && miss.OffsetX == 0 && miss.OffsetY == 0 && miss.StartTick == 100,
        "miss slot stores the absolute label and source timing/position fields");

    Check(!pool.Add(HealthNumberType.Hp, 0, 0, 0, HealthNumberDrawStyle.Normal, 5, 20, 100, true, true, true),
        "zero ordinary numbers are suppressed");
    Check(pool.Add(HealthNumberType.TextHp, 25, 1, 500, HealthNumberDrawStyle.Normal, 0, 40, 100, true, true, true) &&
          pool.Add(HealthNumberType.TextHp, 30, 1, 500, HealthNumberDrawStyle.Normal, 0, 40, 101, true, true, true),
        "grouped text health numbers are accepted");
    var active = pool.Snapshot().Skip(4).Take(10).Where(item => item.Text.Length > 0).ToArray();
    Check(active.Length == 2 && active[0].OffsetY < active[1].OffsetY,
        "overlapping grouped labels fan upward across adjacent slots");

    Check(pool.Add(HealthNumberType.Hp, 9, 1, 50, HealthNumberDrawStyle.Normal, 3, 100, 200, true, true, true),
        "ordinary label accepted when all source gates pass");
    pool.Update(200, moveSpeed: 1, baseOffsetY: 100, enabled: false);
    HealthNumberSnapshot hidden = pool.Snapshot()[0];
    Check(hidden.Text == "9" && hidden.Width == 0 && hidden.Height == 0 && hidden.ImageIndexes.Count == 0,
        "hiding labels clears cached geometry/images while preserving active number text");
    pool.Update(201, moveSpeed: 1, baseOffsetY: 100, enabled: true);
    HealthNumberSnapshot hp = pool.Snapshot()[0];
    Check(hp.OffsetX == 4 && hp.OffsetY == 99 && hp.LastUpdateTick == 201,
        "normal health number advances one pixel diagonally at the elapsed tick");
}

static void ValidateAxeMonFrames()
{
    var data = new FakeAxeMonActionData();
    var state = new AxeMonPoseState(AxeMonPoseStrategy.SkeletonOma, 1, 31, -1, 3,
        IsDead: false, IsSkeleton: false, StoneMode: false, CurrentDefaultFrame: -1,
        DefaultFrameCount: 0, BodyOffset: 0, DownDrawLevel: 0, IsDigUp: false, BaseDefaultFrame: 99);
    AxeMonPoseResult stand = AxeMonFrameCalculator.GetDefaultFrame(state, data);
    Check(stand.Frame == 118 && stand.DefaultFrameCount == 4,
        "directional stand frame uses source action frame and skip data with a negative frame reset");

    AxeMonPoseResult remap = AxeMonFrameCalculator.GetDefaultFrame(state with
    {
        Strategy = AxeMonPoseStrategy.Mon27_3,
        Race = 201
    }, data);
    Check(remap.Appearance == 258, "Mon27_3 race 201 maps to appearance 258 outside stone mode");

    AxeMonPoseResult inherited = AxeMonFrameCalculator.GetDefaultFrame(state with
    {
        Strategy = AxeMonPoseStrategy.Mon38_X,
        Appearance = 630,
        IsDigUp = false
    }, data);
    Check(inherited.Frame == 250, "Mon38_X appearance 630 uses critical start plus ten frames per direction");

    AxeMonPoseResult guard = AxeMonFrameCalculator.GetDefaultFrame(state with
    {
        Strategy = AxeMonPoseStrategy.FireDragonGuard
    }, data);
    Check(guard.Frame == 103 && guard.BodyOffset == 27,
        "fire-dragon guard uses stand start plus direction and refreshes body offset");
}

static void ValidateAsyncCallCandidates()
{
    GameOfGeeM2.CSharp.ClientHge.IAsyncCall clientCall =
        GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncCall((Func<int>)(() => 11));
    Check(clientCall.Sync() == 11 && clientCall.Finished, "Client-HGE AsyncCalls executes and completes a function");

    GameOfGeeM2.CSharp.M2Engine.IAsyncCall engineCall =
        GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncCall((Func<int>)(() => 22));
    Check(engineCall.Sync() == 22 && engineCall.Finished, "M2Engine AsyncCalls executes and completes a function");

    GameOfGeeM2.CSharp.RunGateNewIocp2.IAsyncCall gateCall =
        GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncCall((Func<int>)(() => 33));
    Check(gateCall.Sync() == 33 && gateCall.Finished(), "RunGate AsyncCalls executes and completes a function");
}

static void ValidateBassConstants()
{
    Check(Bass.BASSVERSION == 0x204 && Bass.BASS_SAMPLE_LOOP == 4 && Bass.BASS_STREAM_AUTOFREE == 0x40000,
        "BASS constants are surfaced with the expected unsigned values");
    Check(Bass.BASS_SPEAKER_N(3) == 0x03000000, "BASS speaker helper shifts the channel index into the high byte");
}

static void ValidateEmbeddedBassPayload(string root)
{
    string source = File.ReadAllText(Path.Combine(root, "Client-HGE", "Bass", "BassDllFiles.pas"));
    int declaration = source.IndexOf("BassDllFile: array", StringComparison.Ordinal);
    int arrayStart = source.IndexOf('(', declaration);
    int arrayEnd = source.IndexOf(");", arrayStart, StringComparison.Ordinal);
    Check(declaration >= 0 && arrayStart >= 0 && arrayEnd > arrayStart, "Pascal BASS byte array boundaries are present");
    string arrayText = source[arrayStart..arrayEnd];
    byte[] sourceCompressed = System.Text.RegularExpressions.Regex.Matches(arrayText, @"\$([0-9A-Fa-f]{2})")
        .Select(match => Convert.ToByte(match.Groups[1].Value, 16)).ToArray();
    Check(sourceCompressed.Length == 97778, "Pascal embedded compressed payload has its declared byte count");

    using var sourceInput = new MemoryStream(sourceCompressed, writable: false);
    using var sourceInflater = new ZLibStream(sourceInput, CompressionMode.Decompress);
    using var expectedDll = new MemoryStream();
    sourceInflater.CopyTo(expectedDll);

    using MemoryStream actualDll = BassDllFiles.GetDllStream() ?? throw new InvalidOperationException("staged BASS payload did not inflate");
    Check(expectedDll.Length == 100408 && actualDll.Length == expectedDll.Length,
        "both embedded payloads expand to the declared DLL size");
    Check(expectedDll.ToArray().AsSpan().SequenceEqual(actualDll.ToArray()),
        "staged embedded DLL bytes exactly match the Pascal zlib payload");
    Check(actualDll.Length >= 2 && actualDll.ToArray()[0] == (byte)'M' && actualDll.ToArray()[1] == (byte)'Z',
        "expanded payload is a Windows DLL image");
}

static void ValidateDllLoaderCandidate()
{
    using var loader = new DllLoader();
    Check(!loader.Load(null!) && !loader.IsLoaded,
        "DLL loader preserves the source's nil-stream false return");
    Check(loader.FindExport("missing") == IntPtr.Zero &&
          loader.FindExportPerIndex(0) == IntPtr.Zero && loader.GetExportList().Count == 0,
        "empty DLL loader resolves no exports");
}

sealed class FakeAxeMonActionData : IAxeMonActionData
{
    public AxeMonPoseResult GetBaseDefaultFrame(in AxeMonPoseState state) => new(state.BaseDefaultFrame);

    public bool TryGetActions(int race, int appearance, out AxeMonActions actions)
    {
        actions = new AxeMonActions(
            Stand: new AxeMonAction(100, 4, 2),
            Die: new AxeMonAction(200, 6, 1),
            Death: new AxeMonAction(300, 3, 0),
            Critical: new AxeMonAction(220, 8, 2));
        return true;
    }

    public int GetBodyOffset(int appearance) => 27;
}
