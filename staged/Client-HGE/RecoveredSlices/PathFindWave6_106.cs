namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Direction heuristic used by PathFind.WalkToRun.</summary>
public static class PathFindDirectionPolicy
{
    public static byte GetNextDirection(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        int flagX = sourceX < destinationX ? 1 : sourceX == destinationX ? 0 : -1;
        if (Math.Abs(sourceY - destinationY) > 2 && sourceX >= destinationX - 1 && sourceX <= destinationX + 1)
            flagX = 0;
        int flagY = sourceY < destinationY ? 1 : sourceY == destinationY ? 0 : -1;
        if (Math.Abs(sourceX - destinationX) > 2 && sourceY > destinationY - 1 && sourceY <= destinationY + 1)
            flagY = 0;
        return (flagX, flagY) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 4
        };
    }
}
