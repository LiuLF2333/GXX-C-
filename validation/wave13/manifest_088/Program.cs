using System.Text.Json;
using GameOfGeeM2.CSharp.TcpListServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static void Contains(string text, string expected, string message) =>
    Check(text.Contains(expected, StringComparison.Ordinal), message);

var root = AppContext.BaseDirectory;
using var assignments = JsonDocument.Parse(Read("audit-assignments.json"));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "088");
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["TcpListServer\\DelphiSource\\TcpServer.pas"] = ["CSharpPort\\staged\\TcpListServer\\TcpServer.cs"],
    ["TcpListServer\\DelphiSource\\uMainForm.pas"] = ["CSharpPort\\staged\\TcpListServer\\uMainForm.cs"],
    ["TcpListServer\\DelphiSource\\uMainForm.ports.pas"] = [],
    ["TcpListServer\\DelphiSource\\WinSRWLock.pas"] = ["CSharpPort\\staged\\TcpListServer\\WinSRWLock.cs"]
};
var manifestFiles = task.GetProperty("files").EnumerateArray().ToArray();
Check(manifestFiles.Length == expected.Count, "task 088 has exactly its four assigned Delphi sources");
foreach (var file in manifestFiles)
{
    string source = file.GetProperty("source").GetString()!;
    string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(expected.TryGetValue(source, out string[]? expectedCandidates) &&
          candidates.SequenceEqual(expectedCandidates, StringComparer.Ordinal),
        $"task 088 mapping and candidate order are exact for {source}");
    Check(File.Exists(Path.Combine(root, Path.GetFileName(source))), $"assigned Delphi source is present: {source}");
    foreach (string candidate in candidates)
    {
        string stagedName = Path.GetFileName(candidate);
        Check(stagedName is "TcpServer.cs" or "uMainForm.cs" or "WinSRWLock.cs" &&
              File.Exists(Path.Combine(root, stagedName)), $"assigned C# candidate is linked for strict compilation: {candidate}");
    }
}

// uMainForm.ports.pas is explicitly an unconverted, duplicate source with no
// assigned candidate. The two source files are byte-identical in this checkout.
Check(File.ReadAllBytes(Path.Combine(root, "uMainForm.pas"))
        .SequenceEqual(File.ReadAllBytes(Path.Combine(root, "uMainForm.ports.pas"))),
    "the unmapped ports unit is an exact duplicate of the mapped form source");

string tcpPas = Read("TcpServer.pas");
string formPas = Read("uMainForm.pas");
string lockPas = Read("WinSRWLock.pas");
string tcpCs = Read("TcpServer.cs");
string formCs = Read("uMainForm.cs");
string lockCs = Read("WinSRWLock.cs");

// Source-evidenced queue and wire rules; do not call native SRW APIs or assert
// behavior belonging to the unavailable DIOCP engine.
Contains(tcpPas, "if (AData = nil) or (ALen <= 0) then", "Delphi queue ignores nil and non-positive appends");
Contains(tcpPas, "if ASize = 0 then", "Delphi queue handles zero-byte reads explicitly");
Contains(formPas, "PACK_MAGIC = $5676CF96", "Delphi request magic is source-proven");
Contains(formPas, "MAX_QUEUE  = $400", "Delphi receive queue bound is source-proven");
Contains(formPas, "MAX_NAME = $1FF", "Delphi request-name limit is source-proven");
Contains(formPas, "Contex.RequestCloseAfterSend", "Delphi response requests disconnect after sending");
Contains(lockPas, "procedure TWinSRWLock.BeginRead;", "Delphi lock wrapper exposes BeginRead");
Contains(lockPas, "procedure TWinSRWLock.AcquireExclusive;", "Delphi lock wrapper exposes its exclusive alias");

Contains(tcpCs, "if (data is null || length <= 0) return;", "C# queue preserves the safe append guard");
Contains(tcpCs, "if (_tail - _head < size) return false;", "C# queue refuses reads beyond available bytes");
Contains(tcpCs, "public bool QueuePeek(byte[]? destination, int size)", "C# queue exposes the source-mapped peek operation");
Contains(formCs, "private const uint PacketMagic = 0x5676CF96;", "C# request magic matches Delphi");
Contains(formCs, "private const int MaxRequestName = 0x1ff;", "C# request-name limit matches Delphi");
Contains(formCs, "internal static bool ShouldClearLog(int lineCount) => lineCount > 500;", "form log threshold helper is present");
Contains(lockCs, "AcquireSRWLockShared", "C# lock wrapper maps the recovered shared API");
Contains(lockCs, "TryAcquireSRWLockExclusive", "C# lock wrapper maps the recovered try-exclusive API");

var queue = new TByteQueue(4);
byte[] input = [1, 2, 3, 4];
queue.QueueAppend(input, input.Length);
input[0] = 99;
Check(queue.QueueCount == 4, "queue append records byte count");
byte[] peek = new byte[2];
Check(queue.QueuePeek(peek, peek.Length) && peek.SequenceEqual(new byte[] { 1, 2 }) && queue.QueueCount == 4,
    "queue peek copies without consuming and append owns its bytes");
Check(queue.QueuePeek(null, 4), "null-target peek checks availability without copying");
Check(!queue.QueuePeek(new byte[5], 5) && queue.QueueCount == 4, "short queue peek fails without consuming");
byte[] consumed = new byte[2];
Check(queue.QueueConsume(consumed, 2) && consumed.SequenceEqual(new byte[] { 1, 2 }) && queue.QueueCount == 2,
    "queue consume returns and removes bytes in FIFO order");
Check(queue.QueueConsume(null, 1) && queue.QueueCount == 1, "null-target consume discards bytes");
Check(queue.QueuePeek(null, 0) && queue.QueueConsume(null, 0) && queue.QueueCount == 1,
    "zero-byte queue operations succeed without changing count");
queue.QueueClear();
Check(queue.QueueCount == 0, "queue clear resets readable bytes");

Check(TfrmMain.ShouldClearLog(500) == false && TfrmMain.ShouldClearLog(501),
    "log clears only after the source threshold is exceeded");
Check(!TfrmMain.TryGetDoubleClickRow(-1, 3, out _) &&
      TfrmMain.TryGetDoubleClickRow(2, 3, out int row) && row == 2 &&
      !TfrmMain.TryGetDoubleClickRow(3, 3, out _),
    "double-click row lookup rejects misses and out-of-range indices");
Check(TfrmMain.IsStartRequested(["-Start"]) && TfrmMain.IsStartRequested(["-start"]) &&
      !TfrmMain.IsStartRequested(["-start", "extra"]), "startup switch comparison is case-insensitive and singular");

Console.WriteLine("Wave13 manifest task 088 Release checks passed.");
