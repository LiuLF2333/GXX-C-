using GameOfGeeM2.CSharp.SelGate;
using GameOfGeeM2.CSharp.SelGate.RecoveredHandlers;

var window = new ProbeWindow { ShowLogLevel = 5, TextLength = 4 };
var now = new DateTime(2026, 12, 14, 8, 9, 10);
using var log = new SelGateLogRuntimeAdapter(window, () => now, _ => "08:09:10");
string? eventMessage = null;
log.MessageWritten += message => eventMessage = message;

Check(log.CheckLevel(5), "equal level is enabled");
Check(!log.CheckLevel(6), "higher level is filtered");
log.Write("角色网关");
Check(eventMessage is null, "direct RichEdit mode does not append the line twice");
Check(window.Calls.SequenceEqual(new[] { "length", "select:4:21", "replace:[08:09:10] 角色网关\r\n", "scroll" }),
    "Delphi RichEdit call order is preserved");

using var eventLog = new SelGateLogRuntimeAdapter(window, () => now, _ => "08:09:10", publishMessageWritten: true);
eventLog.MessageWritten += message => eventMessage = message;
eventLog.Write("event");
Check(eventMessage == "event", "event-driven mode publishes after append");

log.Dispose();
CheckThrows<ObjectDisposedException>(() => log.CheckLevel(1), "disposed adapter rejects level checks");
CheckThrows<ObjectDisposedException>(() => log.Write("after dispose"), "disposed adapter rejects writes");

Console.WriteLine("SelGate log runtime checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckThrows<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class ProbeWindow : ISelGateLogWindow
{
    public int ShowLogLevel { get; set; }
    public int TextLength { get; set; }
    public List<string> Calls { get; } = new();
    public int GetTextLength() { Calls.Add("length"); return TextLength; }
    public void SelectText(int start, int end) => Calls.Add($"select:{start}:{end}");
    public void ReplaceSelection(string text, bool allowUndo) => Calls.Add($"replace:{text}");
    public void ScrollLineDown() => Calls.Add("scroll");
}
