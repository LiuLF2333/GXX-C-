using GameOfGeeM2.CSharp.M2Engine.MapEnvironment;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Small map/scene boundary for gameplay slices. Static terrain and bounds come from
/// the decoded Delphi map; actor occupancy, event ownership, and target filtering stay
/// with the live M2 host because they depend on mutable object lists and global rules.
/// </summary>
public sealed class MapSceneAdapter
{
    private readonly DecodedMapFile _map;
    private readonly Func<int, int, bool> _hasBlockingActor;
    private readonly Func<object, int, int, bool, object?> _findMovingObject;
    private readonly Func<int, int, object?> _getEvent;

    public MapSceneAdapter(DecodedMapFile map,
        Func<int, int, bool> hasBlockingActor,
        Func<object, int, int, bool, object?> findMovingObject,
        Func<int, int, object?> getEvent)
    {
        _map = map ?? throw new ArgumentNullException(nameof(map));
        _hasBlockingActor = hasBlockingActor ?? throw new ArgumentNullException(nameof(hasBlockingActor));
        _findMovingObject = findMovingObject ?? throw new ArgumentNullException(nameof(findMovingObject));
        _getEvent = getEvent ?? throw new ArgumentNullException(nameof(getEvent));
    }

    public int Width => _map.Width;
    public int Height => _map.Height;

    /// <summary>
    /// Implements Envir.pas CanWalk's static-map portion. Delphi requires chFlag=0;
    /// boFlag=true bypasses actor occupancy. Live occupancy filtering is injected.
    /// </summary>
    public bool CanWalk(int x, int y, bool ignoreActorOccupancy)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height || _map.GetCellFlag(x, y) != 0)
            return false;
        return ignoreActorOccupancy || !_hasBlockingActor(x, y);
    }

    /// <summary>Ports TEnvirnoment.GetNextPosition, including its non-clamping edge behavior.</summary>
    public bool TryGetNextPosition(int sourceX, int sourceY, int direction, int distance,
        out int x, out int y)
    {
        x = sourceX;
        y = sourceY;
        switch (direction)
        {
            case 0: // DR_UP
                if (y > distance - 1) y = unchecked(y - distance);
                break;
            case 4: // DR_DOWN
                if (y < Height - distance) y = unchecked(y + distance);
                break;
            case 6: // DR_LEFT
                if (x > distance - 1) x = unchecked(x - distance);
                break;
            case 2: // DR_RIGHT
                if (x < Width - distance) x = unchecked(x + distance);
                break;
            case 7: // DR_UPLEFT
                if (x > distance - 1 && y > distance - 1)
                {
                    x = unchecked(x - distance);
                    y = unchecked(y - distance);
                }
                break;
            case 1: // DR_UPRIGHT
                if (x > distance - 1 && y < Height - distance)
                {
                    x = unchecked(x + distance);
                    y = unchecked(y - distance);
                }
                break;
            case 5: // DR_DOWNLEFT
                if (x < Width - distance && y > distance - 1)
                {
                    x = unchecked(x - distance);
                    y = unchecked(y + distance);
                }
                break;
            case 3: // DR_DOWNRIGHT
                if (x < Width - distance && y < Height - distance)
                {
                    x = unchecked(x + distance);
                    y = unchecked(y + distance);
                }
                break;
        }
        return x != sourceX || y != sourceY;
    }

    /// <summary>
    /// Delegates GetMovingObjectEx to the live scene. excludeDead preserves its
    /// boFlag meaning; the host owns target eligibility and iteration order.
    /// </summary>
    public object? GetMovingObject(object seeker, int x, int y, bool excludeDead)
    {
        // Envir.GetMovingObjectEx first calls GetMapCellInfo.  An invalid cell
        // therefore returns nil without consulting the object list; preserve
        // that boundary before invoking the host callback.
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            return null;
        return _findMovingObject(seeker, x, y, excludeDead);
    }

    /// <summary>Returns the live map event at a cell, or null when no event host is attached.</summary>
    public object? GetEvent(int x, int y)
    {
        // Delphi's GetEvent also guards the map-cell lookup, so callbacks must
        // not observe coordinates outside the decoded map.
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            return null;
        return _getEvent(x, y);
    }
}
