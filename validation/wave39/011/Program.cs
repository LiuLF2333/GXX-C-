using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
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

static DbResponse Decode(
    ushort ident,
    long recog,
    byte[]? payload = null,
    ushort param = 0,
    ushort tag = 0,
    ushort series = 0,
    DbResponseContext context = default)
{
    byte[] bytes = payload ?? Array.Empty<byte>();
    var wire = new DbWireMessage(new DbDefaultMessage(recog, ident, param, tag, series), bytes);
    return DataEngine.DecodeResponse(wire, context);
}

static bool BytesEqual(ReadOnlyMemory<byte> actual, params byte[] expected) =>
    actual.Span.SequenceEqual(expected);

static byte[] SlashConcat(byte[] left, byte[] right)
{
    var result = new byte[left.Length + 1 + right.Length];
    left.CopyTo(result, 0);
    result[left.Length] = (byte)'/';
    right.CopyTo(result, left.Length + 1);
    return result;
}

static byte[] Ascii(string value) => Encoding.ASCII.GetBytes(value);

string basePath = AppContext.BaseDirectory;
string delphiSource = Normalize(File.ReadAllText(Path.Combine(basePath, "DataEngn.pas")));
string managedSource = Normalize(File.ReadAllText(Path.Combine(basePath, "DataEngn.cs")));
string serverSource = Normalize(File.ReadAllText(Path.Combine(basePath, "ServerClient.pas")));
string commonSource = Normalize(File.ReadAllText(Path.Combine(basePath, "Common.pas")));

Run("Delphi and managed source anchors cover the response boundary", () =>
{
    string processRecv = Between(delphiSource,
        "procedure TDataEngine.ProcessRecv;",
        "function TDataEngine.GetTaskID: Integer;");
    string execute = Between(delphiSource,
        "procedure TDataEngine.Execute;",
        "procedure TDataEngine.TryConnectDB;");

    Check(delphiSource.Contains("TaskID: Word;", StringComparison.Ordinal),
        "Delphi TDBTaskInfo retains the diagnostic TaskID field");
    Check(processRecv.Contains("if MsgHeader.DefMsg.Recog = Length(MsgData) then", StringComparison.Ordinal),
        "Delphi ProcessRecv requires opcode-specific Recog/payload length equality");
    Check(processRecv.Contains("if (MsgHeader.DefMsg.Recog > 0) and (MsgHeader.DefMsg.Recog = Length(MsgData)) then", StringComparison.Ordinal),
        "Delphi cache-rank handling also requires a positive Recog");
    Check(processRecv.Contains("g_RefRankingTick := MakeLong(MsgHeader.DefMsg.Param, MsgHeader.DefMsg.Tag)", StringComparison.Ordinal),
        "Delphi cache-rank response uses Param/Tag as the ranking tick");
    Check(processRecv.Contains("RankData.nPage := MsgHeader.DefMsg.Param", StringComparison.Ordinal) &&
          processRecv.Contains("QueryInfo.nResultCount := MsgHeader.DefMsg.Param", StringComparison.Ordinal),
        "Delphi rank/query responses decode count metadata from Param");
    Check(processRecv.Contains("DBResult.nResult := MsgHeader.DefMsg.Param", StringComparison.Ordinal),
        "Delphi buy/sell responses decode status from Param");
    Check(processRecv.Contains("FIsCanSend := True;", StringComparison.Ordinal),
        "Delphi reopens the send gate at the end of receive dispatch");
    Check(!processRecv.Contains("GetTickCount", StringComparison.Ordinal),
        "Delphi ProcessRecv has no response timeout; timeout policy cannot be inferred from it");
    Check(execute.Contains("(MyGetTickCount - FSendSocketTick) >= 5000", StringComparison.Ordinal) &&
          execute.Contains("MyGetTickCount - FCheckConnectTick >= 10000", StringComparison.Ordinal),
        "Delphi Execute retains distinct five-second gate and ten-second keepalive timers");
    Check(commonSource.Contains("DB_CHECKCONNECT = 1014;", StringComparison.Ordinal),
        "DB_CHECKCONNECT remains 1014");
    Check(serverSource.Contains("MakeDefaultMsg(DBR_M2CACHERANKDATA, -1, 0, 0, 0)", StringComparison.Ordinal) &&
          serverSource.Contains("DefMsg := MakeDefaultMsg(DBR_M2CACHERANKDATA, Length(sSendText), LoWord(g_RefRankingTick), HiWord(g_RefRankingTick), 0)", StringComparison.Ordinal),
        "DBServer emits both the -1 cache sentinel and the positive-length ranking response");

    Check(managedSource.Contains("public static DbResponse DecodeResponse(", StringComparison.Ordinal) &&
          managedSource.Contains("public interface IDbEngineResponseHost", StringComparison.Ordinal) &&
          managedSource.Contains("private long _receiveGeneration;", StringComparison.Ordinal) &&
          managedSource.Contains("private readonly List<DbRequestToken> _trackedRequests", StringComparison.Ordinal),
        "Managed DataEngn must retain the typed response host, generation, and request-context boundary");
    Check(DataEngine.SendThrottleMilliseconds == 5_000 &&
          DataEngine.KeepAliveIntervalMilliseconds == 10_000 &&
          DataEngine.ReconnectIntervalMilliseconds == 10_000 &&
          DataEngine.RankCacheIntervalMilliseconds == 30_000 &&
          DataEngine.ConnectTimeoutMilliseconds == 10_000 &&
          DataEngine.WriteTimeoutMilliseconds == 60_000,
        "managed timer constants must remain aligned with Delphi/source policy");
});

