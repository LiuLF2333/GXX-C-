using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;

var failures = new List<string>();

void Run(string name, Action check)
{
    try
    {
        check();
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.Message}");
        Console.WriteLine($"FAIL  {name}: {ex.Message}");
    }
}

async Task RunAsync(string name, Func<Task> check)
{
    try
    {
        await check();
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.Message}");
        Console.WriteLine($"FAIL  {name}: {ex.Message}");
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static string Between(string source, string start, string end)
{
    int startIndex = source.IndexOf(start, StringComparison.Ordinal);
    if (startIndex < 0) throw new InvalidOperationException($"Missing source marker: {start}");
    int endIndex = source.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    if (endIndex < 0) throw new InvalidOperationException($"Missing source marker: {end}");
    return source[startIndex..endIndex];
}

string basePath = AppContext.BaseDirectory;
string delphiSource = Normalize(File.ReadAllText(Path.Combine(basePath, "DataEngn.pas")));
string managedSource = Normalize(File.ReadAllText(Path.Combine(basePath, "DataEngn.cs")));

Run("Source anchors for CRC, opcodes, timers, and negative frames", () =>
{
    string crcSource = Normalize(File.ReadAllText(Path.Combine(basePath, "CheckCrc.pas")));
    string checkUnitSource = Normalize(File.ReadAllText(Path.Combine(basePath, "CheckUnit.pas")));
    string commonSource = Normalize(File.ReadAllText(Path.Combine(basePath, "Common.pas")));
    string wireSource = Normalize(File.ReadAllText(Path.Combine(basePath, "Grobal2.pas")));

    Check(commonSource.Contains("DB_CHECKCONNECT = 1014;", StringComparison.Ordinal),
        "Common.pas must define DB_CHECKCONNECT as 1014");
    Check(commonSource.Contains("DB_HEROCHANGENAME = 1009;", StringComparison.Ordinal),
        "Common.pas must define DB_HEROCHANGENAME as 1009");
    Check(wireSource.Contains("RUNGATECODE = $AA55AA55;", StringComparison.Ordinal) &&
          wireSource.Contains("TDBMsgHeader = packed record", StringComparison.Ordinal),
        "Grobal2.pas must define the packed header and run-gate code");
    Check(crcSource.Contains("nCrc := $DBC66688;", StringComparison.Ordinal) &&
          crcSource.Contains("nCrc := nCrc xor $FFFFFFFF;", StringComparison.Ordinal) &&
          crcSource.Contains("Result := nCrc xor $FFFFFFFF;", StringComparison.Ordinal),
        "CheckCrc.pas must define the custom seed and both complement steps");
    Check(checkUnitSource.Contains("Result := CheckCrc.Crc32(PByte(Buffer), nSize);", StringComparison.Ordinal),
        "CheckUnit.BufferCrc must delegate to CheckCrc.Crc32");

    string connect = Between(delphiSource,
        "procedure TDataEngine.ClientSocketConnect(",
        "procedure TDataEngine.ClientSocketDisconnect(");
    Check(connect.Contains("FIsCanSend := True;", StringComparison.Ordinal),
        "Delphi reconnect must reopen the send gate");

    string execute = Between(delphiSource,
        "procedure TDataEngine.Execute;",
        "procedure TDataEngine.TryConnectDB;");
    Check(execute.Contains("MakeDefaultMsg(DB_CHECKCONNECT, 0, 0, 0, 0)", StringComparison.Ordinal),
        "Delphi keepalive must use DB_CHECKCONNECT");

    string processSend = Between(delphiSource,
        "procedure TDataEngine.ProcessSend;",
        "procedure TDataEngine.ProcessRecv;");
    Check(processSend.Contains("if DBRenameChr.boHuman then", StringComparison.Ordinal) &&
          processSend.Contains("DB_HUMANCHANGENAME", StringComparison.Ordinal) &&
          processSend.Contains("DB_HEROCHANGENAME", StringComparison.Ordinal),
        "Delphi rename dispatch must select between human and hero opcodes");

    string processRecv = Between(delphiSource,
        "procedure TDataEngine.ProcessRecv;",
        "function TDataEngine.GetTaskID: Integer;");
    Check(processRecv.Contains("if RecvLen < MsgHeader.nLength + SizeOf(TDBMsgHeader) then", StringComparison.Ordinal) &&
          processRecv.Contains("Copy(FRecvText, MsgHeader.nLength + SizeOf(TDBMsgHeader) + 1, MaxInt)", StringComparison.Ordinal) &&
          processRecv.Contains("FIsCanSend := True;", StringComparison.Ordinal),
        "Delphi receive loop must retain signed-length arithmetic and reopen the send gate");

    Check(managedSource.Contains("if (payloadLength < 0 || payloadLength > 64 * 1024 * 1024)", StringComparison.Ordinal) &&
          managedSource.Contains("Invalid DB frame length; receive stream cleared.", StringComparison.Ordinal),
        "Managed receive loop must keep its documented negative/oversized-length guard");
});

await RunAsync("Packed header and task message mapping", async () =>
{
    var message = new DbDefaultMessage(unchecked((long)0x0102030405060708), 0x1122, 0x3344, 0x5566, 0x7788);
    byte[] payload = [1, 2, 3];
    byte[] frame = DataEngine.CreateWireFrame(message, payload);

    Check(DataEngine.WireHeaderSize == 28 && DataEngine.RunGateCode == 0xAA55AA55u,
        "managed header constants must match TDBMsgHeader and RUNGATECODE");
    Check(BinaryPrimitives.ReadUInt32LittleEndian(frame) == DataEngine.RunGateCode &&
          BinaryPrimitives.ReadInt64LittleEndian(frame.AsSpan(8)) == message.Recog &&
          BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(16)) == message.Ident &&
          BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(18)) == message.Param &&
          BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(20)) == message.Tag &&
          BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(22)) == message.Series &&
          BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(24)) == payload.Length &&
          frame.AsSpan(DataEngine.WireHeaderSize).SequenceEqual(payload),
        "managed frame serialization must preserve the packed little-endian field order");

    MethodInfo mapMethod = typeof(DataEngine).GetMethod(
        "TaskMessageForRecord", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException("DataEngine.TaskMessageForRecord");

    DbDefaultMessage Map(DbTaskType type, object record)
    {
        object? result = mapMethod.Invoke(null, new[] { (object)type, record });
        return result is DbDefaultMessage mapped
            ? mapped
            : throw new InvalidOperationException($"TaskMessageForRecord returned no message for {type}");
    }

    (DbTaskType Type, ushort Ident, ushort Param)[] maps =
    [
        (DbTaskType.LoadHuman, 1000, 0),
        (DbTaskType.SaveHuman, 1001, 0),
        (DbTaskType.LoadDummy, 1010, 0),
        (DbTaskType.SaveHero, 1004, 0),
        (DbTaskType.ChangeGold, 1013, 0),
        (DbTaskType.GetRankData, 1011, 0),
        (DbTaskType.QueryHumanInfo, 1012, 0),
        (DbTaskType.BuyPlayer, 1018, 0),
        (DbTaskType.SellPlayerDelegator, 1019, 0)
    ];
    foreach (var entry in maps)
    {
        DbDefaultMessage actual = Map(entry.Type, new object());
        Check(actual.Ident == entry.Ident && actual.Param == entry.Param &&
              actual.Recog == 0 && actual.Tag == 0 && actual.Series == 0,
            $"{entry.Type} must map to ident {entry.Ident}, param {entry.Param}, and zero initial metadata");
    }

    (HeroLoadOperation Operation, ushort Ident, ushort Param)[] heroMaps =
    [
        (HeroLoadOperation.Create, 1005, 0),
        (HeroLoadOperation.CreateDeputy, 1005, 1),
        (HeroLoadOperation.Delete, 1006, 0),
        (HeroLoadOperation.DeleteDeputy, 1006, 1),
        (HeroLoadOperation.Load, 1003, 0),
        (HeroLoadOperation.LoadDeputy, 1003, 1),
        (HeroLoadOperation.QueryStorage, 1007, 1),
        (HeroLoadOperation.QueryAssess, 1007, 1),
        (HeroLoadOperation.Assess, 1008, 1)
    ];
    foreach (var entry in heroMaps)
    {
        DbDefaultMessage actual = Map(DbTaskType.LoadHero, new HeroLoadProbe(entry.Operation, entry.Param == 1));
        Check(actual.Ident == entry.Ident && actual.Param == entry.Param && actual.Recog == 0,
            $"{entry.Operation} must map to ident {entry.Ident} with param {entry.Param}");
    }

    var host = new RecordingHost { RankingTick = 0x10203040L };
    await using var engine = new DataEngine(host, new PassthroughCodec());
    MethodInfo taskMessageMethod = typeof(DataEngine).GetMethod(
        "TaskMessage", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingMethodException("DataEngine.TaskMessage");
    object? cacheResult = taskMessageMethod.Invoke(engine, new object[] { DbTaskType.CacheRankData, 0L });
    Check(cacheResult is DbDefaultMessage cache &&
          cache == new DbDefaultMessage(host.RankingTick, 1017, 0, 0, 0),
        "CacheRankData must use ident 1017 and the host ranking tick");
});

