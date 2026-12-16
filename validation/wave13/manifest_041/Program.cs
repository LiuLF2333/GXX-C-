using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string gameRoot = FindGameRoot();
ValidateAssignment(gameRoot);
ValidateAsyncCallCandidates();
ValidateBoxCandidate();
ValidateCastleCandidate();
ValidatePickupCandidate();
await ValidateDataEngineCandidate();
Console.WriteLine("Wave13 manifest_041 checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "AsyncCalls.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateAssignment(string gameRoot)
{
    string assignmentPath = Path.Combine(gameRoot, "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument assignments = JsonDocument.Parse(File.ReadAllText(assignmentPath));
    JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "041");
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == 5, "task 041 contains exactly five Pascal source entries");
    int candidates = 0;
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(File.Exists(Path.Combine(gameRoot, source)), $"assigned Delphi source exists: {source}");
        foreach (JsonElement candidate in file.GetProperty("stagedCandidates").EnumerateArray())
        {
            string relative = candidate.GetString()!.Replace('\\', Path.DirectorySeparatorChar);
            Check(File.Exists(Path.Combine(gameRoot, relative)), $"assigned staged candidate exists: {relative}");
            candidates++;
        }
    }
    Check(candidates == 7, "task 041 has seven staged candidates, including all three AsyncCalls copies");

    string asyncSource = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "AsyncCalls.pas"));
    Check(asyncSource.Contains("MAXIMUM_ASYNC_WAIT_OBJECTS = MAXIMUM_WAIT_OBJECTS - 3", StringComparison.Ordinal) &&
          asyncSource.Contains("WAIT_TIMEOUT", StringComparison.Ordinal) &&
          asyncSource.Contains("WAIT_FAILED", StringComparison.Ordinal),
        "Delphi AsyncCalls defines the wait-set cap and Windows wait result contract");
    string boxSource = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "Boxs.pas"));
    Check(boxSource.Contains("CompareText(pTBoxItem(Items[I]).ItemName, ItemName) = 0", StringComparison.Ordinal) &&
          boxSource.Contains("if BoxList.Add(Box) = Idx", StringComparison.Ordinal),
        "Delphi box lookups are case-insensitive and loads require contiguous indexes");
    string castleSource = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "Castle.pas"));
    Check(castleSource.Contains("abs(m_nHomeX - nX) < m_nWarRangeX", StringComparison.Ordinal) &&
          castleSource.Contains("(not PlayObject.m_boDeath) and (PlayObject.m_MyGuild <> Guild)", StringComparison.Ordinal),
        "Delphi castle area and capture occupancy checks are strict");
    string pickupSource = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "ClientPickItemsCfg.pas"));
    Check(pickupSource.Contains("if BufLen mod 2 <> 0 then", StringComparison.Ordinal) &&
          pickupSource.Contains("Move(Buf^, FItems[0], BufLen)", StringComparison.Ordinal),
        "Delphi pickup data ignores odd-sized payloads and copies packed words");
    string dataSource = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "DataEngn.pas"));
    string wireSource = File.ReadAllText(Path.Combine(gameRoot, "Common", "Grobal2.pas"));
    string crcSource = File.ReadAllText(Path.Combine(Directory.GetParent(gameRoot)!.FullName, "Common", "CheckCrc.pas"));
    Check(dataSource.Contains("FreeMem(TaskInfo.Buf, TaskInfo.BufLen)", StringComparison.Ordinal) &&
          dataSource.Contains("for I := FTaskList.Count - 1 downto 0 do", StringComparison.Ordinal) &&
          wireSource.Contains("TDBMsgHeader = packed record", StringComparison.Ordinal) &&
          wireSource.Contains("RUNGATECODE = $AA55AA55", StringComparison.Ordinal) &&
          crcSource.Contains("nCrc := $DBC66688", StringComparison.Ordinal),
        "Delphi database source defines queued-task ownership, packed framing, and its CRC seed");
}