Run("Structured wire parsing distinguishes incomplete, length, code, and CRC errors", () =>
{
    var message = new DbDefaultMessage(0x0102030405060708, 11000, 1, 2, 3);
    byte[] payload = Ascii("123456789");
    byte[] frame = DataEngine.CreateWireFrame(message, payload);

    Check(DataEngine.TryParseWireFrame(
            frame,
            out DbWireMessage? parsed,
            out int consumed,
            out DbWireParseError parseError,
            out string? error) &&
          parseError == DbWireParseError.None &&
          error is null &&
          parsed is not null &&
          parsed.Value.Message == message &&
          parsed.Value.Payload.SequenceEqual(payload) &&
          consumed == frame.Length,
        "valid frame must parse with full consumed length and structured None status");

    Check(!DataEngine.TryParseWireFrame(
            frame.AsSpan(0, DataEngine.WireHeaderSize - 1),
            out _,
            out int shortHeaderConsumed,
            out DbWireParseError shortHeaderError,
            out string? shortHeaderMessage) &&
          shortHeaderError == DbWireParseError.NeedMoreData &&
          shortHeaderConsumed == 0 &&
          shortHeaderMessage is null,
        "a short header must report NeedMoreData without an error");

    Check(!DataEngine.TryParseWireFrame(
            frame.AsSpan(0, DataEngine.WireHeaderSize + 3),
            out _,
            out int shortPayloadConsumed,
            out DbWireParseError shortPayloadError,
            out _) &&
          shortPayloadError == DbWireParseError.NeedMoreData &&
          shortPayloadConsumed == 0,
        "an incomplete payload must report NeedMoreData");

    byte[] negative = BuildFrame(
        new DbDefaultMessage(0, 11010, 0, 0, 0),
        Array.Empty<byte>(),
        declaredLength: -7);
    Check(!DataEngine.TryParseWireFrame(
            negative,
            out _,
            out int negativeConsumed,
            out DbWireParseError negativeError,
            out string? negativeMessage) &&
          negativeError == DbWireParseError.InvalidLength &&
          negativeConsumed == 0 &&
          negativeMessage == "Invalid DB frame length -7.",
        "negative declared length must remain the documented strict managed guard");

    byte[] oversized = BuildFrame(
        new DbDefaultMessage(0, 11010, 0, 0, 0),
        Array.Empty<byte>(),
        declaredLength: DataEngine.MaxWirePayloadLength + 1);
    Check(!DataEngine.TryParseWireFrame(
            oversized,
            out _,
            out _,
            out DbWireParseError oversizedError,
            out _) &&
          oversizedError == DbWireParseError.InvalidLength,
        "declared length above the managed limit must be rejected as InvalidLength");

    byte[] wrongCode = BuildFrame(message, payload, code: DataEngine.RunGateCode ^ 1u);
    Check(!DataEngine.TryParseWireFrame(
            wrongCode,
            out _,
            out int codeConsumed,
            out DbWireParseError codeError,
            out string? codeMessage) &&
          codeError == DbWireParseError.CodeMismatch &&
          codeConsumed == wrongCode.Length &&
          codeMessage == "DB frame code mismatch.",
        "wrong run-gate code must consume the complete frame and report CodeMismatch");

    byte[] badCrc = BuildFrame(message, payload, crc: DataEngine.LegacyBufferCrc(payload) ^ 1u);
    Check(!DataEngine.TryParseWireFrame(
            badCrc,
            out _,
            out int crcConsumed,
            out DbWireParseError crcError,
            out string? crcMessage) &&
          crcError == DbWireParseError.CrcMismatch &&
          crcConsumed == badCrc.Length &&
          crcMessage == "DB frame CRC mismatch.",
        "bad payload CRC must consume the complete frame and report CrcMismatch");

    Check(DataEngine.LegacyBufferCrc(payload) == 0xD7C97410u,
        "CheckCrc 123456789 vector must remain 0xD7C97410");
    byte[] zeroFrame = BuildFrame(new DbDefaultMessage(0, 1014, 0, 0, 0), Array.Empty<byte>(), crc: 0);
    Check(DataEngine.TryParseWireFrame(zeroFrame, out _, out _, out DbWireParseError zeroError, out _) &&
          zeroError == DbWireParseError.None,
        "zero-length frame with CRC zero must parse");
    byte[] nonzeroEmptyCrc = BuildFrame(new DbDefaultMessage(0, 1014, 0, 0, 0), Array.Empty<byte>(), crc: 1);
    Check(!DataEngine.TryParseWireFrame(nonzeroEmptyCrc, out _, out _, out DbWireParseError emptyCrcError, out _) &&
          emptyCrcError == DbWireParseError.CrcMismatch,
        "managed empty-frame CRC check remains stricter than Delphi's skipped nLength=0 CRC");
});

