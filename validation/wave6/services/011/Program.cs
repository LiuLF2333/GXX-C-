using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var buffer = new byte[64];
var host = new ReadHost();
Check(!ClientReadDispatchPolicy.DispatchReceived(host, buffer, 9, 0), "zero-byte recv returns false without dispatch");
Check(host.Events.Count == 0, "zero-byte recv has no side effects");

Check(ClientReadDispatchPolicy.DispatchReceived(host, buffer, 13, 4), "positive recv returns true");
Check(host.Events.SequenceEqual(["bytes:13", "read:13"]), "accounting precedes callback and uses aggregate unread length");
Check(ReferenceEquals(host.Buffer, buffer), "read callback receives the same buffer instance");
Check(host.ReadLength == 13, "read callback receives aggregate unread length");

host = new ReadHost { ReadException = new InvalidOperationException("callback failed") };
Check(ClientReadDispatchPolicy.DispatchReceived(host, buffer, 21, 5), "callback error is swallowed after ReaderDone");
Check(host.Events.SequenceEqual(["bytes:21", "read:21", "done:5", "log-enabled:6", "log:Recv Buffer From Server Error: callback failed"]),
    "callback failure acknowledges only this recv, then queries and writes the log");

host = new ReadHost { ReadException = new ApplicationException("accounting failed"), LogEnabled = false };
Check(ClientReadDispatchPolicy.DispatchReceived(host, buffer, 8, 3), "accounting exception follows same catch path");
Check(host.Events.SequenceEqual(["bytes:8", "done:3", "log-enabled:6"]), "exception during byte accounting prevents callback and disabled log skips append");

host = new ReadHost { ReadException = new InvalidOperationException("first"), ReaderDoneException = new IOException("done") };
bool readerFailureEscaped = false;
try { ClientReadDispatchPolicy.DispatchReceived(host, buffer, 7, 2); }
catch (IOException exception) when (exception.Message == "done") { readerFailureEscaped = true; }
Check(readerFailureEscaped, "ReaderDone failure escapes instead of being swallowed or logged");
Check(host.Events.SequenceEqual(["bytes:7", "read:7", "done:2"]), "ReaderDone failure precedes logging");

Console.WriteLine("ClientReadDispatchPolicy checks passed.");

sealed class ReadHost : IClientReadDispatchHost
{
    public List<string> Events { get; } = [];
    public Exception? ReadException { get; init; }
    public Exception? ReaderDoneException { get; init; }
    public bool LogEnabled { get; init; } = true;
    public byte[]? Buffer { get; private set; }
    public uint ReadLength { get; private set; }

    public void AddReceivedBytes(uint aggregateUnreadLength)
    {
        Events.Add($"bytes:{aggregateUnreadLength}");
        if (ReadException?.Message == "accounting failed") throw ReadException;
    }

    public void OnReadEvent(byte[] receiveBuffer, uint aggregateUnreadLength)
    {
        Events.Add($"read:{aggregateUnreadLength}");
        Buffer = receiveBuffer;
        ReadLength = aggregateUnreadLength;
        if (ReadException is not null && ReadException.Message != "accounting failed") throw ReadException;
    }

    public void ReaderDone(uint receivedLength)
    {
        Events.Add($"done:{receivedLength}");
        if (ReaderDoneException is not null) throw ReaderDoneException;
    }

    public bool IsLogLevelEnabled(int level)
    {
        Events.Add($"log-enabled:{level}");
        return LogEnabled;
    }

    public void AddLog(string message) => Events.Add($"log:{message}");
}
