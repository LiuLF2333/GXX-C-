using GameOfGeeM2.CSharp.ClientHge;

static void Require(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var scheduler = new UpdateRequestScheduler(maxRequested: 1);
var image = new UpdateTransportRequest { RequestId = 1, FileName = "a.pak", DataType = UpdateEngineProtocol.UpdateDataType.ImagePak };
var map = new UpdateTransportRequest { RequestId = 2, FileName = "m.map", DataType = UpdateEngineProtocol.UpdateDataType.FileMap, IsMapData = true };
scheduler.Enqueue(image);
scheduler.Enqueue(map);
Require(scheduler.TryTakeNext(mapPriority: true, now: 10, out var first) && first == map, "map priority must win");
Require(!scheduler.TryTakeNext(mapPriority: true, now: 11, out _), "queue limit must cap in-flight requests");
Require(scheduler.PollTimeouts(30_010).Count == 1, "map request timeout threshold must be 30 seconds");
Require(scheduler.TryTakeNext(mapPriority: true, now: 30_011, out var retry) && retry == map, "timed out map must retry");
Require(scheduler.Complete(map.RequestId), "completion must remove in-flight request");
Require(scheduler.TryTakeNext(mapPriority: false, now: 20, out var imageAgain) && imageAgain == image, "image must remain queued");
scheduler.RequeueOnDisconnect();
Require(scheduler.TryTakeNext(mapPriority: false, now: 21, out var restored) && restored == image, "disconnect must restore in-flight request");

var send = new UpdatePartialSendBuffer();
send.Begin(new byte[] { 1, 2, 3, 4 });
int calls = 0;
Require(!send.TryFlush(1_000, bytes => { calls++; return 2; }, force: true) && send.RemainingBytes == 2, "short send must retain tail");
Require(!send.TryFlush(1_500, _ => 2), "one second retry gate must apply");
Require(send.TryFlush(2_000, _ => 2) && send.RemainingBytes == 0, "remaining bytes must flush");
Require(calls == 1, "retry gate should suppress early send");

Console.WriteLine("Update transport scheduler checks passed");
