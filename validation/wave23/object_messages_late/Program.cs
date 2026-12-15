using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); }
uint tick = 100;
var q = new ObjectMessageQueue(() => tick, System.Text.Encoding.UTF8);
Check(q.Send("base", 3017, 0, 1, 0, 0, null, 500), "seed delayed");
Check(q.SendUpdate("base", 3017, 0, 1, 0, 0, "replacement"), "update");
var m = q.Snapshot().Single();
Check(m.LateDelivery, "late flag preserved by SendUpdate");
Check(m.DeliveryTime == tick, "zero-delay replacement keeps current delivery tick");
Check(q.SendUpdateBaseObject("base", 3017, 0, 1, 0, 0, "base replacement"), "base update");
Check(q.Snapshot().Single().LateDelivery, "late flag preserved by SendUpdateBaseObject");
Console.WriteLine("Wave23 object message late semantics passed");