static void ValidateAsyncCallCandidates()
{
    using var signaled = new ManualResetEvent(initialState: true);
    using var unsignaled = new ManualResetEvent(initialState: false);
    WaitHandle[] oversized = Enumerable.Range(0, 62).Select(_ => new ManualResetEvent(initialState: true)).ToArray();
    try
    {
        GameOfGeeM2.CSharp.ClientHge.AsyncCalls.SetMaxAsyncCallThreads(0);
        var clientCall = GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncCall((Func<int>)(() => 11));
        Check(clientCall.Sync() == 11 && clientCall.Finished, "Client-HGE candidate runs and completes calls");
        Check(GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncMultiSync(Array.Empty<GameOfGeeM2.CSharp.ClientHge.IAsyncCall>()) == 0xFFFFFFFFu,
            "Client-HGE empty wait set returns WAIT_FAILED");
        Check(GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.ClientHge.IAsyncCall>(), new[] { signaled }, waitAll: false, milliseconds: 0) == 0,
            "Client-HGE wait-any returns a signaled handle index");
        Check(GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.ClientHge.IAsyncCall>(), new[] { unsignaled }, waitAll: false, milliseconds: 1) == 258,
            "Client-HGE timeout returns WAIT_TIMEOUT");
        Check(GameOfGeeM2.CSharp.ClientHge.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.ClientHge.IAsyncCall>(), oversized, waitAll: false, milliseconds: 0) == 0xFFFFFFFFu,
            "Client-HGE enforces the 61-object Delphi wait limit");

        GameOfGeeM2.CSharp.M2Engine.AsyncCalls.SetMaxAsyncCallThreads(0);
        var engineCall = GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncCall((Func<int>)(() => 22));
        Check(engineCall.Sync() == 22 && engineCall.Finished, "M2Engine candidate runs and completes calls");
        Check(GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncMultiSync(Array.Empty<GameOfGeeM2.CSharp.M2Engine.IAsyncCall>()) == 0xFFFFFFFFu,
            "M2Engine empty wait set returns WAIT_FAILED");
        Check(GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.M2Engine.IAsyncCall>(), new[] { signaled }, waitAll: false, millisecondsTimeout: 0) == 0,
            "M2Engine wait-any returns a signaled handle index");
        Check(GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.M2Engine.IAsyncCall>(), new[] { unsignaled }, waitAll: false, millisecondsTimeout: 1) == 258,
            "M2Engine timeout returns WAIT_TIMEOUT");
        Check(GameOfGeeM2.CSharp.M2Engine.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.M2Engine.IAsyncCall>(), oversized, waitAll: false, millisecondsTimeout: 0) == 0xFFFFFFFFu,
            "M2Engine enforces the 61-object Delphi wait limit");

        GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.SetMaxAsyncCallThreads(0);
        var gateCall = GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncCall((Func<int>)(() => 33));
        Check(gateCall.Sync() == 33 && gateCall.Finished(), "RunGate candidate runs and completes calls");
        Check(GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncMultiSync(Array.Empty<GameOfGeeM2.CSharp.RunGateNewIocp2.IAsyncCall>()) == 0xFFFFFFFFu,
            "RunGate empty wait set returns WAIT_FAILED");
        Check(GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.RunGateNewIocp2.IAsyncCall>(), new[] { signaled }, waitAll: false, millisecondsTimeout: 0) == 0,
            "RunGate wait-any returns a signaled handle index");
        Check(GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.RunGateNewIocp2.IAsyncCall>(), new[] { unsignaled }, waitAll: false, millisecondsTimeout: 1) == 258,
            "RunGate timeout returns WAIT_TIMEOUT");
        Check(GameOfGeeM2.CSharp.RunGateNewIocp2.AsyncCalls.AsyncMultiSyncEx(
                Array.Empty<GameOfGeeM2.CSharp.RunGateNewIocp2.IAsyncCall>(), oversized, waitAll: false, millisecondsTimeout: 0) == 0xFFFFFFFFu,
            "RunGate enforces the 61-object Delphi wait limit");
    }
    finally
    {
        foreach (WaitHandle handle in oversized) handle.Dispose();
    }
}