Run("Response decoder matches Delphi per-opcode length, delimiter, and status rules", () =>
{
    byte[] humanSuccessPayload = SlashConcat(new byte[] { 1, 2, 3 }, new byte[] { 4, 5 });
    DbResponse humanOk = Decode(11000, humanSuccessPayload.Length, humanSuccessPayload, series: 0);
    Check(humanOk.Disposition == DbResponseDisposition.HostAction &&
          humanOk.StatusSource == DbResponseStatusSource.Series &&
          humanOk.StatusCode == 0 &&
          humanOk.IsSuccess == true &&
          humanOk.HasRecordDelimiter &&
          BytesEqual(humanOk.RecordBytes, 1, 2, 3) &&
          BytesEqual(humanOk.ResultBytes, 4, 5),
        "successful LoadHuman must dispatch split header/data");

    DbResponse humanFailure = Decode(11000, 2, new byte[] { 9, 8 }, series: 3);
    Check(humanFailure.Disposition == DbResponseDisposition.ObserveOnly &&
          humanFailure.StatusSource == DbResponseStatusSource.Series &&
          humanFailure.StatusCode == 3 &&
          humanFailure.IsSuccess == false &&
          !humanFailure.HasRecordDelimiter &&
          BytesEqual(humanFailure.RecordBytes, 9, 8),
        "failed LoadHuman logs only and does not dispatch to UserEngine");

    Check(Decode(11000, 3, new byte[] { 1, 2 }, series: 0).Disposition == DbResponseDisposition.LengthMismatch,
        "LoadHuman Recog mismatch must be rejected");
    Check(Decode(11000, 2, new byte[] { 1, 2 }, series: 0).Disposition == DbResponseDisposition.MissingDelimiter,
        "successful LoadHuman without slash must be rejected");

    DbResponse saveOk = Decode(11001, 0, Array.Empty<byte>(), series: 0);
    Check(saveOk.Disposition == DbResponseDisposition.ObserveOnly && saveOk.IsSuccess == true,
        "successful SaveHuman is an acknowledgement with no UserEngine dispatch");
    byte[] saveErrorPayload = SlashConcat(Ascii("acct"), Ascii("char"));
    DbResponse saveError = Decode(11001, saveErrorPayload.Length, saveErrorPayload, series: 2);
    Check(saveError.Disposition == DbResponseDisposition.ObserveOnly &&
          saveError.IsSuccess == false &&
          saveError.HasRecordDelimiter &&
          BytesEqual(saveError.RecordBytes, Ascii("acct")) &&
          BytesEqual(saveError.ResultBytes, Ascii("char")),
        "SaveHuman error payload splits encoded account/character for host logging");
    Check(Decode(11001, 1, Array.Empty<byte>(), series: 2).Disposition == DbResponseDisposition.LengthMismatch,
        "SaveHuman Recog mismatch must be rejected");
    Check(Decode(11001, 2, new byte[] { 1, 2 }, series: 2).Disposition == DbResponseDisposition.MissingDelimiter,
        "nonempty SaveHuman failure payload without slash must be classified as MissingDelimiter");

    DbResponse dummy = Decode(11010, 1, new byte[] { 7 }, series: 1);
    Check(dummy.Disposition == DbResponseDisposition.HostAction &&
          dummy.StatusSource == DbResponseStatusSource.Series &&
          dummy.StatusCode == 1 &&
          dummy.IsSuccess == false,
        "LoadDummy dispatches both success and failure status values");

    byte[] heroSuccessPayload = SlashConcat(new byte[] { 6, 7 }, new byte[] { 8 });
    DbResponse heroOk = Decode(11003, heroSuccessPayload.Length, heroSuccessPayload, series: 0);
    DbResponse heroFailure = Decode(11003, 2, new byte[] { 6, 7 }, series: 2);
    Check(heroOk.Disposition == DbResponseDisposition.HostAction &&
          heroOk.HasRecordDelimiter &&
          BytesEqual(heroOk.ResultBytes, 8) &&
          heroFailure.Disposition == DbResponseDisposition.ObserveOnly &&
          heroFailure.IsSuccess == false,
        "LoadHero dispatches successful split payloads but only logs failures");
    Check(Decode(11003, 1, new byte[] { 6 }, series: 0).Disposition == DbResponseDisposition.MissingDelimiter,
        "successful LoadHero requires its slash delimiter");

    Check(Decode(11004, 0, Array.Empty<byte>(), series: 0).Disposition == DbResponseDisposition.ObserveOnly &&
          Decode(11004, 1, Array.Empty<byte>(), series: 4).Disposition == DbResponseDisposition.LengthMismatch &&
          Decode(11004, 2, new byte[] { 3, 4 }, series: 4).Disposition == DbResponseDisposition.MissingDelimiter,
        "SaveHero is acknowledgement-only and still enforces Recog length");

    foreach (ushort ident in new ushort[] { 11002, 11005, 11006, 11008, 11009 })
    {
        DbResponse response = Decode(ident, 2, new byte[] { 10, 11 }, series: 4);
        Check(response.Disposition == DbResponseDisposition.HostAction &&
              response.StatusSource == DbResponseStatusSource.Series &&
              response.StatusCode == 4 &&
              response.IsSuccess == false,
            $"opcode {ident} must dispatch with Series status");
        Check(Decode(ident, 3, new byte[] { 10, 11 }, series: 0).Disposition == DbResponseDisposition.LengthMismatch,
            $"opcode {ident} must enforce Recog/payload equality");
    }

    byte[] storagePayload = SlashConcat(new byte[] { 20 }, new byte[] { 21, 22 });
    DbResponse storage = Decode(11007, storagePayload.Length, storagePayload, param: 2, series: 1);
    Check(storage.Disposition == DbResponseDisposition.HostAction &&
          storage.StatusCode == 1 &&
          storage.IsSuccess == false &&
          storage.Message.Param == 2 &&
          BytesEqual(storage.ResultBytes, 21, 22),
        "QueryStorageHero dispatches failure status plus result text and keeps Param count");
    Check(Decode(11007, 1, new byte[] { 20 }, series: 0).Disposition == DbResponseDisposition.MissingDelimiter,
        "QueryStorageHero requires a slash even on failure");

    byte[] rankPayload = SlashConcat(new byte[] { 30 }, new byte[] { 31, 32 });
    DbResponse rank = Decode(11011, rankPayload.Length, rankPayload, param: 7, series: 37);
    Check(rank.Disposition == DbResponseDisposition.HostAction &&
          rank.StatusSource == DbResponseStatusSource.None &&
          rank.IsSuccess is null &&
          rank.Message.Param == 7 &&
          rank.Message.Series == 37 &&
          BytesEqual(rank.RecordBytes, 30) &&
          BytesEqual(rank.ResultBytes, 31, 32),
        "GetRankData treats Series as result count on success and preserves Param");
    DbResponse rankFailure = Decode(11011, -1, Array.Empty<byte>(), series: 2);
    Check(rankFailure.Disposition == DbResponseDisposition.LengthMismatch &&
          rankFailure.StatusSource == DbResponseStatusSource.Series &&
          rankFailure.StatusCode == 2 &&
          rankFailure.IsSuccess == false,
        "negative-Recog GetRankData failure remains non-actionable but exposes Series error");
    Check(Decode(11011, 1, new byte[] { 30 }, series: 0).Disposition == DbResponseDisposition.MissingDelimiter,
        "GetRankData requires its slash delimiter");

    byte[] cachePayload = SlashConcat(new byte[] { 40 }, new byte[] { 41 });
    DbResponse cache = Decode(11017, cachePayload.Length, cachePayload, param: 0x1234, tag: 0x5678);
    Check(cache.Disposition == DbResponseDisposition.HostAction &&
          cache.RecordBytes.IsEmpty &&
          BytesEqual(cache.ResultBytes, cachePayload) &&
          cache.Message.Param == 0x1234 &&
          cache.Message.Tag == 0x5678,
        "CacheRankData dispatches the complete ranking list and preserves tick words in Param/Tag");
    Check(Decode(11017, -1, Array.Empty<byte>()).Disposition == DbResponseDisposition.NotModified &&
          Decode(11017, 0, Array.Empty<byte>()).Disposition == DbResponseDisposition.LengthMismatch &&
          Decode(11017, 1, Array.Empty<byte>()).Disposition == DbResponseDisposition.LengthMismatch,
        "CacheRankData distinguishes Delphi's -1 sentinel from nonpositive/mismatched lengths");

    byte[] queryPayload = SlashConcat(new byte[] { 50 }, new byte[] { 51 });
    DbResponse query = Decode(11012, queryPayload.Length, queryPayload, param: 42, series: 0);
    Check(query.Disposition == DbResponseDisposition.HostAction &&
          query.Message.Param == 42 &&
          BytesEqual(query.RecordBytes, 50) &&
          BytesEqual(query.ResultBytes, 51),
        "QueryHumanInfo dispatches split payload and leaves Param count on the header");

    DbResponse changeGold = Decode(11013, 999, new byte[] { 1 }, series: 1);
    Check(changeGold.Disposition == DbResponseDisposition.ObserveOnly &&
          changeGold.StatusSource == DbResponseStatusSource.Series &&
          changeGold.StatusCode == 1 &&
          changeGold.IsSuccess == false,
        "ChangeGold intentionally ignores Recog/payload and exposes Series status");

    DbResponse buy = Decode(11018, 4, new byte[] { 1, 2, 3, 4 }, param: 5, series: 0);
    DbResponse sell = Decode(11019, 1, new byte[] { 1 }, param: 0, series: 0);
    Check(buy.Disposition == DbResponseDisposition.HostAction &&
          buy.StatusSource == DbResponseStatusSource.Param &&
          buy.StatusCode == 5 &&
          buy.IsSuccess == false &&
          sell.Disposition == DbResponseDisposition.HostAction &&
          sell.StatusCode == 0 &&
          sell.IsSuccess == true,
        "BuyPlayer and SellPlayerDelegator decode status from Param");
    Check(Decode(11018, 0, new byte[] { 1 }, param: 0).Disposition == DbResponseDisposition.LengthMismatch,
        "BuyPlayer still enforces Recog/payload length");

    Check(Decode(11015, 1, Array.Empty<byte>()).Disposition == DbResponseDisposition.ObserveOnly &&
          Decode(11016, 1, Array.Empty<byte>()).Disposition == DbResponseDisposition.ObserveOnly,
        "initial-list server acknowledgements are observe-only despite Recog=1 and empty payload");
    DbResponse unsupported = Decode(12345, 0, Array.Empty<byte>());
    Check(Decode(8888, 0, Array.Empty<byte>()).Disposition == DbResponseDisposition.ServerFailure &&
          unsupported.Kind == DbResponseKind.Unknown &&
          unsupported.Disposition == DbResponseDisposition.Unsupported,
        "DBR_FAIL and unknown opcodes must be distinguished without inventing host actions");

    var sent = new DbRequestToken(4, 9, DbTaskType.LoadHuman, 1000, 11000, 1_000);
    var context = new DbResponseContext(4, true, 3_500, sent, 2_500);
    Check(context.HasMatchedRequest &&
          context.IsRequestOlderThan(2_500) &&
          !context.IsRequestOlderThan(2_501) &&
          !context.IsRequestOlderThan(0),
        "request-age timeout policy is host-visible and opt-in without changing default dispatch");
});

