using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

uint tick = 1000;
var queue = new ObjectMessageQueue(() => tick, System.Text.Encoding.UTF8);
Check(queue.Send("source", 10, 1, 2, 3, 4, "中文"), "initial send");
Check(queue.Count == 1 && queue.Snapshot()[0].PayloadLength == System.Text.Encoding.UTF8.GetByteCount("中文"), "payload encoding");
Check(queue.SendUpdateDelay("source", 10, 1, 2, 3, 4, "new", 500), "update delay");
Check(queue.Count == 1 && queue.Snapshot()[0].Param1 == 2, "update replacement");
tick += 500;
Check(queue.TryDequeue(out var message), "due dequeue");
Check(message.Ident == 10 && message.LateDelivery, "message fields");

// The Delphi queue keeps the insertion order and uses a direct unsigned
// comparison (now < delivery) when deciding whether a delayed message is due.
// A wrapped delivery tick is therefore immediately eligible, matching
// TBaseObject.GetMessage rather than a wrap-aware helper.
uint wrapTick = uint.MaxValue - 2;
var wrapQueue = new ObjectMessageQueue(() => wrapTick, System.Text.Encoding.UTF8);
Check(wrapQueue.Send("wrap", 40, 0, 0, 0, 0, null, 5), "wrapped send");
wrapTick = 1;
Check(!wrapQueue.TryDequeue(out _), "wrapped direct comparison holds before delivery");
wrapTick = 2;
Check(wrapQueue.TryDequeue(out var wrapped), "wrapped direct comparison delivery");
Check(wrapped.Ident == 40, "wrapped message identity");

queue.Send("a", 20, 0, 1, 0, 0, null, 100);
queue.Send("b", 20, 0, 2, 0, 0, null, 100);
Check(queue.SendUpdateBaseObject("a", 20, 0, 1, 0, 0, "x"), "base replacement");
Check(queue.Count == 2, "base replacement preserves other target");
queue.IsOffline = true;
Check(!queue.Send("a", 30, 0, 0, 0, 0), "offline suppresses normal messages");
queue.ForceSendWhenOffline = id => id == 30;
Check(queue.Send("a", 30, 0, 0, 0, 0), "forced offline message");
queue.IsGhost = true;
Check(!queue.Send("a", 31, 0, 0, 0, 0), "ghost suppresses message");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "M2Engine", "ObjBase.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
string pascal = File.ReadAllText(Path.Combine(root!.FullName, "M2Engine", "ObjBase.pas"));
Check(pascal.Contains("procedure TBaseObject.SendMsg", StringComparison.Ordinal), "Pascal SendMsg anchor");
Check(pascal.Contains("procedure TBaseObject.SendUpdateMsg", StringComparison.Ordinal), "Pascal update anchor");
Console.WriteLine("Object message queue checks passed");