await RunAsync("Task IDs, save counters, and queued deletion order", async () =>
{
    await using var engine = new DataEngine(new RecordingHost(), new PassthroughCodec());

    Check(engine.GetTaskId() == 1, "task IDs must start at one");
    for (int expected = 2; expected <= ushort.MaxValue; expected++)
    {
        int actual = engine.GetTaskId();
        if (actual != expected)
            throw new InvalidOperationException($"task ID at {expected} was {actual}");
    }
    Check(engine.GetTaskId() == 1, "task IDs must wrap from 65535 to one");

    for (int i = 0; i < 500; i++)
        engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "acct", $"char-{i}"));
    for (int i = 0; i < 500; i++)
        engine.Enqueue(new DbTask(DbTaskType.SaveHero, new object(), "acct", $"hero-{i}"));

    Check(engine.GetWaitSaveHumanCount() == 500 && engine.GetWaitSaveHeroCount() == 500 &&
          !engine.IsFull && engine.PendingTaskCount == 1000,
        "1000 queued saves must not fill the worker");
    Check(engine.CheckHumanInSaveList("acct", "char-0") &&
          engine.CheckHeroInSaveList("acct", "hero-0") &&
          !engine.CheckHumanInSaveList("ACCT", "char-0"),
        "queued-save lookups must be exact and case-sensitive");

    engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "acct", "overflow"));
    Check(engine.GetWaitSaveHumanCount() == 501 && engine.IsFull,
        "IsFull must use Delphi's strict greater-than-1000 threshold");

    bool predicateThrew = false;
    try
    {
        engine.DeletePending(task =>
            task.CharacterName == "char-10"
                ? throw new InvalidOperationException("predicate failure")
                : false);
    }
    catch (InvalidOperationException ex) when (ex.Message == "predicate failure")
    {
        predicateThrew = true;
    }
    Check(predicateThrew &&
          engine.PendingTaskCount == 1001 &&
          engine.GetWaitSaveHumanCount() == 501 &&
          engine.GetWaitSaveHeroCount() == 500 &&
          engine.IsFull,
        "a throwing DeletePending predicate must leave every queued task and save counter unchanged");

    engine.DeletePending(task => task.Type == DbTaskType.SaveHuman && task.CharacterName == "overflow");
    Check(!engine.IsFull && engine.GetWaitSaveHumanCount() == 500,
        "removing a queued save must decrement its counter");
    engine.DeletePending(_ => true);
    Check(engine.IsIdle && engine.PendingTaskCount == 0 &&
          engine.GetWaitSaveHumanCount() == 0 && engine.GetWaitSaveHeroCount() == 0,
        "removing all queued saves must leave the worker idle");

    engine.Enqueue(new DbTask(DbTaskType.LoadDummy, new object()));
    engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new HumanProbe(4, 9, "first")));
    engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new HumanProbe(4, 7, "middle")));
    engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new HumanProbe(4, 9, "last")));
    engine.Enqueue(new DbTask(DbTaskType.LoadDummy, new object()));

    engine.DeleteHuman(4, 9);
    engine.DeleteHuman(4, 9);
    engine.DeleteHuman(7, 9);
    Check(engine.PendingTaskCount == 3, "DeleteHuman must remove matching login tasks from the tail only");
    engine.DeletePending(task => task.Record is HumanProbe { Tag: "last" });
    Check(engine.PendingTaskCount == 3, "DeleteHuman must have removed the last matching login first");
    engine.DeletePending(task => task.Record is HumanProbe { Tag: "middle" });
    Check(engine.PendingTaskCount == 2, "remaining nonmatching tasks must stay queued");
});