await RunAsync("Legacy hosts still receive one raw OnWireMessage per valid frame", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        byte[] response = BuildFrame(new DbDefaultMessage(1, 11010, 0, 0, 0), new byte[] { 7, 8, 9 });
        await stream.WriteAsync(response, CancellationToken.None);
        await WaitUntilAsync(() => host.WireMessages.Count == 1, TimeSpan.FromSeconds(3));

        Check(host.WireMessages.TryDequeue(out DbWireMessage wire) &&
              wire.Message.Ident == 11010 &&
              wire.Message.Recog == 1 &&
              wire.Payload.SequenceEqual(new byte[] { 7, 8, 9 }),
            "legacy host must receive the validated raw frame once");
        Check(host.ProtocolErrors.IsEmpty,
            "valid semantic response must not surface a protocol error");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Typed response host gets decoded status/context before the send gate reopens", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingResponseHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        CapturedFrame magic = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        CapturedFrame items = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        CapturedFrame task = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(magic.Message.Ident == 1015 && items.Message.Ident == 1016 && task.Message.Ident == 1000,
            "initial lists and the queued LoadHuman must precede the response");
        Check(!engine.SendGateOpen, "a non-exempt task must close the send gate");

        host.MonotonicMilliseconds += 2_500;
        byte[] payload = SlashConcat(new byte[] { 1, 2, 3 }, new byte[] { 4, 5 });
        byte[] response = BuildFrame(
            new DbDefaultMessage(payload.Length, 11000, 0, 0, 0),
            payload);
        await stream.WriteAsync(response, CancellationToken.None);
        await WaitUntilAsync(() => host.Observations.Count == 1, TimeSpan.FromSeconds(3));

        Check(host.Observations.TryDequeue(out (DbResponse Response, bool SendGateOpen) observation),
            "typed response host must receive the decoded response");
        DbResponse decoded = observation.Response;
        Check(decoded.Kind == DbResponseKind.LoadHuman &&
              decoded.Disposition == DbResponseDisposition.HostAction &&
              decoded.StatusSource == DbResponseStatusSource.Series &&
              decoded.StatusCode == 0 &&
              decoded.IsSuccess == true &&
              decoded.RecordBytes.Span.SequenceEqual(new byte[] { 1, 2, 3 }) &&
              decoded.ResultBytes.Span.SequenceEqual(new byte[] { 4, 5 }),
            "typed callback must see Delphi-equivalent response fields and slices");
        Check(!observation.SendGateOpen,
            "Delphi reopens FIsCanSend after dispatch; callback must observe the gate still closed");
        Check(decoded.Context.IsCurrentConnection &&
              decoded.Context.ConnectionGeneration == engine.ConnectionGeneration &&
              decoded.Context.HasMatchedRequest &&
              decoded.Context.Request is DbRequestToken token &&
              token.ConnectionGeneration == engine.ConnectionGeneration &&
              token.TaskType == DbTaskType.LoadHuman &&
              token.RequestIdent == 1000 &&
              token.ExpectedResponseIdent == 11000 &&
              token.RequestSequence > 0 &&
              decoded.Context.RequestAgeMilliseconds == 2_500,
            "response context must carry current generation, matched local request, and host-clock age");
        Check(decoded.Context.IsRequestOlderThan(2_500),
            "configured host timeout policy must see elapsed request age");
        Check(host.WireMessages.IsEmpty,
            "IDbEngineResponseHost replaces raw OnWireMessage delivery for valid frames");

        await WaitUntilAsync(() => engine.SendGateOpen, TimeSpan.FromSeconds(2));
        Check(engine.SendGateOpen, "send gate must reopen after the response callback returns");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Fragmented and coalesced response frames decode in wire order", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingResponseHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        byte[] first = BuildFrame(new DbDefaultMessage(1, 11010, 0, 0, 0), new byte[] { 1 });
        byte[] second = BuildFrame(new DbDefaultMessage(2, 11009, 0, 0, 4), new byte[] { 2, 3 });
        byte[] combined = new byte[first.Length + second.Length];
        first.CopyTo(combined, 0);
        second.CopyTo(combined, first.Length);

        await stream.WriteAsync(combined.AsMemory(0, 10), CancellationToken.None);
        await Task.Delay(60);
        Check(host.Observations.IsEmpty,
            "a partial header must not dispatch a response");

        await stream.WriteAsync(combined.AsMemory(10), CancellationToken.None);
        await WaitUntilAsync(() => host.Observations.Count == 2, TimeSpan.FromSeconds(3));
        DbResponse[] responses = host.Observations.Select(o => o.Response).ToArray();
        Check(responses[0].Kind == DbResponseKind.LoadDummy &&
              responses[0].Disposition == DbResponseDisposition.HostAction &&
              responses[1].Kind == DbResponseKind.RenameHero &&
              responses[1].StatusSource == DbResponseStatusSource.Series &&
              responses[1].StatusCode == 4 &&
              responses[1].IsSuccess == false,
            "fragmented/coalesced frames must dispatch in wire order with decoded statuses");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Semantic length and delimiter rejections stay non-protocol and host-visible", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingResponseHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        byte[] mismatch = BuildFrame(new DbDefaultMessage(3, 11000, 0, 0, 0), new byte[] { 1, 2 });
        byte[] missingDelimiter = BuildFrame(new DbDefaultMessage(2, 11000, 0, 0, 0), new byte[] { 1, 2 });
        await stream.WriteAsync(mismatch, CancellationToken.None);
        await WaitUntilAsync(() => host.Observations.Count == 1, TimeSpan.FromSeconds(3));
        await stream.WriteAsync(missingDelimiter, CancellationToken.None);
        await WaitUntilAsync(() => host.Observations.Count == 2, TimeSpan.FromSeconds(3));

        DbResponse[] responses = host.Observations.Select(o => o.Response).ToArray();
        Check(responses[0].Disposition == DbResponseDisposition.LengthMismatch &&
              responses[1].Disposition == DbResponseDisposition.MissingDelimiter,
            "decoder must classify Recog mismatch and missing delimiter separately");
        Check(host.ProtocolErrors.IsEmpty && host.WireMessages.IsEmpty,
            "Delphi silently ignores semantic rejections; they are not wire protocol errors or raw fallback");
        await WaitUntilAsync(() => engine.SendGateOpen, TimeSpan.FromSeconds(2));
        Check(engine.SendGateOpen,
            "a consumed semantic rejection must still reopen the send gate");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Reconnect clears request generations and new responses only match the new connection", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingResponseHost { Port = port };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        long firstGeneration;
        long firstSequence;
        using (var firstPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5)))
        {
            NetworkStream firstStream = firstPeer.GetStream();
            _ = await ReadWireFrameAsync(firstStream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(firstStream, TimeSpan.FromSeconds(5));
            CapturedFrame firstTask = await ReadWireFrameAsync(firstStream, TimeSpan.FromSeconds(5));
            Check(firstTask.Message.Ident == 1000, "first connection must send the queued LoadHuman");

            host.MonotonicMilliseconds += 1_000;
            byte[] payload = SlashConcat(new byte[] { 1 }, new byte[] { 2 });
            byte[] response = BuildFrame(new DbDefaultMessage(payload.Length, 11000, 0, 0, 0), payload);
            await firstStream.WriteAsync(response, CancellationToken.None);
            await WaitUntilAsync(() => host.Observations.Count == 1, TimeSpan.FromSeconds(3));
            host.Observations.TryDequeue(out (DbResponse Response, bool SendGateOpen) firstObservation);
            firstGeneration = firstObservation.Response.Context.ConnectionGeneration;
            firstSequence = firstObservation.Response.Context.Request?.RequestSequence ?? 0;
            Check(firstGeneration == engine.ConnectionGeneration && firstSequence > 0,
                "first response must match first connection/request token");
        }

        await WaitUntilAsync(() => !engine.Connected && host.DisconnectedCount >= 1, TimeSpan.FromSeconds(3));
        Check(engine.TrackedRequestCount == 0,
            "disconnect must clear tracked requests and the unacknowledged initial-list tokens");
        long generationAfterDisconnect = engine.ConnectionGeneration;
        Check(generationAfterDisconnect != firstGeneration,
            "disconnect must invalidate the old connection generation");

        host.MonotonicMilliseconds = 20_002;
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        using var secondPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream secondStream = secondPeer.GetStream();
        CapturedFrame secondMagic = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        CapturedFrame secondItems = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        CapturedFrame secondTask = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        Check(secondMagic.Message.Ident == 1015 &&
              secondItems.Message.Ident == 1016 &&
              secondTask.Message.Ident == 1000,
            "second connection must resend initial lists and the newly queued LoadHuman");

        byte[] secondPayload = SlashConcat(new byte[] { 3 }, new byte[] { 4 });
        byte[] secondResponse = BuildFrame(new DbDefaultMessage(secondPayload.Length, 11000, 0, 0, 0), secondPayload);
        await secondStream.WriteAsync(secondResponse, CancellationToken.None);
        await WaitUntilAsync(() => host.Observations.Count == 1, TimeSpan.FromSeconds(3));
        host.Observations.TryDequeue(out (DbResponse Response, bool SendGateOpen) secondObservation);
        DbResponseContext context = secondObservation.Response.Context;
        Check(context.IsCurrentConnection &&
              context.ConnectionGeneration != firstGeneration &&
              context.ConnectionGeneration == engine.ConnectionGeneration &&
              context.Request is DbRequestToken secondToken &&
              secondToken.ConnectionGeneration == context.ConnectionGeneration &&
              secondToken.RequestSequence > firstSequence,
            "new response must carry the new generation and a fresh local request sequence");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Keepalive and five-second send gate remain distinct host-clock timers", async () =>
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
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        CapturedFrame firstTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        CapturedFrame keepalive = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        Check(firstTask.Message.Ident == 1000 && keepalive.Message.Ident == 1014,
            "first task must be followed by the 10-second DB_CHECKCONNECT keepalive packet");

        host.MonotonicMilliseconds += 4_999;
        await Task.Delay(120);
        bool releasedEarly = false;
        try
        {
            CapturedFrame unexpected = await ReadWireFrameAsync(stream, TimeSpan.FromMilliseconds(180));
            releasedEarly = unexpected.Message.Ident == 1000;
        }
        catch (TimeoutException)
        {
        }
        Check(!releasedEarly, "send gate must stay closed until the full 5000 ms throttle elapses");

        host.MonotonicMilliseconds += 1;
        CapturedFrame secondTask = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(2));
        Check(secondTask.Message.Ident == 1000,
            "send gate must reopen at 5000 ms even without a response, matching Delphi's FSendSocketTick timer");
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Throwing protocol-error callback does not block gate release or later cleanup", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost
        {
            Port = port,
            ThrowOnProtocolError = true
        };
        var engine = new DataEngine(host, new PassthroughCodec());
        await using (engine)
        {
            engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
            engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
            host.MonotonicMilliseconds = 10_001;
            engine.Active = true;

            using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
            NetworkStream stream = peer.GetStream();
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
            _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

            byte[] badCrc = BuildFrame(
                new DbDefaultMessage(1, 11010, 0, 0, 0),
                new byte[] { 7 },
                crc: DataEngine.LegacyBufferCrc(new byte[] { 7 }) ^ 1u);
            await stream.WriteAsync(badCrc, CancellationToken.None);
            await WaitUntilAsync(() => host.ProtocolErrors.Count >= 1, TimeSpan.FromSeconds(3));

            CapturedFrame next = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(2));
            Check(next.Message.Ident == 1000,
                "a throwing OnProtocolError callback must not prevent the consumed bad frame from reopening the gate");
            Check(engine.Connected,
                "diagnostic callback failure must not tear down an otherwise live connection");

            await engine.DisconnectAsync();
            Check(!engine.Connected && host.DisconnectedCount == 1,
                "explicit disconnect after the callback failure must still publish disconnected state");
        }
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Throwing response callback disconnects and releases the socket", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingResponseHost
        {
            Port = port,
            ThrowOnResponse = true
        };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        byte[] response = BuildFrame(new DbDefaultMessage(1, 11010, 0, 0, 0), new byte[] { 7 });
        await stream.WriteAsync(response, CancellationToken.None);

        await WaitUntilAsync(() => !engine.Connected && host.DisconnectedCount == 1, TimeSpan.FromSeconds(3));
        Check(host.ProtocolErrors.Any(r => r.Contains("response callback failure", StringComparison.Ordinal)),
            "worker must report the response callback exception as a worker protocol error");
        await WaitForPeerEofAsync(stream);
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Explicit disconnect callback exception still propagates after socket cleanup", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost
        {
            Port = port,
            ThrowOnDisconnected = true
        };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        bool threw = false;
        try { await engine.DisconnectAsync(); }
        catch (InvalidOperationException ex) when (ex.Message == "disconnect callback failure") { threw = true; }
        Check(threw && !engine.Connected && host.DisconnectedCount == 1,
            "explicit DisconnectAsync must propagate OnDisconnected after publishing disconnected state");
        await WaitForPeerEofAsync(stream);
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("DisposeAsync clears queues and rethrows callback failure only after all teardown", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var host = new RecordingHost
        {
            Port = port,
            ThrowOnDisconnected = true
        };
        var engine = new DataEngine(host, new PassthroughCodec());
        engine.Enqueue(new DbTask(DbTaskType.LoadHuman, new object()));
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "acct", "human"));
        engine.Enqueue(new DbTask(DbTaskType.SaveHero, new object(), "acct", "hero"));
        Check(engine.PendingTaskCount == 2 && !engine.IsIdle,
            "gate-closed saves must remain queued while the first task awaits a response");

        bool threw = false;
        try { await engine.DisposeAsync(); }
        catch (InvalidOperationException ex) when (ex.Message == "disconnect callback failure") { threw = true; }
        Check(threw && !engine.Connected,
            "DisposeAsync must rethrow OnDisconnected after cancellation/cleanup");
        Check(engine.PendingTaskCount == 0 &&
              engine.GetWaitSaveHumanCount() == 0 &&
              engine.GetWaitSaveHeroCount() == 0 &&
              engine.IsIdle,
            "DisposeAsync must clear queued tasks and save counters even when OnDisconnected throws");
        await WaitForPeerEofAsync(stream);
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Reentrant disconnect inside OnConnected preserves notification order", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var events = new ConcurrentQueue<string>();
        var host = new RecordingHost { Port = port };
        var engine = new DataEngine(host, new PassthroughCodec());
        host.Engine = engine;
        host.ConnectedAction = () =>
        {
            events.Enqueue("connected-start");
            host.Engine!.DisconnectAsync().GetAwaiter().GetResult();
            events.Enqueue("connected-end");
        };
        host.DisconnectedAction = () => events.Enqueue("disconnected");

        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;
        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => events.Count == 3, TimeSpan.FromSeconds(3));
        string[] sequence = events.ToArray();
        Check(sequence.SequenceEqual(new[] { "connected-start", "disconnected", "connected-end" }),
            "reentrant OnConnected->DisconnectAsync must not deadlock or invert Started/Disconnected ordering");
        Check(!engine.Connected && host.ConnectedCount == 1 && host.DisconnectedCount == 1,
            "connection state and callbacks must remain balanced after reentrant disconnect");
        await engine.DisposeAsync();
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Concurrent DisconnectAsync calls share one teardown and callback", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var callbackEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCallback = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new RecordingHost { Port = port };
        host.DisconnectedAction = () =>
        {
            callbackEntered.TrySetResult(true);
            releaseCallback.Task.Wait(TimeSpan.FromSeconds(5));
        };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var peer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream stream = peer.GetStream();
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(stream, TimeSpan.FromSeconds(5));

        Task firstDisconnect = Task.Run(() => engine.DisconnectAsync());
        await callbackEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Task secondDisconnect = Task.Run(() => engine.DisconnectAsync());
        await Task.Delay(100);
        Check(!firstDisconnect.IsCompleted && !secondDisconnect.IsCompleted,
            "every concurrent DisconnectAsync caller must wait for the in-flight teardown/callback");

        releaseCallback.TrySetResult(true);
        await Task.WhenAll(firstDisconnect, secondDisconnect);
        Check(!engine.Connected && host.DisconnectedCount == 1,
            "shared teardown must publish disconnected state and invoke OnDisconnected exactly once");
        await WaitForPeerEofAsync(stream);
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Reconnect waits for the prior disconnect callback before connecting again", async () =>
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var events = new ConcurrentQueue<string>();
        var callbackEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCallback = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new RecordingHost { Port = port };
        host.ConnectedAction = () => events.Enqueue($"connected-{host.ConnectedCount}");
        host.DisconnectedAction = () =>
        {
            events.Enqueue("disconnected-start");
            callbackEntered.TrySetResult(true);
            releaseCallback.Task.Wait(TimeSpan.FromSeconds(5));
            events.Enqueue("disconnected-end");
        };
        await using var engine = new DataEngine(host, new PassthroughCodec());
        host.MonotonicMilliseconds = 10_001;
        engine.Active = true;

        using var firstPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream firstStream = firstPeer.GetStream();
        _ = await ReadWireFrameAsync(firstStream, TimeSpan.FromSeconds(5));
        _ = await ReadWireFrameAsync(firstStream, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => host.ConnectedCount == 1, TimeSpan.FromSeconds(2));

        Task disconnect = Task.Run(() => engine.DisconnectAsync());
        await callbackEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        host.MonotonicMilliseconds = 20_002;
        await Task.Delay(250);
        Check(host.ConnectedCount == 1 && !events.Contains("disconnected-end"),
            "worker must not publish a new connection while the prior OnDisconnected callback is still running");

        releaseCallback.TrySetResult(true);
        await disconnect;
        using var secondPeer = await AcceptWithinAsync(listener, TimeSpan.FromSeconds(5));
        NetworkStream secondStream = secondPeer.GetStream();
        CapturedFrame magic = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        CapturedFrame items = await ReadWireFrameAsync(secondStream, TimeSpan.FromSeconds(5));
        await WaitUntilAsync(() => host.ConnectedCount == 2, TimeSpan.FromSeconds(3));

        Check(magic.Message.Ident == 1015 && items.Message.Ident == 1016,
            "reconnect after callback completion must resend initial lists");
        Check(events.SequenceEqual(new[]
              {
                  "connected-1",
                  "disconnected-start",
                  "disconnected-end",
                  "connected-2"
              }),
            "callbacks must remain strictly ordered across disconnect and reconnect");
        host.DisconnectedAction = null;
    }
    finally
    {
        listener.Stop();
    }
});

