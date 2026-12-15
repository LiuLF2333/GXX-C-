using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

CastleGuardUnit Live(string name, int x, int y, int hp, int maxHp, CastleDoorDisplay door = CastleDoorDisplay.Closed) =>
    new("fallback", -1, -2, 0, 0, true, name, x, y, hp, maxHp, door);
CastleGuardUnit Empty(string name, int x, int y) =>
    new(name, x, y, 99, 100, false, null, 0, 0, 0, 0, CastleDoorDisplay.Closed);

var rows = CastleGuardRowPolicy.Build(
    Live("门", 10, 11, 20, 30, CastleDoorDisplay.Damaged),
    Empty("左墙", 12, 13), Empty("中墙", 14, 15), Live("右墙", 16, 17, 2, 4),
    [Live("弓", 18, 19, 5, 6)], [Empty("卫", 20, 21), Live("卫2", 22, 23, 7, 8)]);

Check(rows.Count == 7, "door, three walls, archers, then guards");
Check(rows[0] == new CastleGuardRow("0", "门", "10:11", "20/30", "损坏"), "live door projection and status");
Check(rows[1] == new CastleGuardRow("1", "左墙", "12:13", "0/0", null), "empty wall uses configured coordinates and zero life");
Check(rows[3] == new CastleGuardRow("3", "右墙", "16:17", "2/4", null), "live wall uses live values");
Check(rows[4].Index == "4" && rows[4].Name == "弓", "archer starts at index four");
Check(rows[5].Index == "4" && rows[6].Index == "5", "guard indexes independently start at four");
Check(rows[6].Coordinate == "22:23" && rows[6].Life == "7/8", "later guard preserves source order");

bool threw = false;
try { CastleGuardRowPolicy.Build(default, default, default, default, null!, []); }
catch (ArgumentNullException ex) { threw = ex.ParamName == "archers"; }
Check(threw, "null archer list is rejected explicitly");
Console.WriteLine("CastleGuardRowPolicy checks passed.");
