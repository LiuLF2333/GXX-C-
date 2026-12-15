namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required host operation corresponding to TCustomWinSocket.Close.</summary>
public interface IServerSocketClientErrorHost
{
    void CloseSocket();
}

/// <summary>
/// Ports TfrmMain.ServerSocket1ClientError: clear the caller's error code before
/// closing the connection. Sender and ErrorEvent are intentionally ignored.
/// </summary>
public static class ServerSocketClientErrorHandler
{
    public static void Handle(object? sender, object? errorEvent, ref int errorCode,
        IServerSocketClientErrorHost socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        errorCode = 0;
        socket.CloseSocket();
    }
}
