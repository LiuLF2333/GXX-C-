namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>How Delphi's TPathMap.FillPathMap start-cell guard handles a coordinate.</summary>
public enum PathFindStartGuardResult
{
    ContinueToStartArrayAccess,
    ReturnEmptyPathMap
}

/// <summary>
/// Reproduces the legacy start-index checks from PathFind.pas. The source compares
/// local X against the row count and local Y against the first row's column count;
/// it does not reject negative indices here.
/// </summary>
public static class PathFindStartGuardPolicy
{
    public static PathFindStartGuardResult Evaluate(int rowCount, int firstRowColumnCount, int localX, int localY)
    {
        if (localX >= rowCount)
            return PathFindStartGuardResult.ReturnEmptyPathMap;

        if (rowCount > 0 && localY >= firstRowColumnCount)
            return PathFindStartGuardResult.ReturnEmptyPathMap;

        return PathFindStartGuardResult.ContinueToStartArrayAccess;
    }
}