static void ValidateBoxCandidate()
{
    var rows = new BoxItemList();
    var first = new BoxItem("Potion", 3);
    var second = new BoxItem("POTION", 4);
    rows.Add(first);
    rows.Add(second);
    Check(ReferenceEquals(rows.GetByName("potion"), first) && rows.DeleteByName("PoTiOn", 3) && rows.Count == 1,
        "BoxItemList performs Delphi-style case-insensitive first-match lookup and deletion");

    string directory = Path.Combine(Path.GetTempPath(), "manifest041-box-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new BoxStorageOptions(directory, Path.Combine(directory, "BoxsList.txt"))
        {
            TextEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };
        File.WriteAllLines(options.ListFile, ["0", "2"], options.TextEncoding);
        File.WriteAllLines(Path.Combine(directory, "0.txt"),
            ["1 10 20 30 40 50 60 7", "经验(250) 0 250", "vOiCe(8) 0 8", "Potion 1 3"], options.TextEncoding);
        File.WriteAllLines(Path.Combine(directory, "2.txt"), ["0 0 0 0 0 0 0 0"], options.TextEncoding);
        var boxes = new BoxList(options, new FakeBoxRuntime());
        boxes.LoadFromFile();
        Check(boxes.Count == 1 && boxes[0].Settings.Gold == 10 && boxes[0].Give[0].ItemCount == 250 &&
              boxes[0].Give[1].ItemName == "Voice" && boxes[0].Give[1].ItemCount == 8 && boxes[0].NoGive[0].ItemCount == 3,
            "BoxList loads special quantities, categories, and stops on a source-numbering gap");
        var result = new BoxClientItem();
        BoxSet settings = boxes.GetBoxItem(0, 0, 91, ref result);
        Check(settings.Gold == 10 && result.MakeIndex == 91 && result.Standard.Looks == 1186 && result.Standard.Price == 250,
            "BoxList creates the Delphi experience client-item record");
        boxes.SaveToFile();
        Check(File.ReadAllLines(Path.Combine(directory, "0.txt"), options.TextEncoding)
                .Contains("Voice(8)\t0\t8", StringComparer.Ordinal),
            "BoxList writes configured special-item prefixes with Delphi's case-insensitive comparison");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void ValidateCastleCandidate()
{
    var runtime = new FakeCastleRuntime();
    var repository = new FakeCastleRepository();
    var rules = new CastleRules();
    var castle = new UserCastle("0", rules, runtime, repository);
    castle.Initialize();
    ICastleMap map = runtime.FindMap(rules.MapName)!;
    Check(castle.IsInWarArea(map, rules.HomeX + rules.WarRangeX - 1, rules.HomeY) &&
          !castle.IsInWarArea(map, rules.HomeX + rules.WarRangeX, rules.HomeY) &&
          castle.IsInWarArea(runtime.FindMap(rules.PalaceMapName), -10000, 10000),
        "UserCastle uses strict bounds for the castle map and unrestricted palace-map membership");

    var master = new FakeGuild("master");
    var attacker = new FakeGuild("attacker");
    castle.SetOwner(master);
    Check(castle.IsMember(new FakeCastlePlayer(master)) && castle.AddAttacker(attacker, runtime.Now.Date) &&
          !castle.AddAttacker(attacker, runtime.Now.Date), "castle membership and duplicate attacker checks");
    Check(castle.StartWar() && castle.UnderWar && castle.IsAttackGuild(attacker) && castle.IsDefenseGuild(master),
        "castle starts the scheduled war and classifies attacking and defending guilds");

    runtime.TickCount = unchecked(runtime.TickCount + rules.CaptureDelayMilliseconds);
    Check(!castle.CanGetCastle(attacker), "capture delay uses the source strict-greater-than boundary");
    runtime.TickCount++;
    runtime.Players.Add(new FakeCastlePlayer(new FakeGuild("dead outsider")) { IsDead = true });
    runtime.Players.Add(new FakeCastlePlayer(new FakeGuild("administrator")) { IsAdminMode = true });
    Check(castle.CanGetCastle(attacker), "dead and administrator players do not block capture");
    runtime.Players.Add(new FakeCastlePlayer(new FakeGuild("live outsider")));
    Check(!castle.CanGetCastle(attacker), "a living outsider blocks capture");
    runtime.Players.RemoveAt(runtime.Players.Count - 1);
    Check(castle.Capture(attacker) && ReferenceEquals(castle.MasterGuild, attacker), "eligible attackers capture the castle");
    Check(repository.SaveCount > 0 && runtime.ScriptEvents.Contains("attacker:@GetCastle") && runtime.ScriptEvents.Contains("master:@LostCastle"),
        "castle capture persists ownership and dispatches guild hooks");
}

static void ValidatePickupCandidate()
{
    static byte[] Words(params ushort[] values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }

    var config = new ClientPickItemsCfg();
    config.SetData(Words(0x4007, 0x8002, 0x0004, 0xC000, 0x4005));
    Check(config.Count == 5 && config.CheckPriorityPickup(2) && !config.CheckEnablePickup(2) &&
          config.CheckEnablePickup(7) && config.CheckCanPickItem(0) && !config.CheckCanPickItem(3),
        "pickup flags and 14-bit item keys survive sorted loading");
    byte[] prior = config.GetData();
    config.SetData([1]);
    Check(config.GetData().AsSpan().SequenceEqual(prior), "odd pickup payload leaves the prior entries intact");
}

static async Task ValidateDataEngineCandidate()
{
    var host = new FakeDbHost();
    await using var engine = new DataEngine(host, new FakeDbCodec());
    engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "account", "hero"));
    engine.Enqueue(new DbTask(DbTaskType.SaveHero, new object(), "account", "minion"));
    engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new FakeLoadIdentity(4, 9, "first")));
    engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new FakeLoadIdentity(4, 9, "second")));
    Check(engine.GetWaitSaveHumanCount() == 1 && engine.GetWaitSaveHeroCount() == 1 && !engine.IsIdle &&
          engine.CheckHumanInSaveList("account", "hero") && engine.CheckHeroInSaveList("account", "minion"),
        "DataEngine tracks queued saves and queries the corresponding records");
    engine.DeleteHuman(4, 9);
    engine.DeletePending(task => task.Record is FakeLoadIdentity identity && identity.Tag == "second");
    Check(engine.PendingTaskCount == 3, "DataEngine removes the last matching queued human login");
    engine.DeletePending(task => task.Record is FakeLoadIdentity identity && identity.Tag == "first");
    Check(engine.PendingTaskCount == 2, "DataEngine preserves the earlier matching login task");
    engine.DeletePending(task => task.Type == DbTaskType.SaveHuman);
    engine.DeletePending(task => task.Type == DbTaskType.SaveHero);
    Check(engine.IsIdle && engine.PendingTaskCount == 0 && engine.GetTaskId() == 1,
        "DataEngine decrements save counts when pending records are removed and starts task IDs at one");

    var message = new DbDefaultMessage(0x0102030405060708, 0x1122, 0x3344, 0x5566, 0x7788);
    byte[] frame = DataEngine.CreateWireFrame(message, [1, 2, 3]);
    Check(frame.Length == DataEngine.WireHeaderSize + 3 && BinaryPrimitives.ReadUInt32LittleEndian(frame) == DataEngine.RunGateCode &&
          BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(8)) == message.Recog &&
          BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(16)) == message.Ident &&
          BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(24)) == 3,
        "DataEngine serializes the packed little-endian DB message header");
    Check(DataEngine.TryParseWireFrame(frame, out DbWireMessage? parsed, out int consumed, out string? error) &&
          parsed!.Value.Message == message && parsed.Value.Payload.SequenceEqual(new byte[] { 1, 2, 3 }) && consumed == frame.Length && error is null,
        "DataEngine parses a valid database frame and payload");
    frame[^1] ^= 0xFF;
    Check(!DataEngine.TryParseWireFrame(frame, out _, out _, out error) && error?.Contains("CRC", StringComparison.Ordinal) == true,
        "DataEngine rejects a frame with a corrupted payload CRC");

    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var throttledHost = new FakeDbHost((int)((IPEndPoint)listener.LocalEndpoint).Port);
    await using var throttledEngine = new DataEngine(throttledHost, new FakeDbCodec());
    throttledEngine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
    throttledEngine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
    throttledEngine.Active = true;
    throttledHost.MonotonicMilliseconds = 10_001;
    using TcpClient peer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
    NetworkStream peerStream = peer.GetStream();
    DbWireMessage initialMagic = await ReadFrame(peerStream);
    DbWireMessage initialItems = await ReadFrame(peerStream);
    DbWireMessage firstTask = await ReadFrame(peerStream);
    DbWireMessage keepAlive = await ReadFrame(peerStream);
    Check(initialMagic.Message.Ident == 1015 && initialItems.Message.Ident == 1016 &&
          firstTask.Message.Ident == 1000 && keepAlive.Message.Ident == 1014,
        "DataEngine sends initial lists and first queued task, then handles keepalive independently");
    await Task.Delay(100);
    if (peerStream.DataAvailable)
    {
        DbWireMessage unexpectedlySent = await ReadFrame(peerStream);
        throw new InvalidOperationException($"FAILED: DataEngine sent task {unexpectedlySent.Message.Ident} before the five-second send timeout (clock={throttledHost.MonotonicMilliseconds}).");
    }
    throttledHost.MonotonicMilliseconds = 15_001;
    DbWireMessage secondTask = await ReadFrame(peerStream).WaitAsync(TimeSpan.FromSeconds(5));
    Check(secondTask.Message.Ident == 1000,
        "DataEngine resumes the queued task after Delphi's five-second send-throttle timeout");
}

