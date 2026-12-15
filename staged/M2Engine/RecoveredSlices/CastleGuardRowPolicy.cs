using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Snapshot values used by CastleManage.RefCastleInfo when projecting guards.</summary>
public readonly record struct CastleGuardUnit(
    string Name,
    int X,
    int Y,
    int Hp,
    int MaxHp,
    bool HasLiveObject,
    string? LiveName,
    int LiveX,
    int LiveY,
    int LiveHp,
    int LiveMaxHp,
    CastleDoorDisplay DoorDisplay);

public enum CastleDoorDisplay { Closed, Open, Damaged }

public readonly record struct CastleGuardRow(string Index, string Name, string Coordinate, string Life, string? DoorStatus);

/// <summary>
/// Pure row projection for the CastleManage guard tab. It preserves the Delphi order:
/// door, three walls, archers, then guards. Archer and guard indexes each start at 4,
/// and a door status is shown only when its live object exists.
/// </summary>
public static class CastleGuardRowPolicy
{
    public static IReadOnlyList<CastleGuardRow> Build(
        CastleGuardUnit mainDoor,
        CastleGuardUnit leftWall,
        CastleGuardUnit centerWall,
        CastleGuardUnit rightWall,
        IReadOnlyList<CastleGuardUnit> archers,
        IReadOnlyList<CastleGuardUnit> guards)
    {
        ArgumentNullException.ThrowIfNull(archers);
        ArgumentNullException.ThrowIfNull(guards);
        var rows = new List<CastleGuardRow>(4 + archers.Count + guards.Count)
        {
            Project("0", mainDoor, true),
            Project("1", leftWall, false),
            Project("2", centerWall, false),
            Project("3", rightWall, false)
        };
        for (int i = 0; i < archers.Count; i++)
            rows.Add(Project((i + 4).ToString(CultureInfo.InvariantCulture), archers[i], false));
        for (int i = 0; i < guards.Count; i++)
            rows.Add(Project((i + 4).ToString(CultureInfo.InvariantCulture), guards[i], false));
        return rows;
    }

    private static CastleGuardRow Project(string index, CastleGuardUnit unit, bool isDoor)
    {
        string name = unit.HasLiveObject ? unit.LiveName ?? string.Empty : unit.Name;
        int x = unit.HasLiveObject ? unit.LiveX : unit.X;
        int y = unit.HasLiveObject ? unit.LiveY : unit.Y;
        int hp = unit.HasLiveObject ? unit.LiveHp : 0;
        int maxHp = unit.HasLiveObject ? unit.LiveMaxHp : 0;
        string? door = isDoor && unit.HasLiveObject
            ? unit.DoorDisplay switch
            {
                CastleDoorDisplay.Damaged => "损坏",
                CastleDoorDisplay.Open => "开启",
                _ => "关闭"
            }
            : null;
        return new CastleGuardRow(index, name,
            string.Create(CultureInfo.InvariantCulture, $"{x}:{y}"),
            string.Create(CultureInfo.InvariantCulture, $"{hp}/{maxHp}"), door);
    }
}
