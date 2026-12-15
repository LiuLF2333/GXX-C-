namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Door fields for one cell in TMap's rolling segment arrays.</summary>
public readonly record struct MapDoorCell(byte DoorIndex, byte DoorOffset);

/// <summary>Live access to the two Delphi map cell arrays.</summary>
public interface IMapDoorGrid
{
    MapDoorCell ReadDoorCell(int cellX, int cellY);
    void WriteDoorOffset(int cellX, int cellY, byte value);
}

/// <summary>
/// Source-compatible TMap.OpenDoor/CloseDoor mutation loops. Callback indexing is
/// intentionally not clipped: the Delphi loops rely on their original array bounds.
/// Both Delphi functions leave Result=False even after changing matching cells.
/// </summary>
public static class MapDoorMutationPolicy
{
    public static bool OpenDoor(
        IMapDoorGrid grid, bool isEiMap, int blockLeft, int blockTop, int mapX, int mapY) =>
        Mutate(grid, isEiMap, blockLeft, blockTop, mapX, mapY, open: true);

    public static bool CloseDoor(
        IMapDoorGrid grid, bool isEiMap, int blockLeft, int blockTop, int mapX, int mapY) =>
        Mutate(grid, isEiMap, blockLeft, blockTop, mapX, mapY, open: false);

    private static bool Mutate(
        IMapDoorGrid grid, bool isEiMap, int blockLeft, int blockTop,
        int mapX, int mapY, bool open)
    {
        ArgumentNullException.ThrowIfNull(grid);
        int x = unchecked(mapX - blockLeft);
        int y = unchecked(mapY - blockTop);
        if (x < 0 || y < 0 || x > 312 || y > 312) return false;

        MapDoorCell anchor = grid.ReadDoorCell(x, y);
        if ((anchor.DoorIndex & 0x80) == 0) return false;
        int doorId = anchor.DoorIndex & 0x7F;

        int minX;
        int minY;
        if (isEiMap)
        {
            minX = x - 8;
            minY = y - 8;
        }
        else if (open)
        {
            minX = x - 10;
            minY = y - 10;
        }
        else
        {
            minX = x - 8;
            minY = y - 8;
        }

        // Delphi uses inclusive upper limits of +10 for both axes. In the legacy
        // OpenDoor branch it checks > 0 before dereferencing; the other three loops
        // access every coordinate and let array-range behavior surface naturally.
        for (int cellX = minX; cellX <= x + 10; cellX++)
        {
            for (int cellY = minY; cellY <= y + 10; cellY++)
            {
                if (!isEiMap && open && (cellX <= 0 || cellY <= 0)) continue;
                MapDoorCell cell = grid.ReadDoorCell(cellX, cellY);
                if ((cell.DoorIndex & 0x7F) != doorId) continue;

                byte offset;
                if (open && isEiMap)
                    offset = (byte)(cell.DoorOffset & 0x80);
                else if (open)
                    offset = (byte)(cell.DoorOffset | 0x80);
                else
                    offset = (byte)(cell.DoorOffset & 0x7F);

                grid.WriteDoorOffset(cellX, cellY, offset);
            }
        }

        return false;
    }
}
