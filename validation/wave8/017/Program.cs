using GameOfGeeM2.CSharp.SelGate.RecoveredHandlers;

var window = new FakeLogWindow { ShowLogLevel = 3, TextLength = 12 };
var manager = new SelGateLogManager(window, () => new DateTime(2026, 1, 2, 3, 4, 5), _ => "03:04:05");

Check(manager.CheckLevel(3), "equal level is enabled");
Check(manager.CheckLevel(2), "lower threshold is enabled");
Check(!manager.CheckLevel(4), "higher threshold is disabled");
Check(window.Calls.Count == 0, "level check does not mutate the log window");

manager.Add("100% ready %s");
string expected = "[03:04:05] 100% ready %s\r\n";
Check(window.Calls.SequenceEqual(new[]
{
    "length",
    $"select:12:{12 + expected.Length}",
    $"replace:undo:{expected}",
    "scroll"
}), "Add formats the message literally and preserves Win32 call order");

window.Calls.Clear();
window.TextLength = int.MaxValue;
manager.Add(null);
string emptyMessage = "[03:04:05] \r\n";
Check(window.Calls[1] == $"select:{int.MaxValue}:{unchecked(int.MaxValue + emptyMessage.Length)}",
    "selection end uses Delphi-compatible unchecked 32-bit arithmetic");
Check(window.Calls[2] == $"replace:undo:{emptyMessage}", "nil Delphi string maps to an empty message");

window.Calls.Clear();
window.FailAt = "select";
bool propagated = false;
try { manager.Add("x"); }
catch (InvalidOperationException ex) when (ex.Message == "select failure") { propagated = true; }
Check(propagated, "window failures propagate");
Check(window.Calls.SequenceEqual(new[] { "length", "select-failed" }),
    "a failed selection prevents replacement and scrolling");

Console.WriteLine("Wave8/017 SelGate log manager checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeLogWindow : ISelGateLogWindow
{
    public int ShowLogLevel { get; set; }
    public int TextLength { get; set; }
    public List<string> Calls { get; } = new();
    public string? FailAt { get; set; }

    public int GetTextLength()
    {
        Calls.Add("length");
        return TextLength;
    }

    public void SelectText(int start, int end)
    {
        if (FailAt == "select")
        {
            Calls.Add("select-failed");
            throw new InvalidOperationException("select failure");
        }
        Calls.Add($"select:{start}:{end}");
    }

    public void ReplaceSelection(string text, bool allowUndo) => Calls.Add($"replace:{(allowUndo ? "undo" : "no-undo")}:{text}");
    public void ScrollLineDown() => Calls.Add("scroll");
}
