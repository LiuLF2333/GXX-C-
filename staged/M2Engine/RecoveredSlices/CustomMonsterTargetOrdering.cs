namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The live facts read from TBaseObject while TCustomMonster.DoPushed builds
/// and executes its push list. Implementations must expose current coordinates,
/// because direction is recalculated before every individual push.
/// </summary>
public interface ICustomMonsterPushTarget
{
    int X { get; }
    int Y { get; }
    int Level { get; }
    bool StickMode { get; }
    bool Dead { get; }
    bool Ghost { get; }
    void CharPushed(byte direction, int step);
}

/// <summary>
/// Host facts and side effects used by ObjCustomMon.pas DoPushed. Candidate order
/// is the source TargetList order; this method intentionally stops collecting at
/// the first non-pushable or disallowed higher-level target.
/// </summary>
public interface ICustomMonsterPushHost
{
    int X { get; }
    int Y { get; }
    int Level { get; }
    int Range { get; }
    bool PushHigherLevel { get; }
    IReadOnlyList<ICustomMonsterPushTarget?> TargetList { get; }
    ICustomMonsterPushTarget? CurrentTarget { get; }

    byte GetNextDirection(int fromX, int fromY, int toX, int toY);
    uint GetTickCount();
    void SetHitTick(uint tick);
    void SetWalkTick(uint tick);
    void SetWalkDelay(int delay);
}

/// <summary>
/// Deterministic target-ordering and push-list slice from TCustomMonster.QuickSort
/// and DoPushed. Its source comparator orders greater Manhattan distance first.
/// The in-place Hoare partition uses the middle element as pivot and swaps equal
/// elements, so it is intentionally unstable; it does not apply an identity tie-break.
/// </summary>
public static class CustomMonsterTargetOrdering
{
    /// <summary>
    /// Applies source DoPushed collection, ordering, push iteration and post-push
    /// timer reset. Unknown map direction and CharPushed behavior remain host calls.
    /// </summary>
    public static void DoPushed(ICustomMonsterPushHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int range = host.Range;
        if (range == 0) return;

        int originX = host.X;
        int originY = host.Y;
        var pushList = new List<ICustomMonsterPushTarget>();
        IReadOnlyList<ICustomMonsterPushTarget?> candidates = host.TargetList ??
            throw new InvalidOperationException("The source TargetList is required.");

        for (int i = 0; i < candidates.Count; i++)
        {
            ICustomMonsterPushTarget? target = candidates[i];
            if (target is null) continue;

            // Source uses Break here (not Continue): a blocker terminates the
            // accepted prefix, leaving every later candidate out of the push list.
            if (target.StickMode || target.Dead || target.Ghost) break;
            if (host.Level < target.Level && !host.PushHigherLevel) break;
            pushList.Add(target);
        }

        ICustomMonsterPushTarget? currentTarget = host.CurrentTarget;
        if (currentTarget is not null && !currentTarget.StickMode && !currentTarget.Dead && !currentTarget.Ghost &&
            !(host.Level < currentTarget.Level && !host.PushHigherLevel))
        {
            // The source appends m_TargetCret unconditionally when eligible;
            // duplicate references already present in TargetList stay duplicated.
            pushList.Add(currentTarget);
        }

        if (pushList.Count > 0)
            QuickSort(pushList, 0, pushList.Count - 1, originX, originY);

        for (int pass = 1; pass <= range; pass++)
        {
            for (int i = 0; i < pushList.Count; i++)
            {
                ICustomMonsterPushTarget target = pushList[i];
                byte direction = host.GetNextDirection(host.X, host.Y, target.X, target.Y);
                target.CharPushed(direction, 1);
            }
        }

        // Source calls GetTickCount separately for these assignments and performs
        // this cleanup even when Range is negative or the resulting list is empty.
        host.SetHitTick(host.GetTickCount());
        host.SetWalkTick(host.GetTickCount());
        host.SetWalkDelay(0);
    }

    /// <summary>Sorts an existing list using the recovered exact pivot/swap policy.</summary>
    public static void QuickSort(
        List<ICustomMonsterPushTarget> targets,
        int left,
        int right,
        int originX,
        int originY)
    {
        ArgumentNullException.ThrowIfNull(targets);
        if (left < 0 || right >= targets.Count)
            throw new ArgumentOutOfRangeException(nameof(left), "The requested range must fit the target list.");
        if (left >= right) return;

        int i, j;
        do
        {
            i = left;
            j = right;
            ICustomMonsterPushTarget pivot = targets[(left + right) >> 1];
            do
            {
                while (Compare(targets[i], pivot, originX, originY) < 0) i++;
                while (Compare(targets[j], pivot, originX, originY) > 0) j--;
                if (i <= j)
                {
                    (targets[i], targets[j]) = (targets[j], targets[i]);
                    i++;
                    j--;
                }
            }
            while (i <= j);

            if (left < j) QuickSort(targets, left, j, originX, originY);
            left = i;
        }
        while (i < right);
    }

    private static int Compare(
        ICustomMonsterPushTarget first,
        ICustomMonsterPushTarget second,
        int originX,
        int originY)
    {
        // SCompare(Item1, Item2) := Distance(Item2) - Distance(Item1).
        // Keep Delphi LongInt subtraction/addition unchecked, including signed edge cases.
        int firstDistance = ManhattanDistance(first.X, first.Y, originX, originY);
        int secondDistance = ManhattanDistance(second.X, second.Y, originX, originY);
        return unchecked(secondDistance - firstDistance);
    }

    private static int ManhattanDistance(int x, int y, int originX, int originY)
    {
        int dx = DelphiAbs(unchecked(x - originX));
        int dy = DelphiAbs(unchecked(y - originY));
        return unchecked(dx + dy);
    }

    private static int DelphiAbs(int value) => value < 0 ? unchecked(-value) : value;
}
