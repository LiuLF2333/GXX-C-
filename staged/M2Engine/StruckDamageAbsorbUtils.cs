using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed port of M2Engine/StruckDamageAbsorbUtils.pas. The source is a sorted,
/// unsynchronized TList of heap-allocated records; this class keeps sorted insertion,
/// case-insensitive lookup, in-place rule updates, and the wildcard fallback.
/// </summary>
public sealed class TMonterStruckDamageAbsorb
{
    public string MonsterName { get; set; }
    public byte AbsorbDamageRate { get; set; }
    public byte AbsorbDamageValue { get; set; }
    public uint StartTime { get; set; }
    public uint EffectiveTime { get; set; }

    public TMonterStruckDamageAbsorb(string monsterName, byte absorbDamageRate,
        byte absorbDamageValue, uint startTime, uint effectiveTime)
    {
        MonsterName = monsterName;
        AbsorbDamageRate = absorbDamageRate;
        AbsorbDamageValue = absorbDamageValue;
        StartTime = startTime;
        EffectiveTime = effectiveTime;
    }
}

/// <summary>
/// Damage-absorption policy list used by monster damage handlers. Tick and random
/// services are injected so the host can match timeGetTime and Delphi Random(100).
/// </summary>
public sealed class TStruckDamageAbsorbMgr : IDisposable
{
    private readonly List<TMonterStruckDamageAbsorb> _items = new();
    private readonly Func<uint> _getTickCount;
    private readonly Func<int, int> _random;
    private readonly StringComparer _nameComparer;
    private bool _disposed;

    /// <param name="getTickCount">A wrapping 32-bit millisecond tick source.</param>
    /// <param name="randomExclusive">Must return a value in [0, exclusiveUpperBound), as Delphi Random does.</param>
    /// <param name="nameComparer">
    /// Comparison for Delphi AnsiCompareText. The default uses the current Windows/.NET
    /// culture's case-insensitive comparison; inject a legacy ANSI comparer if the target
    /// server's code page/locale requires a different collation.
    /// </param>
    public TStruckDamageAbsorbMgr(Func<uint>? getTickCount = null,
        Func<int, int>? randomExclusive = null, StringComparer? nameComparer = null)
    {
        _getTickCount = getTickCount ?? (Func<uint>)(() => unchecked((uint)System.Environment.TickCount));
        _random = randomExclusive ?? RandomExclusive;
        _nameComparer = nameComparer ?? StringComparer.CurrentCultureIgnoreCase;
    }

    public int Count => _items.Count;

    /// <summary>Returns null for an invalid index, matching the Delphi indexed property.</summary>
    public TMonterStruckDamageAbsorb? this[int index] =>
        (uint)index < (uint)_items.Count ? _items[index] : null;

    /// <summary>
    /// Adds or replaces a rule. A zero rate or amount removes an existing rule and
    /// returns null; when neither exists, it is a no-op. Values above 100 are capped.
    /// EffectiveTime is seconds; zero means no automatic expiration.
    /// </summary>
    public TMonterStruckDamageAbsorb? Add(string monsterName, byte absorbDamageRate,
        byte absorbDamageValue, uint effectiveTime)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(monsterName);

        absorbDamageRate = (byte)Math.Min((int)absorbDamageRate, 100);
        absorbDamageValue = (byte)Math.Min((int)absorbDamageValue, 100);

        bool found = Search(monsterName, out int index);
        if ((absorbDamageRate == 0) || (absorbDamageValue == 0))
        {
            if (!found) return null;
            _items.RemoveAt(index);
            return null;
        }

        TMonterStruckDamageAbsorb item;
        if (found)
        {
            item = _items[index];
        }
        else
        {
            item = new TMonterStruckDamageAbsorb(monsterName, 0, 0, 0, 0);
            _items.Insert(index, item);
        }

        item.MonsterName = monsterName;
        item.AbsorbDamageRate = absorbDamageRate;
        item.AbsorbDamageValue = absorbDamageValue;
        item.EffectiveTime = effectiveTime;
        item.StartTime = _getTickCount();
        return item;
    }

    /// <summary>
    /// Applies an exact monster rule, otherwise the '*' rule. A successful probability
    /// roll subtracts Round(damage * percentage / 100), using Delphi's nearest-even
    /// Round behavior, then clamps negative results to zero.
    /// </summary>
    public int GetStruckDamage(string monsterName, int damage)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(monsterName);

        TMonterStruckDamageAbsorb? item = null;
        if (Search(monsterName, out int index)) item = _items[index];
        else if (Search("*", out index)) item = _items[index];

        if (item is null || _random(100) >= item.AbsorbDamageRate)
            return damage;

        double reduction = Math.Round(damage / 100.0 * item.AbsorbDamageValue,
            MidpointRounding.ToEven);
        int result = unchecked(damage - (int)reduction);
        return result < 0 ? 0 : result;
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _items.Clear();
    }

    /// <summary>Removes all rules whose elapsed tick age reaches their duration.</summary>
    public void Run()
    {
        ThrowIfDisposed();
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            TMonterStruckDamageAbsorb item = _items[i];
            if (item.EffectiveTime == 0) continue;

            // Preserve M2Share.tick_diff's exact wrap formula (it omits the usual +1).
            uint elapsed = TickDiff(item.StartTime, _getTickCount());
            uint durationMilliseconds = unchecked(item.EffectiveTime * 1000u);
            if (elapsed >= durationMilliseconds) _items.RemoveAt(i);
        }
    }

    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);

    /// <summary>Binary-searches the sorted list and returns the insertion point on misses.</summary>
    private bool Search(string monsterName, out int index)
    {
        int low = 0;
        int high = _items.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            int comparison = _nameComparer.Compare(_items[middle].MonsterName, monsterName);
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0) low = middle;
            }
        }

        index = low;
        // Delphi's loop ends with L at the first equal entry; retain that when duplicates
        // are introduced by direct mutation through the indexed record reference.
        return low < _items.Count && _nameComparer.Equals(_items[low].MonsterName, monsterName);
    }

    private static int RandomExclusive(int upperBound) =>
        upperBound <= 0 ? 0 : Random.Shared.Next(upperBound);

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _items.Clear();
        _disposed = true;
    }
}
