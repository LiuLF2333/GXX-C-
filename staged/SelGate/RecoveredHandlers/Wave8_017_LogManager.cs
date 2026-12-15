namespace GameOfGeeM2.CSharp.SelGate.RecoveredHandlers;

/// <summary>
/// The narrow Win32 boundary used by the SelGate log manager. Implementations must preserve
/// the synchronous RichEdit message order when applying a line.
/// </summary>
public interface ISelGateLogWindow
{
    int ShowLogLevel { get; }
    int GetTextLength();
    void SelectText(int start, int end);
    void ReplaceSelection(string text, bool allowUndo);
    void ScrollLineDown();
}

/// <summary>Behavioral port of SelGate/LogManager.pas.</summary>
public sealed class SelGateLogManager
{
    private readonly ISelGateLogWindow _window;
    private readonly Func<DateTime> _now;
    private readonly Func<DateTime, string> _timeToStr;

    public SelGateLogManager(
        ISelGateLogWindow window,
        Func<DateTime>? now = null,
        Func<DateTime, string>? timeToStr = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _now = now ?? (() => DateTime.Now);
        _timeToStr = timeToStr ?? (value => value.ToString("T", System.Globalization.CultureInfo.CurrentCulture));
    }

    public bool CheckLevel(int showLevel) => _window.ShowLogLevel >= showLevel;

    public void Add(string? message)
    {
        string text = "[" + _timeToStr(_now()) + "] " + (message ?? string.Empty) + "\r\n";
        int length = _window.GetTextLength();
        int end = unchecked(length + text.Length);
        _window.SelectText(length, end);
        _window.ReplaceSelection(text, allowUndo: true);
        _window.ScrollLineDown();
    }
}