await RunAsync("Concurrent DisposeAsync is idempotent and shares cleanup completion", async () =>
{
    var engine = new DataEngine(new RecordingHost(), new PassthroughCodec());
    engine.Enqueue(new DbTask(DbTaskType.SaveHuman, new object(), "acct", "human"));
    engine.Enqueue(new DbTask(DbTaskType.SaveHero, new object(), "acct", "hero"));
    Check(engine.PendingTaskCount == 2, "dispose setup must queue two saves");

    await Task.WhenAll(engine.DisposeAsync().AsTask(), engine.DisposeAsync().AsTask());
    await engine.DisposeAsync();
    Check(engine.PendingTaskCount == 0 &&
          engine.GetWaitSaveHumanCount() == 0 &&
          engine.GetWaitSaveHeroCount() == 0 &&
          engine.IsIdle,
        "concurrent disposal must complete once and clear the queue/counters");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"Wave39/011 reported {failures.Count} DataEngn response-boundary failure(s):");
    foreach (string failure in failures)
        Console.Error.WriteLine(" - " + failure);
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine("Wave39/011 DataEngn response-boundary release checks passed.");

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
        throw new TimeoutException($"timed out after {timeout} waiting for a frame header", ex);
    }
    catch (EndOfStreamException ex)
    {
        throw new InvalidOperationException("peer closed before a frame header completed", ex);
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
    if (length < 0 || length > DataEngine.MaxWirePayloadLength)
        throw new InvalidOperationException($"worker wrote invalid declared length {length}");

    byte[] payload = new byte[length];
    if (length > 0)
    {
        try
        {
            await stream.ReadExactlyAsync(payload.AsMemory(), timeoutSource.Token);
        }
        catch (OperationCanceledException ex)
        {
            throw new TimeoutException($"timed out after {timeout} waiting for a frame payload", ex);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidOperationException("peer closed before a frame payload completed", ex);
        }
    }

    if (code != DataEngine.RunGateCode || crc != DataEngine.LegacyBufferCrc(payload))
        throw new InvalidOperationException("worker wrote a frame with invalid code or CRC");
    return new CapturedFrame(code, crc, message, payload);
}

