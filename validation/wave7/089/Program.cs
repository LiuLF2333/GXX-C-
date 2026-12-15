using GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

var host = new RecordingHost();
OpenDirectoryShellExecutePolicy.Open("C:\\Server\\TcpListServer.exe", "列表", host);
Check(host.Calls.Count == 1, "ShellExecuteW called exactly once");
Check(host.Calls[0] == new ShellExecuteWideCall(0, null, "explorer.exe", "C:\\Server\\列表", null, 1),
    "call preserves exact ShellExecuteW parameters, literal concatenation, null directory, and SW_SHOWNORMAL");

OpenDirectoryShellExecutePolicy.Open("C:\\Server\\TcpListServer.exe", "", host);
Check(host.Calls[1].Parameters == "C:\\Server\\", "empty list directory opens executable directory");
OpenDirectoryShellExecutePolicy.Open("TcpListServer.exe", "relative", host);
Check(host.Calls[2].Parameters == "relative", "path without a separator contributes an empty directory");
OpenDirectoryShellExecutePolicy.Open("C:/Server/TcpListServer.exe", "..\\Data", host);
Check(host.Calls[3].Parameters == "C:/Server/..\\Data", "forward slash and unnormalized relative list directory are retained");

var error = new InvalidOperationException("ShellExecute failed");
var failing = new RecordingHost { Failure = error };
try
{
    OpenDirectoryShellExecutePolicy.Open("C:\\Server\\app.exe", "x", failing);
    throw new InvalidOperationException("expected ShellExecute host exception");
}
catch (InvalidOperationException actual) when (ReferenceEquals(actual, error))
{
}
Check(failing.Calls.Count == 1, "host exception propagates without retrying");

bool nullHostRejected = false;
try { OpenDirectoryShellExecutePolicy.Open("C:\\app.exe", "x", null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "required ShellExecute host is not replaced by a no-op");

Console.WriteLine("Wave7 089 ShellExecuteW compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IShellExecuteWideHost
{
    public List<ShellExecuteWideCall> Calls { get; } = [];
    public Exception? Failure { get; init; }
    public void Execute(ShellExecuteWideCall call)
    {
        Calls.Add(call);
        if (Failure is not null) throw Failure;
    }
}
