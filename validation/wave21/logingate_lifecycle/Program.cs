using GameOfGeeM2.CSharp.LoginGate;

var events = new List<string>();
var actions = new LoginGateStartupLifecycle.Actions(
    (_, _) => events.Add("initialize"),
    _ => events.Add("notify"),
    () => events.Add("ip"),
    () => events.Add("area"),
    ms => { if (ms != 100) throw new InvalidOperationException("timer"); events.Add("schedule"); },
    message => events.Add("log:" + message),
    () => events.Add("stop"),
    () => events.Add("dispose"));
using var lifecycle = new LoginGateStartupLifecycle(actions);
Check(lifecycle.Start(new NoopCallbacks(), IntPtr.Zero), "startup succeeds");
Check(string.Join(',', events) == "initialize,notify,ip,area,schedule", "startup order matches Delphi FormCreate");
lifecycle.Shutdown(true, true);
Check(events[^1] == "stop", "confirmed close stops service");
lifecycle.Dispose();
lifecycle.Dispose();
Check(events[^1] == "dispose", "dispose is idempotent");

var closeGates = new List<string>();
using (var closeOnly = new LoginGateStartupLifecycle(new LoginGateStartupLifecycle.Actions(
    (_, _) => closeGates.Add("initialize"), _ => closeGates.Add("notify"),
    () => closeGates.Add("ip"), () => closeGates.Add("area"), _ => closeGates.Add("schedule"),
    m => closeGates.Add("log:" + m), () => closeGates.Add("stop"), () => closeGates.Add("dispose"))))
{
    closeOnly.Shutdown(false, true);
    closeOnly.Shutdown(true, false);
    Check(closeGates.Count == 0, "unstarted or unconfirmed close does not stop service");
}

var disposed = new LoginGateStartupLifecycle(actions);
disposed.Dispose();
var disposedThrows = false;
try { disposed.Start(new NoopCallbacks(), IntPtr.Zero); }
catch (ObjectDisposedException) { disposedThrows = true; }
Check(disposedThrows, "disposed lifecycle rejects startup");

var failed = new List<string>();
using var failing = new LoginGateStartupLifecycle(new LoginGateStartupLifecycle.Actions(
    (_, _) => throw new InvalidOperationException("boom"), _ => failed.Add("notify"),
    () => failed.Add("ip"), () => failed.Add("area"), _ => failed.Add("schedule"),
    m => failed.Add("log:" + m), () => failed.Add("stop"), () => failed.Add("dispose")));
Check(!failing.Start(new NoopCallbacks(), IntPtr.Zero), "startup failure is reported");
Check(failed.SequenceEqual(new[] { "log:boom" }), "startup failure is logged and later steps are skipped");
Console.WriteLine("LoginGate lifecycle checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class NoopCallbacks : ILoginGateCallbacks
{
    public void InitIOCPServer() { }
    public void CltOnRead(IGameServerConnection c, ReadOnlyMemory<byte> b) { }
    public void CltOnClose(IGameServerConnection c) { }
    public void ClientClosed(ILoginGateSession s, IGameServerConnection c) { }
    public void UserEnterEvent(ILoginGateUser u) { }
    public void UserLeaveEvent(ILoginGateUser u) { }
    public void UserReadBuffer(ILoginGateSession s, ReadOnlyMemory<byte> b, ref int n, ref bool ok) { }
}
