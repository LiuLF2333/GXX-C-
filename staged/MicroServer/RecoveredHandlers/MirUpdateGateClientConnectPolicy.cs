using System.Globalization;

namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Required socket operations used by the recovered uMirUpdateGate callback.</summary>
public interface IMirUpdateGateConnectSocket
{
    string? RemoteAddress { get; }
    void SendText(string text);
    void Close();
}

/// <summary>The fields read from a selected TServerRec.Socket and its W20 word.</summary>
public interface IMirUpdateGateServerEndpoint
{
    string? Address { get; }
    string? Host { get; }
    ushort Port { get; }
}

/// <summary>Lookups and logging owned by the original form and its database helpers.</summary>
public interface IMirUpdateGateConnectHost
{
    string? LookupArea(string ip);
    void Log(string message);
    IMirUpdateGateServerEndpoint? FindServerByIp(string ip);
}

/// <summary>
/// Source-backed body of TfrmMain.ServerSocket1ClientConnect. It logs the peer,
/// selects an endpoint by IP, sends its Address|Word-port or Host|Word-port, and
/// closes the incoming socket on the normal path even when no server was found.
/// </summary>
public static class MirUpdateGateClientConnectPolicy
{
    public static void Handle(IMirUpdateGateConnectSocket socket, IMirUpdateGateConnectHost host)
    {
        string ip = socket.RemoteAddress!;
        string? area = host.LookupArea(ip);
        host.Log($"检测到客户端连接,IP地址:{ip}，地区:{area}");

        IMirUpdateGateServerEndpoint? server = host.FindServerByIp(ip);
        if (server is not null)
        {
            if (!string.IsNullOrEmpty(server.Address))
            {
                socket.SendText(string.Concat(server.Address, "|", server.Port.ToString(CultureInfo.InvariantCulture)));
                host.Log($"成功分配最佳微端IP地址:{server.Address}");
            }
            else
            {
                socket.SendText(string.Concat(server.Host, "|", server.Port.ToString(CultureInfo.InvariantCulture)));
                host.Log($"成功分配最佳微端域名:{server.Host}");
            }
        }

        socket.Close();
    }
}
