using System;
using System.Collections.Generic;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed model of Delphi TMagicACInfo. The first three byte fields are the
/// skill's physical armor-break percentages for humans, monsters, and heroes;
/// the Defence fields are magic-shield defense bypass percentages for the same
/// target classes. These values are consumed by ObjBase's damage calculation.
/// </summary>
public sealed class MagicACInfo
{
    public ushort MagicId { get; set; }
    public bool Enabled { get; set; }
    public byte HumanArmorBreak { get; set; }
    public byte MonsterArmorBreak { get; set; }
    public byte HeroArmorBreak { get; set; }
    public byte HumanMagicShieldBypass { get; set; }
    public byte MonsterMagicShieldBypass { get; set; }
    public byte HeroMagicShieldBypass { get; set; }
    public string MagicName { get; set; } = string.Empty;

    /// <summary>Maps a nil Delphi managed string to its observed empty value.</summary>
    public static string NormalizeDelphiString(string? value) => value ?? string.Empty;

    /// <summary>Defaults match TMagicACList.Add: magic 12 is enabled at 100% break.</summary>
    public static MagicACInfo CreateDefault(ushort magicId, string? magicName)
    {
        string normalizedName = NormalizeDelphiString(magicName);
        return magicId == 12
            ? new MagicACInfo
            {
                MagicId = magicId,
                MagicName = normalizedName,
                Enabled = true,
                HumanArmorBreak = 100,
                MonsterArmorBreak = 100,
                HeroArmorBreak = 100
            }
            : new MagicACInfo { MagicId = magicId, MagicName = normalizedName };
    }
}

public delegate int MagicACCompare(MagicACInfo left, MagicACInfo right);

