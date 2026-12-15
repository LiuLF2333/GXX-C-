using System.Collections;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static T ReadProperty<T>(object value, string name) =>
    (T)(value.GetType().GetProperty(name)?.GetValue(value)
        ?? throw new InvalidOperationException($"Missing {value.GetType().Name}.{name}"));

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var ansi = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
var delphiPool = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiFileSearchPool.pas"));
var delphiManage = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiLogManage.pas"));
var delphiMain = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiLogDataMain.pas"));
var delphiShare = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiLDShare.pas"));
var delphiManageSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiLogManage.pas"));
Check(delphiPool.Contains("Result := SearchActions[B1] or SearchActions[B2]", StringComparison.Ordinal),
    "Delphi local search checks both action bytes");
Check(delphiPool.Contains("if nLen > 0 then", StringComparison.Ordinal),
    "Delphi local search reads length-prefixed payload only for positive lengths");
Check(delphiManage.Contains("g_SearchManager.SearchActions[I] := True", StringComparison.Ordinal),
    "Delphi LogManage delegates selected action flags to the search manager");
Check(delphiMain.Contains("Result := SearchInfo.SearchActions[B1] or SearchInfo.SearchActions[B2]", StringComparison.Ordinal),
    "Delphi remote search checks both action bytes");
Check(delphiMain.Contains("if nLen > 0 then", StringComparison.Ordinal),
    "Delphi remote search reads length-prefixed payload only for positive lengths");
Check(delphiShare.Contains("TControlLogData = packed record", StringComparison.Ordinal),
    "Delphi LDShare defines the packed remote result record");
Check(delphiManageSource.Contains("nItemID := StrToIntDef(sItemID, 0)", StringComparison.Ordinal),
    "LogManage validates the item ID with Delphi SysUtils.StrToIntDef");
Check(DelphiLogText.TryParseInteger("$2A", out int hexItemId) && hexItemId == 42,
    "LogManage item ID parsing preserves Delphi dollar-prefixed hexadecimal input");
Check(DelphiLogText.TryParseInteger(" -42 ", out int signedItemId) && signedItemId == -42,
    "LogManage item ID parsing preserves signed decimal input");
Check(DelphiLogText.TryParseInteger("$FFFFFFFF", out int wrappedHexItemId) && wrappedHexItemId == -1,
    "eight-digit hexadecimal integer preserves signed Int32 bit pattern");
Check(!DelphiLogText.TryParseInteger("$not-hex", out _),
    "invalid hexadecimal integer falls back like Delphi StrToIntDef");
Check(DelphiLogText.Trim("\u00A0") == "\u00A0" && DelphiLogText.Trim("\u001F42\u001F") == "42",
    "LogManage input trimming follows Delphi SysUtils.Trim character boundaries");

byte[] negativeThenValid = BuildNegativeMapRecord(ansi)
    .Concat(BuildRecord(2, "NextMap", 17, 29, "Bob", "Sword", 7, "Alice", "second", ansi, action: 1,
        timestamp: new DateTime(2025, 1, 3, 4, 5, 6)))
    .ToArray();
