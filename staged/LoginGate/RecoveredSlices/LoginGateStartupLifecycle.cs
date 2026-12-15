namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Small, host-neutral orchestration of the LoginGate form startup/teardown
/// sequence.  The VCL form performs these calls in a fixed order; keeping the
/// order in one adapter lets a real WinForms host supply IOCP/session services
/// without duplicating lifecycle policy.
/// </summary>
public sealed class LoginGateStartupLifecycle : IDisposable
{
    public sealed record Actions(
        Action<ILoginGateCallbacks, IntPtr> Initialize,
        Action<IntPtr> NotifyGameCenterFormHandle,
        Action LoadBlockedIpList,
        Action LoadBlockedIpAreaList,
        Action<int> ScheduleStartServiceTimer,
        Action<string> Log,
        Action StopService,
        Action Dispose);

    private readonly Actions _actions;
    private bool _disposed;

    public LoginGateStartupLifecycle(Actions actions)
        => _actions = actions ?? throw new ArgumentNullException(nameof(actions));

    /// <summary>Runs the FormCreate order. Exceptions are logged like Delphi's outer handler.</summary>
    public bool Start(ILoginGateCallbacks callbacks, IntPtr windowHandle, int timerMilliseconds = 100)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        try
        {
            _actions.Initialize(callbacks, windowHandle);
            _actions.NotifyGameCenterFormHandle(windowHandle);
            _actions.LoadBlockedIpList();
            _actions.LoadBlockedIpAreaList();
            _actions.ScheduleStartServiceTimer(timerMilliseconds);
            return true;
        }
        catch (Exception ex)
        {
            _actions.Log(ex.Message);
            return false;
        }
    }

    /// <summary>Stops a running service before disposal, preserving FormCloseQuery semantics.</summary>
    public void Shutdown(bool serviceStarted, bool confirmed)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (confirmed && serviceStarted) _actions.StopService();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _actions.Dispose();
    }
}
