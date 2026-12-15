namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// Host boundary for TClientThread.ReadData side effects. The host supplies the
/// real client-thread counters, read event, ReaderDone buffer mutation, and log.
/// </summary>
public interface IClientReadDispatchHost
{
    void AddReceivedBytes(uint aggregateUnreadLength);
    void OnReadEvent(byte[] receiveBuffer, uint aggregateUnreadLength);
    void ReaderDone(uint receivedLength);
    bool IsLogLevelEnabled(int level);
    void AddLog(string message);
}

/// <summary>Source-ordered dispatch behavior from SelGate/ClientThread.pas ReadData.</summary>
public static class ClientReadDispatchPolicy
{
    public const string ReadErrorPrefix = "Recv Buffer From Server Error: ";

    /// <summary>
    /// A positive recv result succeeds even if accounting or the callback throws:
    /// Delphi catches that exception, acknowledges exactly the newly received byte
    /// count, and conditionally logs it. The byte counter receives aggregate RecvPos.
    /// </summary>
    public static bool DispatchReceived(
        IClientReadDispatchHost host,
        byte[] receiveBuffer,
        uint aggregateUnreadLength,
        uint receivedLength)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(receiveBuffer);

        if (receivedLength == 0)
            return false;

        try
        {
            host.AddReceivedBytes(aggregateUnreadLength);
            host.OnReadEvent(receiveBuffer, aggregateUnreadLength);
        }
        catch (Exception exception)
        {
            // In Delphi this executes before querying the log level. If it throws,
            // the exception escapes and the log check is skipped.
            host.ReaderDone(receivedLength);
            if (host.IsLogLevelEnabled(6))
                host.AddLog(ReadErrorPrefix + exception.Message);
        }

        return true;
    }
}
