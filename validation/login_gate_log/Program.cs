using System.Collections.Concurrent;
using GameOfGeeM2.CSharp.LoginGate;

var host = new RecordingHost { ShowLogLevel = 3 };
var manager = new TLogMgr(host, _ => "08:09:10");
if (!manager.CheckLevel(3) || !manager.CheckLevel(0) || manager.CheckLevel(4))
    throw new Exception("Log level behavior failed.");
manager.Add("Unicode 日志");
if (host.Lines.Single() != "[08:09:10] Unicode 日志\r\n")
    throw new Exception("Format/boundary behavior failed.");

const int workers = 16;
const int messagesPerWorker = 2_000;
Parallel.For(0, workers, worker =>
{
    for (int i = 0; i < messagesPerWorker; i++) manager.Add($"w{worker}:{i}");
});

string[] snapshot = host.Lines.ToArray();
if (snapshot.Length != 1 + workers * messagesPerWorker)
    throw new Exception($"Expected {1 + workers * messagesPerWorker}, got {snapshot.Length}.");
if (snapshot.Any(line => !line.StartsWith("[08:09:10] ", StringComparison.Ordinal) || !line.EndsWith("\r\n", StringComparison.Ordinal)))
    throw new Exception("Concurrent append tore a log line.");
if (snapshot.Skip(1).Select(line => line[11..^2]).Distinct(StringComparer.Ordinal).Count() != workers * messagesPerWorker)
    throw new Exception("Concurrent append lost or duplicated messages.");

Console.WriteLine($"PASS: {snapshot.Length} atomic log entries, formatting, Unicode, and level bounds.");

sealed class RecordingHost : ILoginGateLogHost
{
    public int ShowLogLevel { get; set; }
    private readonly ConcurrentQueue<string> _lines = new();
    public IEnumerable<string> Lines => _lines.ToArray();
    public void AppendRichEditText(string text) => _lines.Enqueue(text);
}
