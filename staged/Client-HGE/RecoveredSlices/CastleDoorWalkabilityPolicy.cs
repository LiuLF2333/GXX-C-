namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Door state used by the legacy castle gate walkability map.</summary>
public enum CastleDoorWalkState { Open, Closed, Broken }

public readonly record struct WalkabilityMark(int X, int Y, bool CanWalk);

/// <summary>
/// Extracts TCastleDoor.ApplyDoorState from HerbActor.pas. The caller applies
/// these marks to its map adapter in the returned order; no map state is invented.
/// </summary>
public static class CastleDoorWalkabilityPolicy
{
    public static IReadOnlyList<WalkabilityMark> BuildMarks(int x, int y, CastleDoorWalkState state)
    {
        var result = new List<WalkabilityMark>(state == CastleDoorWalkState.Open ? 15 : 12);
        // The three upper cells are always cleared before the state-dependent pass.
        result.Add(new(x, y - 2, true));
        result.Add(new(x + 1, y - 1, true));
        result.Add(new(x + 1, y - 2, true));

        bool canWalk = state != CastleDoorWalkState.Closed;
        result.Add(new(x, y, canWalk));
        result.Add(new(x, y - 1, canWalk));
        result.Add(new(x, y - 2, canWalk));
        result.Add(new(x + 1, y - 1, canWalk));
        result.Add(new(x + 1, y - 2, canWalk));
        result.Add(new(x - 1, y - 1, canWalk));
        result.Add(new(x - 1, y, canWalk));
        result.Add(new(x - 1, y + 1, canWalk));
        result.Add(new(x - 2, y, canWalk));

        // dsOpen repeats the three upper cells as blocked after the pass.
        if (state == CastleDoorWalkState.Open)
        {
            result.Add(new(x, y - 2, false));
            result.Add(new(x + 1, y - 1, false));
            result.Add(new(x + 1, y - 2, false));
        }
        return result;
    }
}
