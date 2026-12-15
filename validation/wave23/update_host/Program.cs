using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

var scheduler = new UpdateRequestScheduler(maxRequested: 1);
var request = new UpdateTransportRequest { RequestId = 42, FileName = "a.pak", DataType = UpdateEngineProtocol.UpdateDataType.ImagePak };
scheduler.Enqueue(request);
Require(scheduler.TryTakeNext(true, 0, out _), "request should dispatch");
Require(scheduler.PollTimeouts(15_000).Count == 1, "image should expire at 15 seconds");
Require(scheduler.TryComplete(42, out var late) && late == request, "late response must remove timeout entry");
Require(!scheduler.TryComplete(42, out _), "completed response must be idempotent");

var file = new UpdateTransportRequest { RequestId = 43, FileName = "a.wav", DataType = UpdateEngineProtocol.UpdateDataType.FileWav };
scheduler.Enqueue(file);
Require(scheduler.TryTakeNext(false, 100, out _), "file should dispatch");
Require(scheduler.PollTimeouts(30_100).Count == 1 && file.TimeoutCount == 1, "file timeout counter should increment");
Require(scheduler.TryTakeNext(false, 30_101, out _), "timed out file should be re-dispatched");
Require(scheduler.PollTimeouts(65_101).Count == 1 && file.TimeoutCount == 2, "file retry threshold should use prior count");

var hostScheduler = new UpdateRequestScheduler(maxRequested: 1);
var hostRequest = new UpdateTransportRequest { RequestId = 44, FileName = "late.pak", DataType = UpdateEngineProtocol.UpdateDataType.ImagePak };
hostScheduler.Enqueue(hostRequest);
var socket = new ProbeSocket();
var host = new UpdateTransportHostComposition(hostScheduler, socket, mapPriority: false);
host.OnConnected(0, "secret");
host.SetPasswordAccepted(true);
Require(host.Tick(1).Count == 0 && socket.SendCount == 2, "first host tick should send one request");
Require(host.Tick(15_001).Count == 1 && socket.SendCount == 2, "newly expired request must wait until next loop before retry dispatch");
var lateFrame = new UpdateEngineProtocol.ServerFrame(
    new UpdateEngineProtocol.ServerHeader(UpdateEngineProtocol.UpdateSocketFlag, hostRequest.RequestId,
        UpdateEngineProtocol.WmData, 0, 0, 0), Array.Empty<byte>());
var completion = host.HandleServerFrame(lateFrame, 15_002);
Require(completion.HasValue && completion.Value.DataType == UpdateEngineProtocol.UpdateDataType.ImagePak,
    "late response must complete request moved to timeout list");
Require(!UpdateReconnectSchedulePolicy.ShouldAttempt(false, false, 0, 20_000), "auto-update disabled must suppress reconnect");
Require(!UpdateReconnectSchedulePolicy.ShouldAttempt(true, true, 0, 20_000), "connected socket must suppress reconnect");
Require(!UpdateReconnectSchedulePolicy.ShouldAttempt(true, false, 1_000, 10_999), "retry interval is measured from last attempt");
Require(UpdateReconnectSchedulePolicy.ShouldAttempt(true, false, 1_000, 11_000), "reconnect must be allowed at ten seconds");
Require(UpdateReconnectSchedulePolicy.ShouldAttempt(true, false, uint.MaxValue - 4_999, 5_000), "reconnect interval must handle DWORD wraparound");
Console.WriteLine("Wave23 update host checks passed");

sealed class ProbeSocket : IUpdateTransportSocket
{
    public bool IsConnected => true;
    public int SendCount { get; private set; }
    public int Send(ReadOnlySpan<byte> data) { SendCount++; return data.Length; }
}