Run("Negative-length frame remains a documented managed guard", () =>
{
    const int negativeLength = -7;
    const int headerSize = DataEngine.WireHeaderSize;
    int delphiReadyThreshold = headerSize + negativeLength;
    int delphiCopyStart = negativeLength + headerSize + 1;
    int retainedHeaderBytes = headerSize - delphiCopyStart + 1;
    Check(headerSize == 28 && delphiReadyThreshold == 21 &&
          delphiCopyStart == 22 && retainedHeaderBytes == 7,
        "negative-length oracle must use Delphi's signed threshold and one-based Copy start");

    byte[] negativeFrame = BuildFrame(
        new DbDefaultMessage(0, 1014, 0, 0, 0),
        Array.Empty<byte>(),
        DataEngine.RunGateCode,
        0,
        negativeLength);
    bool parsed = DataEngine.TryParseWireFrame(
        negativeFrame, out _, out int consumed, out string? error);
    Check(!parsed && consumed == 0 && error == "Invalid DB frame length -7.",
        "managed parser must reject a negative declared length without emulating Delphi's cursor arithmetic");

    var zeroMessage = new DbDefaultMessage(0x0102030405060708, 1014, 1, 2, 3);
    byte[] zeroFrame = BuildFrame(
        zeroMessage, Array.Empty<byte>(), DataEngine.RunGateCode, 0);
    Check(DataEngine.TryParseWireFrame(
            zeroFrame, out DbWireMessage? zeroParsed, out int zeroConsumed, out string? zeroError) &&
          zeroParsed is not null &&
          zeroParsed.Value.Message == zeroMessage &&
          zeroParsed.Value.Payload.Length == 0 &&
          zeroConsumed == headerSize &&
          zeroError is null,
        "zero-length frame with CRC zero must remain valid");
});

