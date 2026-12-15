using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var grid = new RecordingGrid();
grid.Set(20, 20, 0x85, 0x12); // anchor ID 5
grid.Set(10, 10, 0x05, 0x21); // same low ID, despite not being marked as a door
grid.Set(31, 30, 0x85, 0x81);
grid.Set(30, 30, 0x05, 0x82);
grid.Set(32, 30, 0x86, 0x22); // different low ID

Check(!MapDoorMutationPolicy.OpenDoor(grid, isEiMap: false, 100, 100, 120, 120),
    "legacy open preserves Delphi false result");
Check(grid.Offset(10, 10) == 0xA1 && grid.Offset(20, 20) == 0x92,
    "legacy open ORs bit 7 over inclusive 21 by 21 window");
Check(grid.Offset(31, 30) == 0x81, "legacy open excludes coordinates above anchor plus ten");
Check(grid.Offset(32, 30) == 0x22, "different low seven-bit door id is unchanged");
Check(!grid.Reads.Contains((0, 10)) && !grid.Reads.Contains((10, 0)),
    "legacy open skips zero boundary coordinates before reading");

grid.Reads.Clear();
Check(!MapDoorMutationPolicy.CloseDoor(grid, isEiMap: false, 100, 100, 120, 120),
    "legacy close preserves Delphi false result");
Check(grid.Offset(20, 20) == 0x12 && grid.Offset(10, 10) == 0xA1 && grid.Offset(30, 30) == 0x02,
    "legacy close clears bit 7 in its inclusive 19 by 21 window");
Check(grid.Reads.Contains((12, 28)) && !grid.Reads.Contains((10, 28)),
    "legacy close starts at anchor minus eight, unlike legacy open");

var ei = new RecordingGrid();
ei.Set(20, 20, 0x85, 0x12);
ei.Set(12, 12, 0x85, 0x83);
Check(!MapDoorMutationPolicy.OpenDoor(ei, isEiMap: true, 0, 0, 20, 20),
    "EI open preserves Delphi false result");
Check(ei.Offset(12, 12) == 0x80 && ei.Offset(20, 20) == 0,
    "EI open assigns offset AND 0x80 (it does not set an open bit)");
Check(ei.Reads.Contains((12, 12)) && ei.Reads.Contains((30, 30)) && !ei.Reads.Contains((11, 20)),
    "EI window is anchor minus eight through plus ten");

ei.Set(20, 20, 0x85, 0x12);
ei.Set(12, 12, 0x85, 0x83);
MapDoorMutationPolicy.CloseDoor(ei, isEiMap: true, 0, 0, 20, 20);
Check(ei.Offset(12, 12) == 0x03 && ei.Offset(20, 20) == 0x12,
    "EI close clears open bit and preserves other low offset bits");

var unmarked = new RecordingGrid();
unmarked.Set(5, 5, 0x04, 0xFF);
Check(!MapDoorMutationPolicy.OpenDoor(unmarked, isEiMap: false, 0, 0, 5, 5),
    "unmarked anchor does not mutate");
Check(unmarked.Reads.SequenceEqual(new[] { (5, 5) }), "unmarked anchor exits before scanning neighbors");

var invalid = new RecordingGrid();
Check(!MapDoorMutationPolicy.OpenDoor(invalid, false, 0, 0, 313, 1),
    "outside segment returns false without grid access");
Check(invalid.Reads.Count == 0, "outside segment makes no grid reads");

Console.WriteLine("MapDoorMutationPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingGrid : IMapDoorGrid
{
    private readonly Dictionary<(int X, int Y), MapDoorCell> _cells = new();
    public List<(int X, int Y)> Reads { get; } = new();

    public MapDoorCell ReadDoorCell(int cellX, int cellY)
    {
        Reads.Add((cellX, cellY));
        if (cellX is < 0 or > 312 || cellY is < 0 or > 312)
            throw new IndexOutOfRangeException($"Cell {cellX},{cellY} is outside Delphi's 313x313 array.");
        return _cells.TryGetValue((cellX, cellY), out MapDoorCell cell) ? cell : default;
    }

    public void WriteDoorOffset(int cellX, int cellY, byte value)
    {
        MapDoorCell cell = ReadDoorCell(cellX, cellY);
        _cells[(cellX, cellY)] = cell with { DoorOffset = value };
    }

    public void Set(int x, int y, byte index, byte offset) => _cells[(x, y)] = new(index, offset);
    public byte Offset(int x, int y) => _cells.TryGetValue((x, y), out MapDoorCell cell) ? cell.DoorOffset : (byte)0;
}