static async Task<DbWireMessage> ReadFrame(NetworkStream stream)
{
    byte[] header = new byte[DataEngine.WireHeaderSize];
    await stream.ReadExactlyAsync(header).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    int payloadLength = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(24));
    byte[] frame = new byte[header.Length + payloadLength];
    header.CopyTo(frame, 0);
    if (payloadLength > 0)
        await stream.ReadExactlyAsync(frame.AsMemory(header.Length)).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    if (!DataEngine.TryParseWireFrame(frame, out DbWireMessage? message, out _, out string? error) || message is null)
        throw new InvalidOperationException($"FAILED: local DB peer received invalid DataEngine frame: {error}");
    return message.Value;
}

sealed class FakeBoxRuntime : IBoxRuntime
{
    public string CreditPointName => "Voice";
    public string GameDiamondName => "金刚石";
    public int NextRandom(int exclusiveUpperBound) => 0;
    public bool IsOverlapItem(in BoxStandardItem item) => false;
    public void Log(string message) { }
    public bool TryGetStandardItem(string itemName, out BoxStandardItem item)
    {
        if (itemName == "Potion")
        {
            item = new BoxStandardItem { Name = "Potion", Looks = 12, DuraMax = 80 };
            return true;
        }
        item = default;
        return false;
    }
}