Run("CRC32 parity with CheckCrc.pas and CheckUnit", () =>
{
    byte[] payload = Encoding.ASCII.GetBytes("123456789");
    uint expected = CheckUnit.Crc32(payload);
    Check(expected == 0xD7C97410u, $"CheckUnit CRC vector must be 0xD7C97410; got 0x{expected:X8}");

    uint managed = DataEngine.LegacyBufferCrc(payload);
    var message = new DbDefaultMessage(0x0102030405060708, 1000, 0, 0, 0);
    byte[] outbound = DataEngine.CreateWireFrame(message, payload);
    uint wireCrc = BinaryPrimitives.ReadUInt32LittleEndian(outbound.AsSpan(4));

    byte[] canonicalInbound = BuildFrame(message, payload, DataEngine.RunGateCode, expected);
    bool accepted = DataEngine.TryParseWireFrame(
        canonicalInbound, out DbWireMessage? parsed, out _, out string? parseError);
    bool parsedOk = accepted &&
                    parsed is not null &&
                    parsed.Value.Message == message &&
                    parsed.Value.Payload.SequenceEqual(payload);

    Check(managed == expected && wireCrc == expected && parsedOk,
        $"Delphi/CheckUnit CRC=0x{expected:X8}; managed LegacyBufferCrc=0x{managed:X8}, " +
        $"outbound header CRC=0x{wireCrc:X8}, canonical Delphi frame accepted={parsedOk} " +
        $"({parseError ?? "no error"}).");
});

