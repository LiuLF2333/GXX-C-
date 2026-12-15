using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common.PathFind;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string common = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PathFind.pas"));
string client = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Client-HGE.PathFind.pas"));
string engine = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Engine.PathFind.pas"));
string candidate = File.ReadAllText(Path.Combine(FindGameRoot(AppContext.BaseDirectory),
    "CSharpPort", "staged", "Common", "PathFind.cs"));

foreach (string declaration in new[]
{
    "TTerrainTypes = (ttNormal, ttSand, ttForest, ttRoad, ttObstacle, ttPath)",
    "CellColor: TColor", "CellLabel: string[16]", "MoveCost: Integer",
    "TPathMapCell = record", "Distance: Integer", "Direction: Integer",
    "TMapHeader = packed record", "Width: Word", "Height: Word",
    "Title: array[1..16] of char", "UpdateDate: TDateTime",
    "Reserved: array[0..23] of char", "TMapBlock = record",
    "BkImg: Word", "unused: Byte", "TCellParams = record",
    "TerrainType: TTerrainTypes", "OnPath: Boolean",
    "TGetCostFunc = function(X, Y, Direction: Integer; PathWidth: Integer = 0): Integer",
    "function FindPath(MapWidthin, MapHeightin: Integer; StartX, StartY, StopX, StopY: Integer",
    "procedure MakePathMap(MapWidthin, MapHeightin: Integer; StartX, StartY: Integer",
    "function FindPath(StartX, StartY, StopX, StopY: Integer): TPath; overload",
    "function FindPath(StopX, StopY: Integer): TPath; overload",
    "procedure SetStartPos(StartX, StartY: Integer)",
    "I.Cost := I.Cost - OldWave.MinCost", "if ((Direction and 1) = 1) and (Result > 0) then"
})
    Check(common.Contains(declaration, StringComparison.Ordinal), "Common Pascal declaration/algorithm: " + declaration);

Check(client.Contains("PathSpace:Integer", StringComparison.Ordinal) &&
      client.Contains("PlayScene.NewCanWalkEx_2", StringComparison.Ordinal),
    "Client-HGE path API and monster-aware collision policy are distinct");
Check(engine.Contains("FindPath1(Envir:", StringComparison.Ordinal) &&
      engine.Contains("boFlag: Boolean; MinRange: Boolean", StringComparison.Ordinal),
    "M2Engine path API and bounded range policy are distinct");
Check(common.Contains("uses ClMain;", StringComparison.Ordinal) &&
      common.Contains("// PathWidth: Integer;", StringComparison.Ordinal) &&
      common.Contains("if PlayScene.CanWalkEx(X, Y)", StringComparison.Ordinal),
    "Common's game-coupled adapter and commented-out PathWidth declaration are explicit source constraints");
Check(!candidate.Contains("FindPath1(", StringComparison.Ordinal) &&
      candidate.Contains("TGetCostFunc(int x, int y, int direction, int pathWidth = 0)", StringComparison.Ordinal),
    "Common port keeps its callback API instead of copying the server/client API");
Check(candidate.Contains("Func<int, int, bool> canWalk", StringComparison.Ordinal),
    "Common legend adapter makes the original ClMain walkability dependency explicit at construction");

Check(Enum.GetUnderlyingType(typeof(TTerrainTypes)) == typeof(byte), "terrain enum uses Delphi byte ordinal storage");
Check(Enum.GetValues<TTerrainTypes>().SequenceEqual(new[]
{
    TTerrainTypes.ttNormal, TTerrainTypes.ttSand, TTerrainTypes.ttForest,
    TTerrainTypes.ttRoad, TTerrainTypes.ttObstacle, TTerrainTypes.ttPath
}), "terrain enum ordinal order");
Check(Marshal.SizeOf<TShortString16>() == 17, "Delphi string[16] field size");
Check(Marshal.SizeOf<TTerrainParam>() == 28 &&
      Marshal.OffsetOf<TTerrainParam>(nameof(TTerrainParam.CellColor)).ToInt32() == 0 &&
      Marshal.OffsetOf<TTerrainParam>(nameof(TTerrainParam.CellLabel)).ToInt32() == 4 &&
      Marshal.OffsetOf<TTerrainParam>(nameof(TTerrainParam.MoveCost)).ToInt32() == 24,
    "TColor, short-string, and aligned cost offsets");
