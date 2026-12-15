using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

Check(Enum.GetUnderlyingType(typeof(TTerrainTypes)) == typeof(byte), "Delphi terrain enum byte width");
Check((byte)TTerrainTypes.ttPath == 5, "terrain enum ordinals");
Check(Marshal.SizeOf<TShortString16>() == 17, "Delphi ShortString(16) size");
Check(Marshal.SizeOf<TTerrainParam>() == 24, "terrain parameter packed/aligned size");
Check(Marshal.OffsetOf<TTerrainParam>(nameof(TTerrainParam.MoveCost)).ToInt32() == 20, "terrain move cost offset");
Check(Marshal.SizeOf<TPathMapCell>() == 8, "path map cell size");
Check(Marshal.SizeOf<TCellParams>() == 2, "cell params enum and Boolean layout");

var encoding = System.Text.Encoding.Latin1;
var label = TShortString16.FromString("Forest road", encoding);
Check(label.Length == 11 && label.ToString(encoding) == "Forest road", "shortstring round-trip");
var truncated = TShortString16.FromString("0123456789abcdefghi", encoding);
Check(truncated.Length == 16 && truncated.ToString(encoding) == "0123456789abcdef", "shortstring capacity");

var terrain = new TTerrainParam { CellLabel = label, MoveCost = 27 };
Check(terrain.CellLabel.ToString(encoding) == "Forest road" && terrain.MoveCost == 27, "terrain fields");
var path = new TPath(2);
path[0] = new Point(3, 4);
path[1] = new Point(7, 8);
path.Length = 3;
Check(path.Length == 3 && path[2] == default, "SetLength grows with zero/default records");
path.Length = 1;
Check(path.Length == 1 && path[0] == new Point(3, 4), "SetLength truncates");

var map = new TPathMapArray(1);
map[0] = new TPathMapCell[2];
map[0][1] = new TPathMapCell { Distance = 9, Direction = 3 };
Check(map[0][1].Distance == 9 && map[0][1].Direction == 3, "jagged path-map indexing");

var callback = new CallbackProbe();
var cost = 12;
TGetCostFunc handler = callback.Update;
handler(new object(), 2, 5, 7, ref cost);
Check(cost == 26 && callback.Coordinates == (2, 5, 7), "object-method var-result callback");

Console.WriteLine("UnitPath type and layout checks passed");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"failed: {name}");
}

sealed class CallbackProbe
{
    public (int X, int Y, int Direction) Coordinates { get; private set; }
    public void Update(object sender, int x, int y, int direction, ref int result)
    {
        Coordinates = (x, y, direction);
        result += x + y + direction;
    }
}
