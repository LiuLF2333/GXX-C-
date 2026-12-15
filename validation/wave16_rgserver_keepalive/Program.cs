using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

using var server = new TIocpTcpServer
{
    Address = IPAddress.Loopback.ToString(),
    Port = 0,
    SystemSocketHeartState = true
};
if (!server.Open()) throw new InvalidOperationException("server failed to open with heartbeat enabled");
if (!server.Active) throw new InvalidOperationException("server did not enter active state");
var listenerSocket = server.IocpCore.Socket ?? throw new InvalidOperationException("listener socket was not published");
var keepAlive = (int)listenerSocket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive)!;
if (keepAlive == 0) throw new InvalidOperationException("SO_KEEPALIVE was not enabled on the listening socket");
server.Close();
if (server.Active || server.IocpCore.Socket is not null) throw new InvalidOperationException("close did not clear listener state");
Console.WriteLine("RunGate server listener SO_KEEPALIVE check passed.");