Check(Marshal.SizeOf<TPathMapCell>() == 8 && Marshal.SizeOf<TCellParams>() == 2 &&
      Marshal.SizeOf<TWaveCell>() == 16, "path map, terrain, and wave record layouts");
Check(Marshal.SizeOf<TMapHeader>() == 52 &&
      Marshal.OffsetOf<TMapHeader>(nameof(TMapHeader.UpdateDate)).ToInt32() == 20 &&
      Marshal.OffsetOf<TMapHeader>(nameof(TMapHeader.Reserved)).ToInt32() == 28,
    "packed 52-byte map header layout");
Check(Marshal.SizeOf<TMapBlock>() == 12 &&
      Marshal.OffsetOf<TMapBlock>(nameof(TMapBlock.flag)).ToInt32() == 6 &&
      Marshal.OffsetOf<TMapBlock>(nameof(TMapBlock.unused)).ToInt32() == 11,
    "map block field layout");

var wave = new TWave();
wave.Add(2, 3, 7, 1);
wave.Add(4, 5, 3, 6);
Check(wave.MinCost == 3 && wave.Start() && wave.Item == new TWaveCell(2, 3, 7, 1) &&
      wave.Next() && wave.Item == new TWaveCell(4, 5, 3, 6) && !wave.Next(),
    "TWave preserves insertion order, minimum cost, and cursor iteration");
wave.Clear();
Check(!wave.Start() && wave.MinCost == int.MaxValue, "TWave clear resets contents and minimum cost");

var expectedTerrain = new (TTerrainTypes Type, int Color, string Label, int Cost)[]
{
    (TTerrainTypes.ttNormal, 0x00FFFFFF, "平地", 4),
    (TTerrainTypes.ttSand, 0x00008080, "沙地", 6),
    (TTerrainTypes.ttForest, 0x00008000, "树林", 10),
    (TTerrainTypes.ttRoad, 0x00C0C0C0, "马路", 2),
    (TTerrainTypes.ttObstacle, 0x00000000, "障碍物", -1),
    (TTerrainTypes.ttPath, 0x000000FF, "路径", 0)
};
foreach (var expected in expectedTerrain)
{
    TTerrainParam actual = TerrainParams.All[expected.Type];
    Check(actual.CellColor == expected.Color && actual.MoveCost == expected.Cost &&
          actual.CellLabel.ToString(Encoding.Default) == expected.Label,
        $"terrain table {expected.Type} color, label, and movement cost");
    string colorName = expected.Type switch
    {
        TTerrainTypes.ttNormal => "clWhite",
        TTerrainTypes.ttSand => "clOlive",
        TTerrainTypes.ttForest => "clGreen",
        TTerrainTypes.ttRoad => "clSilver",
        TTerrainTypes.ttObstacle => "clBlack",
        _ => "clRed"
    };
    string costText = expected.Cost == -1 ? "- 1" : expected.Cost.ToString();
    Check(common.Contains($"CellColor: {colorName}; CellLabel: '{expected.Label}'; MoveCost: {costText}", StringComparison.Ordinal),
        $"Pascal terrain constant {expected.Type}");
}

var generic = new TPathMap();
int callbackCount = 0;
Point[]? direct = generic.FindPath(5, 5, 0, 0, 4, 4, (x, y, direction, pathWidth) =>
{
    callbackCount++;
    Check(x is >= 0 and < 5 && y is >= 0 and < 5, "callback only receives in-map cells");
    Check(pathWidth == 0, "generic pathfinder preserves the callback default clearance");
    return 4;
});
Check(callbackCount > 0 && direct is { Length: 5 } && direct[0] == new Point(0, 0) &&
      direct[^1] == new Point(4, 4), "uniform-cost wave expands and returns both path endpoints");