static async Task WaitForPeerEofAsync(NetworkStream stream)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
    byte[] buffer = new byte[1024];
    try
    {
        while (await stream.ReadAsync(buffer, timeout.Token) > 0)
        {
        }
    }
    catch (OperationCanceledException ex)
    {
        throw new InvalidOperationException("peer socket did not reach EOF after cleanup", ex);
    }
}

static byte[] BuildFrame(
    DbDefaultMessage message,
    ReadOnlySpan<byte> payload,
    uint? code = null,
    uint? crc = null,
    int? declaredLength = null)
{
    byte[] frame = new byte[DataEngine.WireHeaderSize + payload.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(frame, code ?? DataEngine.RunGateCode);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), crc ?? DataEngine.LegacyBufferCrc(payload));
    BinaryPrimitives.WriteInt64LittleEndian(frame.AsSpan(8), message.Recog);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(16), message.Ident);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(18), message.Param);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(20), message.Tag);
    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(22), message.Series);
    BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(24), declaredLength ?? payload.Length);
    payload.CopyTo(frame.AsSpan(DataEngine.WireHeaderSize));
    return frame;
}

readonly record struct CapturedFrame(uint Code, uint Crc, DbDefaultMessage Message, byte[] Payload);

class RecordingHost : IDbEngineHost
{
    private long _monotonicMilliseconds;
    private int _connectedCount;
    private int _disconnectedCount;