await RunAsync("Save task header carries raw and compressed sizes", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port };
        await using var engine = new DataEngine(host, new SaveMetadataCodec());
        engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new SaveProbe(0x00012345)));
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        var magic = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        var items = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        var save = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        Check(magic.Message.Ident == 1015 && items.Message.Ident == 1016,
            "initial list frames must precede the first queued task");
        Check(save.Code == DataEngine.RunGateCode &&
              save.Message.Ident == 1001 &&
              save.Message.Recog == 3 &&
              save.Message.Param == 0 &&
              save.Message.Tag == 0x2345 &&
              save.Message.Series == 0x0001 &&
              save.Payload.SequenceEqual(new byte[] { 0xAA, 0xBB, 0xCC }),
            "SaveHuman must report compressed length in Recog and raw record length in Tag/Series");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("10-second keepalive uses DB_CHECKCONNECT", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost
        {
            Port = port,
            Magic = new[] { (1, (ushort)7, "Fire") },
            Items = new[] { "Potion" }
        };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        var magic = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        var items = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(magic.Message.Ident == 1015 &&
              Encoding.ASCII.GetString(magic.Payload) == "1/7/Fire/" &&
              items.Message.Ident == 1016 &&
              Encoding.ASCII.GetString(items.Payload) == "Potion/",
            "initial magic/item lists must retain their wire order and slash format");

        var keepalive = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(keepalive.Code == DataEngine.RunGateCode &&
              keepalive.Message.Recog == 0 &&
              keepalive.Message.Param == 0 &&
              keepalive.Message.Tag == 0 &&
              keepalive.Message.Series == 0 &&
              keepalive.Payload.Length == 0,
            "keepalive must be an empty default message with the run-gate code");
        Check(keepalive.Message.Ident == 1014,
            $"keepalive ident is 0x{keepalive.Message.Ident:X4} ({keepalive.Message.Ident}); " +
            "Common.pas and DataEngn.pas both use DB_CHECKCONNECT=1014");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Received frame reopens the send gate", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        var magic = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        var items = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        var firstTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(magic.Message.Ident == 1015 && items.Message.Ident == 1016 &&
              firstTask.Message.Ident == 1000,
            "initial lists and first queued LoadHuman must be sent before throttle release");

        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        byte[] response = BuildFrame(
            new DbDefaultMessage(0, 1014, 0, 0, 0),
            Array.Empty<byte>(),
            DataEngine.RunGateCode,
            0);
        await stream.WriteAsync(response, CancellationToken.None);
        await host.FirstWireMessage.Task.WaitAsync(TimeSpan.FromSeconds(5));

        CapturedFrame secondTask;
        try
        {
            secondTask = await ReadWireFrameAsync(stream, TimeSpan.FromMilliseconds(750));
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException(
                "managed worker did not release the send gate after receiving a complete zero-length frame; " +
                "Delphi ProcessRecv sets FIsCanSend := True after every consumed frame");
        }

        Check(secondTask.Message.Ident == 1000,
            $"expected queued LoadHuman after response, received ident {secondTask.Message.Ident}");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Bad CRC, wrong code, and invalid length all reopen the send gate", async () =>
{
    foreach (string frameKind in new[] { "bad-crc", "bad-code", "negative-length" })
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var host = new RecordingHost { Port = port };
            await using var engine = new DataEngine(host, new PassthroughCodec());
            engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
            engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
            engine.Active = true;
            host.MonotonicMilliseconds = 10_001;

            using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
            var stream = peer.GetStream();
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            var firstTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            Check(firstTask.Message.Ident == 1000,
                $"{frameKind}: first queued LoadHuman must be sent before malformed response");
            var keepalive = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            Check(keepalive.Message.Ident == 1014,
                $"{frameKind}: initial keepalive must follow the first task before the response is injected");

            byte[] malformed = frameKind switch
            {
                "bad-crc" => BuildFrame(
                    new DbDefaultMessage(0, 1014, 0, 0, 0),
                    Array.Empty<byte>(),
                    DataEngine.RunGateCode,
                    1),
                "bad-code" => BuildFrame(
                    new DbDefaultMessage(0, 1014, 0, 0, 0),
                    Array.Empty<byte>(),
                    DataEngine.RunGateCode ^ 1u,
                    0),
                "negative-length" => BuildFrame(
                    new DbDefaultMessage(0, 1014, 0, 0, 0),
                    Array.Empty<byte>(),
                    DataEngine.RunGateCode,
                    0,
                    declaredLength: -7),
                _ => throw new InvalidOperationException($"unexpected case {frameKind}")
            };
            await stream.WriteAsync(malformed, CancellationToken.None);
            await WaitUntilAsync(() => !host.ProtocolErrors.IsEmpty, TimeSpan.FromSeconds(2));

            CapturedFrame next;
            try
            {
                next = await ReadWireFrameAsync(stream, TimeSpan.FromMilliseconds(750));
            }
            catch (TimeoutException)
            {
                throw new InvalidOperationException(
                    $"{frameKind}: worker did not reopen the send gate after rejecting the frame");
            }
            Check(next.Message.Ident == 1000,
                $"{frameKind}: expected queued LoadHuman after rejection, received {next.Message.Ident}");
        }
        finally
        {
            listener.Stop();
        }
    }
});

