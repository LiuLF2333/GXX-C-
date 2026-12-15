using System.Text;
using System.Collections;
using System.Reflection;
using GameOfGeeM2.CSharp.LogDataServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiFileSearchPool.pas"));
var delphiLogDataMain = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiLogDataMain.pas"));
Check(delphi.Contains("if nLen > 0 then", StringComparison.Ordinal),
    "Delphi conditionally reads a length-prefixed string payload only for positive lengths");
Check(delphi.Contains("if FMemoryStream.Read(sMapName[1], nLen) <> nLen then Break", StringComparison.Ordinal),
    "the string payload read is inside that positive-length branch");
Check(delphiLogDataMain.Contains("if nLen > 0 then", StringComparison.Ordinal),
    "Delphi LogDataMain conditionally reads string payloads only for positive lengths");

var encoding = Encoding.GetEncoding(1252);
byte[] fixture = BuildNegativeMapRecord(encoding)
    .Concat(BuildRecord(2, "NextMap", 17, 29, "Bob", "Sword", 7, "Alice", "second", encoding))
    .ToArray();
var source = new MemorySource(fixture);
await using var manager = new SearchManager(1, source, legacyEncoding: encoding);
manager.SearchActions[1] = true;
var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
manager.OnTaskComplete += task =>
{
    if (task.TaskId == 12) completed.TrySetResult();
};
manager.AddTask(new SearchTask(12, "negative-map-length.nlf"));
await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

var entries = manager.SearchDataList.OrderBy(entry => entry.Index).ToArray();
Check(entries.Length == 2, $"negative string length should preserve record parsing and alignment, got {entries.Length} rows");
Check(entries[0].Index == 12_000_001 && entries[0].MapName == string.Empty && entries[0].X == 41 && entries[0].Y == 73,
    "negative map length becomes an empty string without consuming the following coordinates");
Check(entries[0].ObjectName == "Alice" && entries[0].ItemName == "Potion" && entries[0].Timestamp.Year == 2025,
    "remaining fields in the record are decoded at their original offsets");
Check(entries[1].Index == 12_000_002 && entries[1].MapName == "NextMap" && entries[1].ObjectName == "Bob",
    "the following valid record remains aligned and searchable");

var tempRoot = Path.Combine(Path.GetTempPath(), $"log-data-audit-{Guid.NewGuid():N}");
Directory.CreateDirectory(tempRoot);
try
{
    var negativeRecordPath = Path.Combine(tempRoot, "negative-length.nlf");
    File.WriteAllBytes(negativeRecordPath, fixture);

    LogManageForm.LegacyEncoding = encoding;
    var managedEntries = LogManageForm.ReadLogFile(negativeRecordPath).Select(item => item.Entry).ToArray();
    Check(managedEntries.Length == 2 && managedEntries[0].MapName == string.Empty && managedEntries[0].X == 41 && managedEntries[0].Y == 73,
        "LogManage reader treats a negative map length as empty and stays aligned");
    Check(managedEntries[1].MapName == "NextMap" && managedEntries[1].ObjectName == "Bob",
        "LogManage reader parses the following record after a negative string length");

    await using (var runtime = new LogDataServerRuntime(new LogDataServerOptions
    {
        BaseDirectory = tempRoot,
        AnsiEncoding = encoding
    }))
    {
        var readLogRecords = typeof(LogDataServerRuntime).GetMethod("ReadLogRecords", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("LogDataMain record reader was not found");
        var remoteRows = ((IEnumerable)(readLogRecords.Invoke(runtime, new object[] { negativeRecordPath })
            ?? throw new InvalidOperationException("LogDataMain record reader returned null"))).Cast<object>().ToArray();
        Check(remoteRows.Length == 2 && ReadProperty<string>(remoteRows[0], "MapName") == string.Empty &&
              ReadProperty<int>(remoteRows[0], "X") == 41 && ReadProperty<int>(remoteRows[0], "Y") == 73,
            "LogDataMain reader treats a negative map length as empty and stays aligned");
        Check(ReadProperty<string>(remoteRows[1], "MapName") == "NextMap" &&
              ReadProperty<string>(remoteRows[1], "ObjectName") == "Bob",
            "LogDataMain reader parses the following record after a negative string length");
    }

    var highByteEntry = new LogEntry(0, 3, 103, 0x0100, "HighByte", 2, 3, "Alice", LogActorType.Human,
        "Potion", 42, "Bob", 20, 21, "high action", new DateTime(2025, 1, 2));
    var searchOptions = new LogSearchOptions
    {
        Actions = new HashSet<byte> { 1 }
    };
    var matches = typeof(LogManageForm).GetMethod("Matches", BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("LogManage action matcher was not found");
    var highByteMatches = (bool)(matches.Invoke(null, new object[] { highByteEntry, searchOptions })
        ?? throw new InvalidOperationException("LogManage action matcher returned null"));
    Check(highByteMatches,
        "LogManage action filter accepts a selected action in the high byte, as Delphi does");
}
finally
{
    Directory.Delete(tempRoot, recursive: true);
}

Console.WriteLine("Wave9/002 LogDataServer compatibility checks passed.");

static byte[] BuildNegativeMapRecord(Encoding encoding)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, encoding, leaveOpen: true);
    writer.Write(1);
    writer.Write(101);
    writer.Write((uint)1);
    writer.Write(-7); // Delphi nLen > 0 branch skips this string without reading bytes.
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

static byte[] BuildRecord(int server, string map, int x, int y, string actor, string item,
    int itemId, string target, string description, Encoding encoding, uint action = 1)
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
    writer.Write(new DateTime(2025, 1, 3, 4, 5, 6).ToOADate());
    return stream.ToArray();
}

static void WriteString(BinaryWriter writer, string value, Encoding encoding)
{
    byte[] bytes = encoding.GetBytes(value);
    writer.Write(bytes.Length);
    writer.Write(bytes);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static T ReadProperty<T>(object instance, string name) =>
    (T)(instance.GetType().GetProperty(name)?.GetValue(instance)
        ?? throw new InvalidOperationException($"LogDataMain row property {name} was not found"));

sealed class MemorySource(byte[] data) : ISearchLogFileSource
{
    public Stream OpenRead(string path) => new MemoryStream(data, writable: false);
}
