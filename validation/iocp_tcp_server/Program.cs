using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

using var portProbe = new TcpListener(IPAddress.Loopback, 0);
portProbe.Start();
var port = (ushort)((IPEndPoint)portProbe.LocalEndpoint).Port;
portProbe.Stop();
var server = new TIocpTcpServer { Address = "127.0.0.1", Port = port };
if (server.IocpCore.RecvDataDefaultSize != 512)
    throw new Exception($"Delphi default receive size mismatch: {server.IocpCore.RecvDataDefaultSize}");
server.IocpCore.RecvDataDefaultSize = 2;
var accepted = new TaskCompletionSource<TIocpContext>(TaskCreationOptions.RunContinuationsAsynchronously);
var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
server.OnContextConnect = (_, ctx) => accepted.TrySetResult(ctx);
server.OnContextDisconnect = (_, _, _) => disconnected.TrySetResult();
server.OnRecvDataBuffer = (_, ctx, data, length, _) =>
{
    if (length > 2) throw new Exception($"Receive chunk exceeded configured buffer: {length}");
    ctx.PostSendBuffer(data, (int)length);
};
var echoed = new List<byte>();
server.OnSendDataBuffer = (_, _, data, length, _) =>
{
    lock (echoed)
    {
        echoed.AddRange(data.AsSpan(0, (int)length).ToArray());
        if (echoed.Count >= 4) sent.TrySetResult();
    }
};
if (!server.Open()) throw new Exception("server failed to open");
using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
await client.ConnectAsync(IPAddress.Loopback, port);
var context = await accepted.Task.WaitAsync(TimeSpan.FromSeconds(3));
await client.SendAsync(Encoding.ASCII.GetBytes("ping"), SocketFlags.None);
var response = new byte[4];
var read = 0;
while (read < response.Length)
    read += await client.ReceiveAsync(response.AsMemory(read), SocketFlags.None).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
if (Encoding.ASCII.GetString(response) != "ping") throw new Exception("echo mismatch");
await sent.Task.WaitAsync(TimeSpan.FromSeconds(3));
lock (echoed)
    if (Encoding.ASCII.GetString(echoed.Take(4).ToArray()) != "ping") throw new Exception("send callback mismatch");
context.Close();
await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(3));
server.Close();
Console.WriteLine("PASS accept/connect, event dispatch, queued echo send, disconnect");

