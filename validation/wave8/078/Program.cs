using System.Collections.Concurrent;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

var sink = new RecordingSink();
var fixedTime = new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Local);
var logger = new TLogFile("relative\\sample.log", TLogMode.LogNew, sink, () => fixedTime);

Assert(sink.InitializedFile == "relative\\sample.log", "file name reaches initialization unchanged");
Assert(sink.InitializedMode == TLogMode.LogNew, "requested mode reaches initialization");
Assert(logger.MutexName == "Global\\72656C61746976655C73616D706C652E6C6F67", "mutex suffix encodes the Delphi ANSI path bytes");
// LogHelper.pas is a Delphi 7 unit: PChar is ANSI and BinToHex's count is Length(sName).
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
Assert(TLogFile.GetUniqueMutexName("éx", cp1252) == "E978", "mutex encoding follows Delphi ANSI PChar bytes for non-ASCII names");

logger.WriteLog("");
logger.WriteLog("plain message");
logger.WriteLog("count=%d, text=%s, percent=%%", 17, "ready");
logger.WriteLog("%1:s/%0:d", 23, "indexed");
logger.Dispose();

var entries = sink.Entries.ToArray();
Assert(entries.Length == 3, "empty message is ignored and Dispose drains all accepted writes");
Assert(entries[0].Line == "[2025-06-07 08:09:10] plain message", "single-string call is timestamped at enqueue time");
Assert(entries[1].Line == "[2025-06-07 08:09:10] count=17, text=ready, percent=%", "Delphi sequential format directives are preserved");
Assert(entries[2].Line == "[2025-06-07 08:09:10] indexed/23", "explicit Delphi format indexes are preserved");
Assert(entries.All(entry => entry.FileName == "relative\\sample.log" && entry.MutexName == logger.MutexName), "queued writes retain file and mutex names");

logger.WriteLog("after dispose");
Assert(sink.Entries.Count == 3, "writes after Dispose are ignored");

Console.WriteLine("Wave8/078 LogHelper checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingSink : ILogFileSink
{
    public string? InitializedFile { get; private set; }
    public TLogMode InitializedMode { get; private set; }
    public ConcurrentQueue<LogFileEntry> Entries { get; } = new();

    public void Initialize(string fileName, TLogMode mode)
    {
        InitializedFile = fileName;
        InitializedMode = mode;
    }

    public void AppendLine(string fileName, string mutexName, string line, TimeSpan mutexTimeout) =>
        Entries.Enqueue(new LogFileEntry(fileName, mutexName, line));
}
