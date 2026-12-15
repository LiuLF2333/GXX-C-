using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "UnitPath.pas"));
foreach (string declaration in new[]
{
    "TTerrainTypes = (ttNormal, ttSand, ttForest, ttRoad, ttObstacle, ttPath)",
    "CellLabel: string[16]",
    "MoveCost: Integer",
    "TPath = array of TPoint",
    "TPathMapCell = record",
    "Distance: Integer",
    "Direction: Integer",
    "TCellParams = record",
    "TerrainType: TTerrainTypes",
    "OnPath: Boolean",
    "var Result: Integer) of object"
})
    Check(pascal.Contains(declaration, StringComparison.Ordinal), "Pascal declaration: " + declaration);

Check(Enum.GetUnderlyingType(typeof(TTerrainTypes)) == typeof(byte), "terrain enum byte width");
Check(Enum.GetValues<TTerrainTypes>().SequenceEqual(new[]
{
    TTerrainTypes.ttNormal, TTerrainTypes.ttSand, TTerrainTypes.ttForest,
    TTerrainTypes.ttRoad, TTerrainTypes.ttObstacle, TTerrainTypes.ttPath
}), "terrain enum order and ordinal values");
Check(Marshal.SizeOf<TShortString16>() == 17, "ShortString(16) storage size");
Check(Marshal.SizeOf<TTerrainParam>() == 24, "terrain record size with Delphi field alignment");
Check(Marshal.OffsetOf<TTerrainParam>(nameof(TTerrainParam.MoveCost)).ToInt32() == 20,
    "terrain MoveCost field offset");
Check(Marshal.SizeOf<TPathMapCell>() == 8, "path-map cell has two 32-bit integers");
Check(Marshal.SizeOf<TCellParams>() == 2, "terrain enum and Boolean occupy two bytes");

Encoding ansi = Encoding.Latin1;
TShortString16 empty = TShortString16.FromString(string.Empty, ansi);
Check(empty.Length == 0 && empty.ToString(ansi) == string.Empty, "empty Delphi short string");
TShortString16 label = TShortString16.FromString("Forest road", ansi);
Check(label.Length == 11 && label.ToString(ansi) == "Forest road", "short-string round trip");
TShortString16 full = TShortString16.FromString("0123456789abcdef", ansi);
Check(full.Length == 16 && full.ToString(ansi) == "0123456789abcdef", "short-string exact capacity");
TShortString16 truncated = TShortString16.FromString("0123456789abcdefghi", ansi);
Check(truncated.Length == 16 && truncated.ToString(ansi) == "0123456789abcdef", "short-string truncates to sixteen bytes");
Check(label.ToByteArray().SequenceEqual(ansi.GetBytes("Forest road")), "short-string exposes only active bytes");

var terrain = new TTerrainParam { CellLabel = label, MoveCost = 27 };
Check(terrain.CellLabel.ToString(ansi) == "Forest road" && terrain.MoveCost == 27,
    "terrain record fields round trip");

var path = new TPath(2);
path[0] = new Point(3, 4);
path[1] = new Point(7, 8);
path.Length = 3;
Check(path.Length == 3 && path[2] == default, "dynamic-array growth initializes a default point");
path.Length = 1;
Check(path.Length == 1 && path[0] == new Point(3, 4), "dynamic-array shrink retains prefix");
path.Length = 0;
Check(path.Length == 0, "dynamic-array can be empty");

var map = new TPathMapArray(2);
map[0] = new TPathMapCell[2];
map[1] = new TPathMapCell[1];
map[0][1] = new TPathMapCell { Distance = 9, Direction = 3 };
Check(map.Length == 2 && map[0].Length == 2 && map[1].Length == 1 &&
      map[0][1].Distance == 9 && map[0][1].Direction == 3, "jagged path-map dimensions and indexing");

var cells = new TMapData(1);
cells[0] = new TCellParams[2];
cells[0][1] = new TCellParams { TerrainType = TTerrainTypes.ttObstacle, OnPath = true };
Check(cells[0][1].TerrainType == TTerrainTypes.ttObstacle && cells[0][1].OnPath,
    "map cell terrain and path marker");

var callback = new CallbackProbe();
int cost = 12;
TGetCostFunc handler = callback.Update;
handler(new object(), 2, 5, 7, ref cost);
Check(cost == 26 && callback.Coordinates == (2, 5, 7), "instance callback updates var Result");

Console.WriteLine("UnitPath declarations and layout checks passed");

sealed class CallbackProbe
{
    public (int X, int Y, int Direction) Coordinates { get; private set; }
    public void Update(object sender, int x, int y, int direction, ref int result)
    {
        Coordinates = (x, y, direction);
        result += x + y + direction;
    }
}