sealed class FakeCastleMap(string name) : ICastleMap { public string Name { get; } = name; }

sealed class FakeGuild(string name) : ICastleGuild
{
    public string Name { get; } = name;
    public bool IsAllyGuild(ICastleGuild? other) => false;
}

sealed class FakeCastlePlayer(ICastleGuild? guild) : ICastlePlayer
{
    public ICastleGuild? Guild { get; } = guild;
    public bool IsAdminMode { get; set; }
    public bool IsDead { get; set; }
    public int GuildRankNumber { get; set; } = 1;
    public long Gold { get; set; }
    public long GoldMaximum => int.MaxValue;
    public string HomeMapName => "home";
    public void AddGold(long amount) => Gold += amount;
    public void NotifyGoldChanged() { }
    public void ChangePkStatus(bool enabled) { }
    public void MarkNameColorChanged() { }
    public void MoveToRandomHome(string mapName) { }
}

class FakeDefenseObject(int x, int y) : ICastleDefenseObject
{
    public bool IsGhost { get; set; }
    public bool IsDead { get; set; }
    public int X { get; } = x;
    public int Y { get; } = y;
    public int HitPoints { get; set; } = 2000;
    public int MaximumHitPoints => 2000;
    public uint LastStruckTick { get; set; }
    public bool StoneMode { get; set; }
    public void RefreshStatus() { }
}

