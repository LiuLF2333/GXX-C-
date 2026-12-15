using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
var caps = new SendUpdateDelayPolicy.Caps(Magic: 250, Run: 180, Turn: 90, Walk: 120, DigUp: 70, Hit: 300);
Check(SendUpdateDelayPolicy.IsLateAction(M2ClientMessageIds.Spell, caps, out var spell) && spell == 250, "spell cap");
Check(SendUpdateDelayPolicy.IsLateAction(M2ClientMessageIds.CustomHit001 + 299, caps, out var custom) && custom == 300, "custom cap");
Check(SendUpdateDelayPolicy.ClampElapsed(500, M2ClientMessageIds.Hit, caps) == 300, "hit clamp");
Check(SendUpdateDelayPolicy.ClampElapsed(50, M2ClientMessageIds.Walk, caps) == 50, "short delay");
Check(SendUpdateDelayPolicy.ClampElapsed(500, 9999, caps) == 0, "unknown cap");
Check(SendUpdateDelayPolicy.ElapsedSince(10, uint.MaxValue) == 11, "tick wrap");

string? source = FindSource();
Check(source is not null, "source root");
string pascal = File.ReadAllText(Path.Combine(source!, "M2Engine", "ObjBase.pas"));
Check(pascal.Contains("procedure TBaseObject.SendUpdateMsgA", StringComparison.Ordinal), "SendUpdateMsgA anchor");
Check(pascal.Contains("dwDeliveryTime := Min(dwDeliveryTime, nMaxDeliveryTime)", StringComparison.Ordinal), "delay clamp anchor");
Console.WriteLine("SendUpdateMsgA delay policy checks passed");

static string? FindSource()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "M2Engine", "ObjBase.pas"))) return dir.FullName;
        dir = dir.Parent;
    }
    return null;
}
