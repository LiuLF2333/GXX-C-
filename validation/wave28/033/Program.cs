using System.Reflection;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var field = typeof(WinSock2).GetField("_lastSocketError", BindingFlags.NonPublic | BindingFlags.Static);
Check(field is not null && field.IsDefined(typeof(ThreadStaticAttribute)),
    "last socket error storage is per-thread");

WinSock2.WSASetLastError(WinSock2.WSAEACCES);
var childError = -1;
var child = new Thread(() =>
{
    childError = WinSock2.WSAGetLastError();
    WinSock2.WSASetLastError(WinSock2.WSAECONNRESET);
    Check(WinSock2.WSAGetLastError() == WinSock2.WSAECONNRESET,
        "worker reads and updates its own last socket error");
});
child.Start();
child.Join();

Check(childError == 0, "worker does not inherit the caller thread's error");
Check(WinSock2.WSAGetLastError() == WinSock2.WSAEACCES,
    "worker error updates do not overwrite caller thread state");

WinSock2.WSASetLastError(0);
Check(WinSock2.WSAGetLastError() == 0, "last socket error can be reset on current thread");
Console.WriteLine("LoginGate WinSock2 thread-local error checks passed.");