sealed class FakeCastleDoor(int x, int y) : FakeDefenseObject(x, y), ICastleDoor
{
    public bool IsOpen { get; private set; } = true;
    public void Open() => IsOpen = true;
    public void Close() => IsOpen = false;
}

sealed class FakeCastleRepository : ICastleRepository
{
    public int SaveCount { get; private set; }
    public IReadOnlyList<string> LoadCastleMapNames(string castleKey) => Array.Empty<string>();
    public void SaveCastle(string castleKey, CastleRules rules, string ownGuildName, DateTime changeDate,
        DateTime warDate, DateTime incomeDate, int totalGold, int todayIncome, IReadOnlyList<string> mapNames,
        IReadOnlyList<CastleAttacker> attackers) => SaveCount++;
}

sealed class FakeCastleRuntime : ICastleRuntime
{
    private readonly Dictionary<string, FakeCastleMap> _maps = new(StringComparer.Ordinal);
    public FakeCastleRuntime()
    {
        foreach (string name in new[] { "3", "0150", "D701", "home" }) _maps[name] = new FakeCastleMap(name);
    }
    public DateTime Now { get; } = new(2026, 12, 13, 12, 0, 0);
    public uint TickCount { get; set; } = 100;
    public int LocalServerIndex => 0;
    public List<ICastlePlayer> Players { get; } = new();
    public List<string> ScriptEvents { get; } = new();
    public int GetMapServerIndex(string mapName) => 0;
    public ICastleMap? FindMap(string mapName) => _maps.GetValueOrDefault(mapName);
    public ICastleGuild? FindGuild(string name) => null;
    public IReadOnlyList<ICastlePlayer> GetPlayersInMap(ICastleMap? map, int x, int y, int radius) => Players;
    public ICastleDefenseObject? SpawnDefenseObject(string mapName, CastleDefenseSlot slot) =>
        slot.Name == "MainDoor" ? new FakeCastleDoor(slot.X, slot.Y) : new FakeDefenseObject(slot.X, slot.Y);
    public void Broadcast(string message) { }
    public void Log(string message) { }
    public void RefreshName(ICastlePlayer player) { }
    public void RefreshHeroName(ICastlePlayer player) { }
    public void ExecuteGuildScript(ICastleGuild guild, string label) => ScriptEvents.Add(guild.Name + ":" + label);
}

sealed record FakeLoadIdentity(int GateIndex, int Socket, string Tag) : IHumanLoadIdentity;

sealed class FakeDbHost(int port = 0) : IDbEngineHost
{
    public string Address => "127.0.0.1";
    public int Port { get; } = port;
    public bool CacheRankData => false;
    public long RankingTick => 0;
    public IReadOnlyList<(int Attribute, ushort Id, string Name)> SnapshotMagicList() => Array.Empty<(int, ushort, string)>();
    public IReadOnlyList<string> SnapshotStandardItemNames() => Array.Empty<string>();
    public void OnWireMessage(DbWireMessage message) { }
    public void OnConnected(string address, int port) { }
    public void OnDisconnected() { }
    public void OnProtocolError(string reason) { }
    public long MonotonicMilliseconds { get; set; }
}

sealed class FakeDbCodec : IDbDataCodec
{
    public byte[] EncodeTask(DbTaskType type, object recordValue) => Array.Empty<byte>();
    public byte[] EncodeBytes(ReadOnlySpan<byte> data) => data.ToArray();
    public byte[] EncodeLegacyText(string text) => Encoding.UTF8.GetBytes(text);
    public byte[] CompressRecord(ReadOnlySpan<byte> data) => data.ToArray();
}