    public DataEngine? Engine { get; set; }
    public string Address => "127.0.0.1";
    public int Port { get; set; }
    public bool CacheRankData { get; set; }
    public long RankingTick { get; set; }
    public IReadOnlyList<(int Attribute, ushort Id, string Name)> Magic { get; set; } =
        Array.Empty<(int, ushort, string)>();
    public IReadOnlyList<string> Items { get; set; } = Array.Empty<string>();
    public Action? ConnectedAction { get; set; }
    public Action? DisconnectedAction { get; set; }
    public bool ThrowOnDisconnected { get; set; }
    public bool ThrowOnProtocolError { get; set; }
    public ConcurrentQueue<DbWireMessage> WireMessages { get; } = new();
    public ConcurrentQueue<string> ProtocolErrors { get; } = new();
    public int ConnectedCount => Volatile.Read(ref _connectedCount);
    public int DisconnectedCount => Volatile.Read(ref _disconnectedCount);
    public long MonotonicMilliseconds
    {
        get => Volatile.Read(ref _monotonicMilliseconds);
        set => Volatile.Write(ref _monotonicMilliseconds, value);
    }

    public IReadOnlyList<(int Attribute, ushort Id, string Name)> SnapshotMagicList() => Magic;
    public IReadOnlyList<string> SnapshotStandardItemNames() => Items;
    public virtual void OnWireMessage(DbWireMessage message) => WireMessages.Enqueue(message);
    public void OnConnected(string address, int port)
    {
        Interlocked.Increment(ref _connectedCount);
        ConnectedAction?.Invoke();
    }
    public void OnDisconnected()
    {
        Interlocked.Increment(ref _disconnectedCount);
        DisconnectedAction?.Invoke();
        if (ThrowOnDisconnected)
            throw new InvalidOperationException("disconnect callback failure");
    }
    public void OnProtocolError(string reason)
    {
        ProtocolErrors.Enqueue(reason);
        if (ThrowOnProtocolError)
            throw new InvalidOperationException("protocol error callback failure");
    }
}

sealed class RecordingResponseHost : RecordingHost, IDbEngineResponseHost
{
    public bool ThrowOnResponse { get; set; }
    public ConcurrentQueue<(DbResponse Response, bool SendGateOpen)> Observations { get; } = new();

    public void OnResponse(DbResponse response)
    {
        Observations.Enqueue((response, Engine?.SendGateOpen ?? false));
        if (ThrowOnResponse)
            throw new InvalidOperationException("response callback failure");
    }
}

sealed class PassthroughCodec : IDbDataCodec
{
    public byte[] EncodeTask(DbTaskType type, object recordValue) => Array.Empty<byte>();
    public byte[] EncodeBytes(ReadOnlySpan<byte> data) => data.ToArray();
    public byte[] EncodeLegacyText(string text) => Encoding.UTF8.GetBytes(text);
    public byte[] CompressRecord(ReadOnlySpan<byte> data) => data.ToArray();
}