var tempRoot = Path.Combine(Path.GetTempPath(), $"manifest031-{Guid.NewGuid():N}");
Directory.CreateDirectory(tempRoot);
try
{
    var filePath = Path.Combine(tempRoot, "negative-length.nlf");
    File.WriteAllBytes(filePath, negativeThenValid);

    await using (var manager = new SearchManager(1, legacyEncoding: ansi))
    {
        manager.SearchActions[1] = true;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        manager.OnTaskComplete += task => { if (task.TaskId == 7) completed.TrySetResult(); };
        manager.AddTask(new SearchTask(7, filePath));
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var rows = manager.SearchDataList.OrderBy(row => row.Index).ToArray();
        Check(rows.Length == 2 && rows[0].MapName == string.Empty && rows[0].X == 41 && rows[0].Y == 73,
            "SearchManager treats a negative field length as empty and preserves record alignment");
        Check(rows[1].MapName == "NextMap" && rows[1].ObjectName == "Bob",
            "SearchManager reads the following record after a negative field length");

        manager.ClearResults();
        var highActionPath = Path.Combine(tempRoot, "high-action.nlf");
        File.WriteAllBytes(highActionPath,
            BuildRecord(3, "Map", 2, 3, "Alice", "Potion", 42, "Bob", "high action", ansi,
                action: 0x0100, timestamp: new DateTime(2025, 1, 4)));
        var highActionDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        manager.OnTaskComplete += task => { if (task.TaskId == 8) highActionDone.TrySetResult(); };
        manager.AddTask(new SearchTask(8, highActionPath));
        await highActionDone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(manager.SearchDataList.Single().Action == 0x0100,
            "SearchManager action filtering honors the selected high action byte");
    }

    LogManageForm.LegacyEncoding = ansi;
    var manageRows = LogManageForm.ReadLogFile(filePath).Select(item => item.Entry).ToArray();
    Check(manageRows.Length == 2 && manageRows[0].MapName == string.Empty && manageRows[0].X == 41 && manageRows[0].Y == 73,
        "LogManage file reader treats a negative field length as empty and preserves alignment");
    Check(manageRows[1].MapName == "NextMap" && manageRows[1].ObjectName == "Bob",
        "LogManage file reader parses the following record after a negative field length");

    var highByteEntry = new LogEntry(0, 3, 103, 0x0100, "HighByte", 2, 3, "Alice", LogActorType.Human,
        "Potion", 42, "Bob", 20, 21, "high action", new DateTime(2025, 1, 4));
    var selectedLowByte = new LogSearchOptions { Actions = new HashSet<byte> { 1 } };
    var localMatcher = typeof(LogManageForm).GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("LogManage matcher missing");
    Check((bool)(localMatcher.Invoke(null, [highByteEntry, selectedLowByte]) ?? false),
        "LogManage action filter accepts a selected action from the high byte");

    await using (var runtime = new LogDataServerRuntime(new LogDataServerOptions
    {
        BaseDirectory = tempRoot,
        AnsiEncoding = ansi
    }))
    {
        var remoteReader = typeof(LogDataServerRuntime).GetMethod("ReadLogRecords", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("LogDataMain record reader missing");
        var remoteRows = ((IEnumerable)(remoteReader.Invoke(runtime, [filePath])
            ?? throw new InvalidOperationException("LogDataMain reader returned null"))).Cast<object>().ToArray();
        Check(remoteRows.Length == 2 && ReadProperty<string>(remoteRows[0], "MapName") == string.Empty &&
              ReadProperty<int>(remoteRows[0], "X") == 41 && ReadProperty<int>(remoteRows[0], "Y") == 73,
            "LogDataMain reader treats a negative field length as empty and preserves alignment");
        Check(ReadProperty<string>(remoteRows[1], "MapName") == "NextMap" &&
              ReadProperty<string>(remoteRows[1], "ObjectName") == "Bob",
            "LogDataMain reader parses the following record after a negative field length");

        var mainType = typeof(LogDataServerRuntime);
        var filterType = mainType.GetNestedType("SearchFilter", BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("LogDataMain search filter missing");
        var rowType = mainType.GetNestedType("LogRecord", BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("LogDataMain log record missing");
        var filter = Activator.CreateInstance(filterType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: [new DateTime(2025, 1, 1), new DateTime(2025, 1, 5), MakeActionFlags(1), 0, string.Empty, string.Empty, 0, string.Empty, 0],
            culture: null) ?? throw new InvalidOperationException("Could not construct LogDataMain test filter");
        var remoteRow = Activator.CreateInstance(rowType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: [3, 103, 0x0100u, "HighByte", 2, 3, "Alice", 1, "Potion", 42, "Bob", 20, 21, "high action", new DateTime(2025, 1, 4)],
            culture: null) ?? throw new InvalidOperationException("Could not construct LogDataMain test row");
        var remoteMatcher = mainType.GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("LogDataMain matcher missing");
        Check((bool)(remoteMatcher.Invoke(null, [filter, remoteRow]) ?? false),
            "LogDataMain remote action filter accepts a selected action from the high byte");
    }

    var encodedSearch = new TControlSearchInfo
    {
        SearchActions = MakeActionFlags(1),
        SearchWhere = 0
    }.Encode(ansi);
    Check(encodedSearch.Length == LDShare.ControlSearchInfoSize && TControlSearchInfo.Decode(encodedSearch, ansi).SearchActions[1],
        "LDShare round-trips the 256-byte action flag record layout");
    var controlRow = new TControlLogData(7, 8, 9, 0xAABBCCDD, "Map", -12, 34, "Alice", TLogActorType.latHero,
        "Potion", 42, "Bob", -78, 90, "Trade", new DateTime(2025, 1, 4, 5, 6, 7));
    var encodedControlRow = controlRow.Encode(ansi);
    Check(encodedControlRow.Length == LDShare.ControlLogDataSize && TControlLogData.Decode(encodedControlRow, ansi) == controlRow,
        "LDShare preserves the packed 305-byte remote result record layout");
}
finally
{
    Directory.Delete(tempRoot, recursive: true);
}

Console.WriteLine("Wave13 manifest task 031 checks passed.");

static bool[] MakeActionFlags(int selected)
{
    var flags = new bool[256];
    flags[selected] = true;
    return flags;
}

static byte[] BuildNegativeMapRecord(Encoding encoding)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, encoding, leaveOpen: true);
    writer.Write(1);
    writer.Write(101);
    writer.Write(1u);
    writer.Write(-7);
    writer.Write(41);
    writer.Write(73);
    WriteString(writer, "Alice", encoding);
    writer.Write((byte)LogActorType.Human);
    WriteString(writer, "Potion", encoding);
    writer.Write(42);
    WriteString(writer, "Bob", encoding);
    writer.Write(10);
    writer.Write(11);
    WriteString(writer, "trade", encoding);
    writer.Write(new DateTime(2025, 1, 2, 3, 4, 5).ToOADate());
    return stream.ToArray();
}

static byte[] BuildRecord(int server, string map, int x, int y, string actor, string item, int itemId,
    string target, string description, Encoding encoding, uint action, DateTime timestamp)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, encoding, leaveOpen: true);
    writer.Write(server);
    writer.Write(server + 100);
    writer.Write(action);
    WriteString(writer, map, encoding);
    writer.Write(x);
    writer.Write(y);
    WriteString(writer, actor, encoding);
    writer.Write((byte)LogActorType.Human);
    WriteString(writer, item, encoding);
    writer.Write(itemId);
    WriteString(writer, target, encoding);
    writer.Write(20);
    writer.Write(21);
    WriteString(writer, description, encoding);
    writer.Write(timestamp.ToOADate());
    return stream.ToArray();
}

static void WriteString(BinaryWriter writer, string value, Encoding encoding)
{
    var bytes = encoding.GetBytes(value);
    writer.Write(bytes.Length);
    writer.Write(bytes);
}