await RunAsync("Reconnect reopens the send gate", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using (var firstPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5)))
        {
            var stream = firstPeer.GetStream();
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            var firstTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            Check(firstTask.Message.Ident == 1000, "first connection must send the first LoadHuman");
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        }

        await WaitUntilAsync(() => !engine.Connected, TimeSpan.FromSeconds(2));
        host.MonotonicMilliseconds = 20_002;

        using var secondPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var secondStream = secondPeer.GetStream();
        var magic = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        var items = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        Check(magic.Message.Ident == 1015 && items.Message.Ident == 1016,
            "reconnected worker must resend both initial lists");

        CapturedFrame next;
        try
        {
            next = await ReadWireFrameAsync(secondStream, TimeSpan.FromMilliseconds(750));
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException(
                "reconnect sent no frame for the queued LoadHuman while the host clock stayed fixed; " +
                "Delphi ClientSocketConnect sets FIsCanSend := True");
        }

        Check(next.Message.Ident == 1000,
            $"after reconnect the next frame was ident {next.Message.Ident} instead of queued LoadHuman 1000; " +
            "managed reconnect must reset both _lastSend and _canSend");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Rank cache request stays single while the send gate is closed", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port, CacheRankData = true };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        engine.Active = true;
        host.MonotonicMilliseconds = 30_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        CapturedFrame firstTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(firstTask.Message.Ident == 1000, "first queued task must be sent before rank cache enqueue");

        await Task.Delay(80);
        Check(engine.PendingTaskCount == 1,
            $"expected one queued rank-cache task while the send gate is closed; got {engine.PendingTaskCount}");
        engine.Active = false;
        await WaitUntilAsync(() => !engine.Connected, TimeSpan.FromSeconds(2));
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Explicit disconnect cancels the reader without a protocol error", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => engine.Connected, TimeSpan.FromSeconds(2));

        engine.Active = false;
        await WaitUntilAsync(() => host.DisconnectedCount == 1, TimeSpan.FromSeconds(2));
        await Task.Delay(50);
        Check(host.DisconnectedCount == 1, $"explicit disconnect must notify once; got {host.DisconnectedCount}");
        Check(host.ProtocolErrors.IsEmpty,
            $"explicit disconnect must not surface a protocol error: {string.Join("; ", host.ProtocolErrors)}");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Throwing disconnect callback still releases socket resources", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port, ThrowOnDisconnected = true };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        engine.Active = true;
        host.MonotonicMilliseconds = 10_001;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        var stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => engine.Connected, TimeSpan.FromSeconds(2));

        bool callbackThrew = false;
        try
        {
            await engine.DisconnectAsync();
        }
        catch (InvalidOperationException ex) when (ex.Message == "disconnect callback failure")
        {
            callbackThrew = true;
        }
        Check(callbackThrew && host.DisconnectedCount == 1 && !engine.Connected,
            "disconnect must propagate the host callback failure after publishing the disconnected state");

        byte[] buffer = new byte[1];
        using var readTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        int bytesRead;
        try
        {
            bytesRead = await stream.ReadAsync(buffer, readTimeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException(
                "server socket stayed open after the disconnect callback threw");
        }
        Check(bytesRead == 0,
            $"expected EOF after disconnect callback failure; peer read {bytesRead} byte(s)");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Concurrent DisposeAsync clears queued saves and is idempotent", async () =>
{
    var engine = new DataEngine(new RecordingHost(), new PassthroughCodec());
    engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "acct", "char"));
    engine.Enqueue(new DbTask(DbTaskType.SaveHero, new object(), "acct", "hero"));
    Check(engine.PendingTaskCount == 2 &&
          engine.GetWaitSaveHumanCount() == 1 &&
          engine.GetWaitSaveHeroCount() == 1,
        "dispose setup must queue one human and one hero save");

    await Task.WhenAll(engine.DisposeAsync().AsTask(), engine.DisposeAsync().AsTask());
    await engine.DisposeAsync();
    Check(engine.PendingTaskCount == 0 &&
          engine.GetWaitSaveHumanCount() == 0 &&
          engine.GetWaitSaveHeroCount() == 0 &&
          engine.IsIdle,
        "DisposeAsync must clear queued tasks and both save counters");
});