/// <summary>
/// Thread-safe port of TMagicACList. Entries are mutable objects returned by
/// reference, like Delphi's PMagicACInfo; callers that mutate an entry should
/// synchronize with list operations if they need a consistent multi-field view.
/// </summary>
public sealed class MagicACList : IDisposable
{
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.NoRecursion);
    private readonly List<MagicACInfo> _items = new();
    private int _disposeStarted;
    private bool _isSorted;
    private bool _disposed;

    public int Count
    {
        get
        {
            _lock.EnterReadLock();
            try { ThrowIfDisposed(); return _items.Count; }
            finally { _lock.ExitReadLock(); }
        }
    }

    /// <summary>Exposes the sticky Delphi sort flag for diagnostics.</summary>
    public bool IsSorted
    {
        get
        {
            _lock.EnterReadLock();
            try { ThrowIfDisposed(); return _isSorted; }
            finally { _lock.ExitReadLock(); }
        }
    }

    public MagicACInfo? this[int index]
    {
        get
        {
            _lock.EnterReadLock();
            try
            {
                ThrowIfDisposed();
                return (uint)index < (uint)_items.Count ? _items[index] : null;
            }
            finally { _lock.ExitReadLock(); }
        }
    }

    /// <summary>
    /// Returns the existing entry for a duplicate ID without changing its
    /// original name or settings; otherwise adds the Delphi defaults.
    /// </summary>
    public MagicACInfo Add(ushort magicId, string? magicName)
    {
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            foreach (var item in _items)
                if (item.MagicId == magicId) return item;

            var added = MagicACInfo.CreateDefault(magicId, magicName);
            _items.Add(added);
            // The Delphi implementation does not clear FIsSort here. This is
            // observable: adding after sorting leaves binary lookup enabled on
            // a list whose new tail may violate ordering, so retain the quirk.
            return added;
        }
        finally { _lock.ExitWriteLock(); }
    }

    public void Clear()
    {
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            _items.Clear();
            // Delphi Clear also leaves FIsSort unchanged; subsequent Add/Get
            // therefore keeps its prior (possibly stale) sorted state.
        }
        finally { _lock.ExitWriteLock(); }
    }

    public void Sort() => CustomSort(CompareMagicId);

    /// <summary>
    /// Sorts at most once, matching the source's FIsSort guard. Calling a
    /// different comparer after the first sort has no effect in Delphi either.
    /// </summary>
    public void CustomSort(MagicACCompare compare)
    {
        ArgumentNullException.ThrowIfNull(compare);
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            if (!_isSorted && _items.Count > 1)
            {
                QuickSort(0, _items.Count - 1, compare);
                _isSorted = true;
            }
        }
        finally { _lock.ExitWriteLock(); }
    }

    public MagicACInfo? Get(ushort magicId)
    {
        _lock.EnterReadLock();
        try
        {
            ThrowIfDisposed();
            if (_isSorted)
            {
                int low = 0;
                int high = _items.Count - 1;
                while (low <= high)
                {
                    int mid = low + (high - low) / 2;
                    int comparison = _items[mid].MagicId - magicId;
                    if (comparison < 0)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid - 1;
                        if (comparison == 0) return _items[mid];
                    }
                }
                return null;
            }

            foreach (var item in _items)
                if (item.MagicId == magicId) return item;
            return null;
        }
        finally { _lock.ExitReadLock(); }
    }

    public MagicACInfo[] Snapshot()
    {
        _lock.EnterReadLock();
        try
        {
            ThrowIfDisposed();
            var result = new MagicACInfo[_items.Count];
            for (int i = 0; i < result.Length; i++) result[i] = Copy(_items[i]);
            return result;
        }
        finally { _lock.ExitReadLock(); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeStarted, 1) != 0) return;
        _lock.EnterWriteLock();
        try
        {
            _items.Clear();
            _disposed = true;
        }
        finally
        {
            _lock.ExitWriteLock();
            _lock.Dispose();
        }
    }

    private void QuickSort(int left, int right, MagicACCompare compare)
    {
        int l = left;
        int r = right;
        int i;
        int j;
        do
        {
            i = l;
            j = r;
            int pivotIndex = (l + r) >> 1;
            do
            {
                while (compare(_items[i], _items[pivotIndex]) < 0) i++;
                while (compare(_items[j], _items[pivotIndex]) > 0) j--;
                if (i <= j)
                {
                    (_items[i], _items[j]) = (_items[j], _items[i]);
                    if (pivotIndex == i) pivotIndex = j;
                    else if (pivotIndex == j) pivotIndex = i;
                    i++;
                    j--;
                }
            } while (i <= j);

            if (l < j) QuickSort(l, j, compare);
            l = i;
        } while (i < r);
    }

    private static int CompareMagicId(MagicACInfo left, MagicACInfo right) =>
        unchecked((int)left.MagicId - (int)right.MagicId);

    private static MagicACInfo Copy(MagicACInfo source) => new()
    {
        MagicId = source.MagicId,
        Enabled = source.Enabled,
        HumanArmorBreak = source.HumanArmorBreak,
        MonsterArmorBreak = source.MonsterArmorBreak,
        HeroArmorBreak = source.HeroArmorBreak,
        HumanMagicShieldBypass = source.HumanMagicShieldBypass,
        MonsterMagicShieldBypass = source.MonsterMagicShieldBypass,
        HeroMagicShieldBypass = source.HeroMagicShieldBypass,
        MagicName = source.MagicName
    };

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

/// <summary>
/// Arithmetic used at ObjBase's physical armor-break call sites. The Delphi
/// project sets overflow and range checks off (-$Q-, -$R-): the integer product
/// wraps as signed 32-bit before `/ 100` promotes it to floating point, Round
/// uses ties-to-even, and the final subtraction wraps as signed 32-bit.
/// </summary>
public static class MagicACArithmetic
{
    /// <summary>Delphi's unchecked Integer := Byte-style conversion (modulo 256).</summary>
    public static byte DelphiByte(int value) => unchecked((byte)value);

    /// <summary>
    /// Mirrors `armor - Round(armor * rate / 100)` from ObjBase.pas, including
    /// signed 32-bit intermediate overflow and Delphi's banker's rounding.
    /// </summary>
    public static int ApplyArmorBreak(int armor, byte rate)
    {
        int product = unchecked(armor * rate);
        double scaled = product / 100.0;
        long rounded = checked((long)Math.Round(scaled, MidpointRounding.ToEven));
        return unchecked(armor - (int)rounded);
    }
}
