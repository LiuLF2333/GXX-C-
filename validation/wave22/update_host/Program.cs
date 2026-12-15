using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

namespace UpdateTransportHostCheck;

internal sealed class FakeSocket : IUpdateTransportSocket
{
    public bool IsConnected { get; set; } = true;
    public List<byte[]> Sent { get; } = new();
    public int MaxSend { get; set; } = int.MaxValue;
    public int Send(ReadOnlySpan<byte> data)
    {
        int count = Math.Min(MaxSend, data.Length);
        Sent.Add(data[..count].ToArray());
        return count;
    }
}

internal static class Program
{
    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    public static void Main()
    {
        var socket = new FakeSocket { MaxSend = 7 };
        var scheduler = new UpdateRequestScheduler(2);
        var host = new UpdateTransportHostComposition(scheduler, socket, mapPriority: true);
        host.OnConnected(100, "密码");
        Require(host.Connected && !host.PasswordAccepted, "connect must reset password state");
        Require(host.RemainingSendBytes > 0, "partial connect send must be retained");

        host.SetPasswordAccepted(true);
        var request = new UpdateTransportRequest
{
    RequestId = 42,
    FileName = "maps\\a.map",
    DataType = UpdateEngineProtocol.UpdateDataType.FileMap,
    IsMapData = true
        };
        scheduler.Enqueue(request);
        socket.MaxSend = int.MaxValue;
        host.Tick(1_100);
        Require(host.RequestedCount == 1, "accepted connection should dispatch queued request");
        Require(socket.Sent.Any(p => p.Length >= UpdateEngineProtocol.ClientHeaderSize), "request frame must be sent");

        var response = new UpdateEngineProtocol.ServerFrame(
    new UpdateEngineProtocol.ServerHeader(UpdateEngineProtocol.UpdateSocketFlag, 42,
        UpdateEngineProtocol.WmData, 0, 0, 3),
            new byte[] { 1, 2, 3 });
        var completion = host.HandleServerFrame(response, 1_200);
        Require(completion is not null, "data response must complete request");
        var completed = completion!.Value;
        Require(completed.RequestId == 42, "completion request id");
        Require(completed.DataType == UpdateEngineProtocol.UpdateDataType.FileMap, "completion preserves request type");
        Require(completed.Payload.SequenceEqual(new byte[] { 1, 2, 3 }), "completion preserves payload");

        var retry = new UpdateTransportRequest
{
    RequestId = 43,
    FileName = "x.pak",
    DataType = UpdateEngineProtocol.UpdateDataType.ImagePak
        };
        scheduler.Enqueue(retry);
        host.Tick(2_000);
        Require(host.RequestedCount == 1, "image request should dispatch");
        host.OnDisconnected();
        Require(host.RequestedCount == 0 && scheduler.QueuedCount == 1, "disconnect must requeue in-flight request");
        socket.IsConnected = false;
        Require(host.Tick(2_001).Count == 0, "disconnected host must not poll transport");

        Console.WriteLine("Update transport host composition checks passed");
    }
}