Run("RenameCharacter selects human (1002) or hero (1009) opcode", () =>
{
    MethodInfo mapMethod = typeof(DataEngine).GetMethod(
        "TaskMessageForRecord", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException("DataEngine.TaskMessageForRecord");

    DbDefaultMessage Map(object record)
    {
        object? result = mapMethod.Invoke(null, new[] { (object)DbTaskType.RenameCharacter, record });
        return result is DbDefaultMessage mapped
            ? mapped
            : throw new InvalidOperationException("TaskMessageForRecord returned no rename message");
    }

    Check(Map(new RenameProbe(true)).Ident == 1002,
        "Delphi ttChrRename selects DB_HUMANCHANGENAME (1002) when boHuman is true");
    Check(Map(new RenameProbe(false)).Ident == 1009,
        "Delphi ttChrRename selects DB_HEROCHANGENAME (1009) when boHuman is false");
    Check(Map(new object()).Ident == 1002,
        "rename records without metadata must keep the default human opcode");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"Wave38/011 reported {failures.Count} confirmed DataEngn discrepancy check(s):");
    foreach (string failure in failures)
        Console.Error.WriteLine(" - " + failure);
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine("Wave38/011 DataEngn parity release checks passed.");

static async Task<TcpClient> AcceptWithinAsync(TcpListener listener, TimeSpan timeout) =>
    await listener.AcceptTcpClientAsync().WaitAsync(timeout);

static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout)
{
    DateTime deadline = DateTime.UtcNow + timeout;
    while (!predicate())
    {
        if (DateTime.UtcNow >= deadline)
            throw new TimeoutException($"condition did not become true within {timeout}");
        await Task.Delay(5);
    }
}

static async Task<CapturedFrame> ReadWireFrameAsync(NetworkStream stream, TimeSpan timeout)
{
    byte[] header = new byte[DataEngine.WireHeaderSize];
    using var timeoutSource = new CancellationTokenSource(timeout);
    try
    {
        await stream.ReadExactlyAsync(header.AsMemory(), timeoutSource.Token);
    }
    catch (OperationCanceledException ex)
    {
        throw new TimeoutException($"timed out after {timeout} waiting for a DB frame header", ex);
    }
    catch (EndOfStreamException ex)
    {
        throw new InvalidOperationException("DB peer closed before the frame header completed", ex);
    }

    uint code = BinaryPrimitives.ReadUInt32LittleEndian(header);
    uint crc = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
    var message = new DbDefaultMessage(
        BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(8)),
        BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(16)),
        BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(18)),
        BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(20)),
        BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(22)));
    int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(24));
    if (length < 0 || length > 64 * 1024 * 1024)
        throw new InvalidOperationException($"managed worker sent invalid declared length {length}");

    byte[] payload = new byte[length];
    if (length > 0)
    {
        try
        {
            await stream.ReadExactlyAsync(payload.AsMemory(), timeoutSource.Token);
        }
        catch (OperationCanceledException ex)
        {
            throw new TimeoutException($"timed out after {timeout} waiting for a DB frame payload", ex);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidOperationException("DB peer closed before the frame payload completed", ex);
        }
    }
    return new CapturedFrame(code, crc, message, payload, length);
}

