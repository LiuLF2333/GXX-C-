using GameOfGeeM2.CSharp.SelGate.RecoveredHandlers;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Bridges the recovered RichEdit log manager to the runtime log contract used by
/// <see cref="TFrmMain"/>.  The Delphi form keeps one log manager bound to the memo
/// window; constructing this adapter once preserves that lifetime and message order.
/// </summary>
public sealed class SelGateLogRuntimeAdapter : ISelGateLog, IDisposable
{
    private readonly SelGateLogManager _manager;
    private readonly bool _publishMessageWritten;
    private bool _disposed;

    public SelGateLogRuntimeAdapter(ISelGateLogWindow window,
        Func<DateTime>? now = null,
        Func<DateTime, string>? timeToStr = null,
        bool publishMessageWritten = false)
    {
        _manager = new SelGateLogManager(window, now, timeToStr);
        _publishMessageWritten = publishMessageWritten;
    }

    public event Action<string>? MessageWritten;

    public bool CheckLevel(int level)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _manager.CheckLevel(level);
    }

    public void Write(string message)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(message);
        _manager.Add(message);
        // The Delphi log manager owns the RichEdit append.  Do not publish back into
        // TFrmMain by default, otherwise the same line would be appended twice.  Hosts
        // that use a separate event-driven view can opt into notification explicitly.
        if (_publishMessageWritten) MessageWritten?.Invoke(message);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        MessageWritten = null;
    }
}
