using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

var queue = new ObjectMessageQueue(() => 100u, Encoding.UTF8);
Check(queue.Send("src", 1, 0, 0, 0, 0, "x"), "send");
Check(queue.SendUpdateDelay("src", 1, 0, 0, 0, 0, "y", 0), "update-delay");
Check(queue.Snapshot().Single().LateDelivery, "SendUpdateDelay keeps late flag at zero delay");
Check(queue.TryDequeue(out var due) && due.Payload.SequenceEqual(new byte[] { (byte)'y' }), "due payload");

var late = new ObjectMessageQueue(() => 100u, Encoding.UTF8);
Check(late.Send("src", 5, 0, 0, 0, 0, "old", 20), "late send");
Check(late.SendUpdateBaseObject("src", 5, 0, 0, 0, 0, "new"), "base update");
Check(late.Snapshot().Single().LateDelivery, "base update preserves late marker");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var payload = new M2AnsiPayloadCodec(Encoding.GetEncoding(1252)).Encode("Aé\0B");
Check(payload.SequenceEqual(new byte[] { 0x41, 0xE9, 0, 0x42 }), "raw AnsiString payload");
Check(ProcessMessageLayout.Size64 == 64 && ProcessMessageLayout.Offset64(nameof(TProcessMessageLayout64.sMsg)) == 56, "x64 layout");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "M2Engine", "ObjBase.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
var source = File.ReadAllText(Path.Combine(root!.FullName, "M2Engine", "ObjBase.pas"));
Check(source.Contains("SendUpdateBaseObject", StringComparison.Ordinal), "Delphi update anchor");
Check(source.Contains("SendDelayMsg(BaseObject, wIdent", StringComparison.Ordinal), "Delphi delayed anchor");
Console.WriteLine("Wave23 M2 protocol checks passed");
