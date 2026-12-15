using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Models the tick-read and expiry order in TStruckDamageAbsorbMgr.Run.
/// Delphi reads the clock only for timed entries and once per such entry,
/// proceeding from the last list entry to the first.
/// </summary>
public static class Wave8_071_RunTickReadPolicy
{
    public static void Run<T>(
        IList<T> items,
        Func<T, uint> getStartTime,
        Func<T, uint> getEffectiveTime,
        Func<uint> getTickCount,
        Action<T> dispose)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(getStartTime);
        ArgumentNullException.ThrowIfNull(getEffectiveTime);
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(dispose);

        for (int index = items.Count - 1; index >= 0; index--)
        {
            T item = items[index];
            uint effectiveTime = getEffectiveTime(item);
            if (effectiveTime > 0 &&
                TStruckDamageAbsorbMgr.TickDiff(getStartTime(item), getTickCount()) >=
                unchecked(effectiveTime * 1000u))
            {
                dispose(item);
                items.RemoveAt(index);
            }
        }
    }
}