static byte[] BuildFrame(
    DbDefaultMessage message,
    ReadOnlySpan<byte> payload,
    uint code,
    uint crc,
    int? declaredLength = null)
{
    byte[] frame = new byte[DataEngine.WireHeaderSize + payload.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(frame, code);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), crc);
    BinaryPrimitives.WriteInt64LittleEndian(frame.AsSpan(8), message.Recog);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(16), message.Ident);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(18), message.Param);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(20), message.Tag);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(22), message.Series);
    BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(24), declaredLength ?? payload.Length);
    payload.CopyTo(frame.AsSpan(DataEngine.WireHeaderSize));
    return frame;
}

readonly record struct CapturedFrame(
    uint Code,
    uint Crc,
    DbDefaultMessage Message,
    byte[] Payload,
    int DeclaredLength);

sealed record HeroLoadProbe(HeroLoadOperation Operation, bool IsDeputyHero) : IHeroLoadOperation;

sealed record HumanProbe(int GateIndex, int Socket, string Tag) : IHumanLoadIdentity;

sealed record SaveProbe(int RawLength);

sealed record RenameProbe(bool IsHuman) : IRenameCharacterOperation;

sealed class RecordingHost : IDbEngineHost
{
    private long _monotonicMilliseconds;

    public string Address => "127.0.0.1";
    public int Port { get; init; }
    public bool CacheRankData { get; init; }
    public long RankingTick { get; init; }
    public bool ThrowOnDisconnected { get; init; }
    public IReadOnlyList<(int Attribute, ushort Id, string Name)> Magic { get; init; } =
        Array.Empty<(int Attribute, ushort Id, string Name)>();
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
    public TaskCompletionSource<DbWireMessage> FirstWireMessage { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ConcurrentQueue<string> ProtocolErrors { get; } = new();
    private int _disconnectedCount;
    public int DisconnectedCount => Volatile.Read(ref _disconnectedCount);
    public long MonotonicMilliseconds
    {
        get => Volatile.Read(ref _monotonicMilliseconds);
        set => Volatile.Write(ref _monotonicMilliseconds, value);
    }

    public IReadOnlyList<(int Attribute, ushort Id, string Name)> SnapshotMagicList() => Magic;
    public IReadOnlyList<string> SnapshotStandardItemNames() => Items;
    public void OnWireMessage(DbWireMessage message) => FirstWireMessage.TrySetResult(message);
    public void OnConnected(string address, int port) { }
    public void OnDisconnected()
    {
        Interlocked.Increment(ref _disconnectedCount);
        if (ThrowOnDisconnected)
            throw new InvalidOperationException("disconnect callback failure");
    }
    public void OnProtocolError(string reason) => ProtocolErrors.Enqueue(reason);
}

sealed class PassthroughCodec : IDbDataCodec
{
    public byte[] EncodeTask(DbTaskType type, object recordValue) => Array.Empty<byte>();
    public byte[] EncodeBytes(ReadOnlySpan<byte> data) => data.ToArray();
    public byte[] EncodeLegacyText(string text) => Encoding.UTF8.GetBytes(text);
    public byte[] CompressRecord(ReadOnlySpan<byte> data) => data.ToArray();
}

sealed class SaveMetadataCodec : IDbDataCodec
{
    public byte[] EncodeTask(DbTaskType type, object recordValue)
    {
        if (type == DbTaskType.SaveHuman && recordValue is SaveProbe probe)
            return new byte[probe.RawLength];
        return Array.Empty<byte>();
    }

    public byte[] EncodeBytes(ReadOnlySpan<byte> data) => data.ToArray();
    public byte[] EncodeLegacyText(string text) => Encoding.ASCII.GetBytes(text);
    public byte[] CompressRecord(ReadOnlySpan<byte> data)
    {
        if (data.Length != 0x00012345)
            throw new InvalidOperationException($"unexpected raw save record length {data.Length}");
        return new byte[] { 0xAA, 0xBB, 0xCC };
    }
}