Point[] route = direct ?? throw new InvalidOperationException("FAILED: uniform-cost path exists");
Check(route.Zip(route.Skip(1)).All(pair =>
      Math.Abs(pair.Second.X - pair.First.X) <= 1 && Math.Abs(pair.Second.Y - pair.First.Y) <= 1),
    "each returned path edge follows the eight-direction neighborhood");
Check(route[^1] == generic.FindPathOnMap(4, 4)![^1], "stored path map can be reconstructed again");

Point[]? weighted = generic.FindPath(5, 3, 0, 1, 4, 1,
    (x, y, direction, pathWidth) => y == 1 && x is > 0 and < 4 ? 100 : 4);
Check(weighted is { Length: > 4 } && !weighted.Contains(new Point(2, 1)),
    "minimum-cost wave preserves the source algorithm's preference for a cheaper detour");

generic.MakePathMap(5, 3, 2, 1, (x, y, direction, pathWidth) => x == 2 && y != 1 ? -1 : 4);
Point[]? around = generic.FindPathOnMap(4, 1);
Check(around is { Length: 3 } && around[0] == new Point(2, 1) && around[^1] == new Point(4, 1),
    "MakePathMap stores a full flood map and reconstruction chooses the direct shortest route");
generic.MakePathMap(3, 3, 0, 0, (x, y, direction, pathWidth) => x == 2 || y == 2 ? -1 : 4);
Check(generic.FindPathOnMap(2, 2) is null, "blocked destination has no route");
generic.MakePathMap(3, 3, 0, 0, (x, y, direction, pathWidth) => 4);
Check(generic.FindPathOnMap(-1, 2) is null,
    "out-of-range endpoint does not reconstruct a path");

string mapFile = Path.Combine(Path.GetTempPath(), "common-pathfind-check.map");
try
{
    byte[] mapBytes = CreateMapFile(4, 4);
    File.WriteAllBytes(mapFile, mapBytes);
    var legend = new TLegendMap((x, y) => !(x == 2 && y == 1));
    Check(legend.LoadMap(mapFile) && legend.MapWidth == 4 && legend.MapHeight == 4,
        "Common legend map reads its packed header and dimensions");
    Check(legend.MapData is not null && legend.MapData[2][1].TerrainType == TTerrainTypes.ttObstacle &&
          legend.MapData[1][1].TerrainType == TTerrainTypes.ttNormal,
        "map blocks convert the high background-image bit into normal/obstacle terrain");
    Check(legend.Title == "TestMap25-05-04",
        "map title and Delphi date survive map-header conversion: " + legend.Title);
    Point[]? legendPath = legend.FindPath(0, 0, 3, 3);
    Check(legendPath is { Length: > 0 } && legendPath[0] == new Point(0, 0) &&
          legendPath[^1] == new Point(3, 3) && !legendPath.Contains(new Point(2, 1)),
        "LegendMap applies the injected CanWalkEx policy and keeps the map obstacle impassable");
    legend.SetStartPos(0, 0);
    Check(legend.FindPath(3, 3) is { Length: > 0 }, "LegendMap can reuse a precomputed start map");

    File.WriteAllBytes(mapFile, [0, 0, 0]);
    Check(!legend.LoadMap(mapFile) && legend.MapData is null && legend.MapWidth == 0,
        "truncated map files fail without retaining partial map state");
}
finally
{
    File.Delete(mapFile);
}

Console.WriteLine("Common/PathFind declarations, layouts, constants, wave search, and map loading passed; Release warnings are errors.");

static byte[] CreateMapFile(ushort width, ushort height)
{
    byte[] bytes = new byte[52 + width * height * 12];
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), width);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2, 2), height);
    Encoding.Default.GetBytes("TestMap").CopyTo(bytes, 4);
    long date = BitConverter.DoubleToInt64Bits(new DateTime(2025, 5, 4).ToOADate());
    System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(20, 8), date);
    int obstacle = 52 + (2 * height + 1) * 12;
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(obstacle, 2), 0x8000);
    return bytes;
}

static string FindGameRoot(string start)
{
    for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "PathFind.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}
