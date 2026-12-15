// C# port of GameOfGeeM2/Common/SDK.pas.
//
// ABI note: Delphi PChar is UTF-16 on the repository's Unicode Delphi target, but
// TString/UnicodeString and TObject are Delphi-managed runtime values. The plugin
// records containing those values are not blittable C ABI structs, so raw pointer
// fields are represented by IntPtr and must be adapted by a native Delphi shim.
// TPlugFile and TPlugBuffer are blittable sequential records whose layouts are
// pointer-size dependent; use Marshal.SizeOf on the process architecture in use.

using System.Collections;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.Common;

public static class SdkConstants
{
    public const int MAXPULGCOUNT = 20;
    public const int TESTMODE = 1;
    public const int PRIVATE_CLIENT = 0;
}

[StructLayout(LayoutKind.Sequential)]
public struct TPlugFile
{
    public int Module;
    public int Size;
    public int Crc;
}

/// <summary>Native projection only; Delphi managed strings are represented by host-owned pointers.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TProcArrayInfo
{
    public IntPtr sProcName;
    public IntPtr nProcAddr;
}

/// <summary>Native projection only; object references are valid only inside the matching Delphi runtime.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TObjectArrayInfo
{
    public IntPtr Obj;
    public IntPtr sObjcName;
}

[StructLayout(LayoutKind.Sequential)]
public struct TProcArray
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = SdkConstants.MAXPULGCOUNT)]
    public TProcArrayInfo[] Items;
}

[StructLayout(LayoutKind.Sequential)]
public struct TObjectArray
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = SdkConstants.MAXPULGCOUNT)]
    public TObjectArrayInfo[] Items;
}

[StructLayout(LayoutKind.Sequential)]
public struct TPlugBuffer
{
    public IntPtr AppHandle;
    public uint ServerGetHandle;
    public uint ServerGetCrc;
    public uint PlugGetHandle;
    public uint PlugGetCrc;
}

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TMsgProc(IntPtr msg, int nMsgLen, int nMode);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate IntPtr TFindProc(IntPtr procName, int nNameLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.I1)] // Delphi Boolean is 1 byte, unlike Win32 BOOL.
public delegate bool TSetProc(IntPtr procAddr, IntPtr procName, int nNameLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate IntPtr TFindObj(IntPtr objName, int nNameLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool TStartPlug();
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool TSetStartPlug(TStartPlug startPlug);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate IntPtr TPlugInit(IntPtr appHandle, TMsgProc msgProc, TFindProc findProc,
    TSetProc setProc, TFindObj findObj);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TStartProc();
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool TStartRegister(IntPtr registerInfo);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TGetStrProc(IntPtr registerCode);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.I1)]
public delegate bool TGameDataLog(IntPtr procName, int nNameLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TIPLocal(IntPtr ipAddress, IntPtr local, int localLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TDeCryptString(IntPtr src, IntPtr dest, ref int destLength, IntPtr password, int passwordLength);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate int TGetProcInt();
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
// Delphi's var TMemoryStream parameter is the address of its object-reference variable.
public delegate void TSetPlugBuffer(ref IntPtr memoryStream);

public delegate void TClassProc(object? sender);
public delegate void TStart();
/// <summary>Thread-safe ordering wrapper over a managed list, matching TGList's lock and move helpers.</summary>
public class TGList : IList<object?>, IDisposable
{
    private readonly List<object?> _items = new();
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
    private bool _disposed;

    public int Count { get { _lock.EnterReadLock(); try { return _items.Count; } finally { _lock.ExitReadLock(); } } }
    public bool IsReadOnly => false;
    public object? this[int index]
    {
        get { _lock.EnterReadLock(); try { return _items[index]; } finally { _lock.ExitReadLock(); } }
        set { _lock.EnterWriteLock(); try { _items[index] = value; } finally { _lock.ExitWriteLock(); } }
    }

    public bool TryLock()
    {
        ThrowIfDisposed();
        return _lock.TryEnterWriteLock(0);
    }
    public void Lock() { ThrowIfDisposed(); _lock.EnterWriteLock(); }
    public void UnLock() { if (!_disposed && _lock.IsWriteLockHeld) _lock.ExitWriteLock(); }
    public void Up(object? item) => Move(item, -1);
    public void Down(object? item) => Move(item, +1);
    private void Move(object? item, int delta)
    {
        _lock.EnterWriteLock();
        try
        {
            if (_items.Count <= 1) return;
            int index = _items.FindIndex(candidate => ReferenceEquals(candidate, item));
            int next = index + delta;
            if (index < 0 || next < 0 || next >= _items.Count) return;
            _items.RemoveAt(index);
            _items.Insert(next, item);
        }
        finally { _lock.ExitWriteLock(); }
    }
    public void Add(object? item) { _lock.EnterWriteLock(); try { _items.Add(item); } finally { _lock.ExitWriteLock(); } }
    public void Clear() { _lock.EnterWriteLock(); try { _items.Clear(); } finally { _lock.ExitWriteLock(); } }
    public bool Contains(object? item) { _lock.EnterReadLock(); try { return _items.Contains(item); } finally { _lock.ExitReadLock(); } }
    public void CopyTo(object?[] array, int arrayIndex) { _lock.EnterReadLock(); try { _items.CopyTo(array, arrayIndex); } finally { _lock.ExitReadLock(); } }
    public IEnumerator<object?> GetEnumerator() { _lock.EnterReadLock(); try { return _items.ToArray().AsEnumerable().GetEnumerator(); } finally { _lock.ExitReadLock(); } }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public int IndexOf(object? item) { _lock.EnterReadLock(); try { return _items.IndexOf(item); } finally { _lock.ExitReadLock(); } }
    public void Insert(int index, object? item) { _lock.EnterWriteLock(); try { _items.Insert(index, item); } finally { _lock.ExitWriteLock(); } }
    public bool Remove(object? item) { _lock.EnterWriteLock(); try { return _items.Remove(item); } finally { _lock.ExitWriteLock(); } }
    public void RemoveAt(int index) { _lock.EnterWriteLock(); try { _items.RemoveAt(index); } finally { _lock.ExitWriteLock(); } }
    public void Dispose() { if (_disposed) return; _disposed = true; _lock.Dispose(); }
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
}

/// <summary>Thread-safe TStringList analogue whose Up/Down operations retain the row's string and object.</summary>
public class TGStringList : IDisposable, IEnumerable<TGStringList.Entry>
{
    public sealed record Entry(string Text, object? Value);
    private readonly List<Entry> _items = new();
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
    private bool _disposed;
    public int Count { get { _lock.EnterReadLock(); try { return _items.Count; } finally { _lock.ExitReadLock(); } } }
    public Entry this[int index] { get { _lock.EnterReadLock(); try { return _items[index]; } finally { _lock.ExitReadLock(); } } }
    public bool TryLock() { ThrowIfDisposed(); return _lock.TryEnterWriteLock(0); }
    public void Lock() { ThrowIfDisposed(); _lock.EnterWriteLock(); }
    public void UnLock() { if (!_disposed && _lock.IsWriteLockHeld) _lock.ExitWriteLock(); }
    public void Add(string text, object? value = null) { _lock.EnterWriteLock(); try { _items.Add(new Entry(text, value)); } finally { _lock.ExitWriteLock(); } }
    public int IndexOfObject(object? value) { _lock.EnterReadLock(); try { return _items.FindIndex(x => ReferenceEquals(x.Value, value)); } finally { _lock.ExitReadLock(); } }
    public void Up(object? value) => Move(value, -1);
    public void Down(object? value) => Move(value, 1);
    private void Move(object? value, int delta)
    {
        _lock.EnterWriteLock();
        try
        {
            if (_items.Count <= 1) return;
            int index = _items.FindIndex(x => ReferenceEquals(x.Value, value));
            int next = index + delta;
            if (index < 0 || next < 0 || next >= _items.Count) return;
            Entry entry = _items[index]; _items.RemoveAt(index); _items.Insert(next, entry);
        }
        finally { _lock.ExitWriteLock(); }
    }
    public IEnumerator<Entry> GetEnumerator() { _lock.EnterReadLock(); try { return _items.ToArray().AsEnumerable().GetEnumerator(); } finally { _lock.ExitReadLock(); } }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public void Dispose() { if (_disposed) return; _disposed = true; _lock.Dispose(); }
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
}

/// <summary>TStringList-compatible sorting helpers; invalid or unparsable numeric/date rows compare equal as Delphi did.</summary>
public class TSortStringList : List<string>
{
    public void NumberSort(bool descending) => Sort((a, b) => CompareNumber(a, b, descending));
    public void DateTimeSort(bool descending) => Sort((a, b) => CompareDate(a, b, descending));
    public void StringSort(bool descending) => Sort((a, b) => descending ? -string.Compare(a, b, StringComparison.CurrentCulture) : string.Compare(a, b, StringComparison.CurrentCulture));
    private static int CompareNumber(string a, string b, bool descending)
    {
        if (!TryStrToInt(a, out int ai) || !TryStrToInt(b, out int bi)) return 0;
        int cmp = ai.CompareTo(bi); return descending ? -cmp : cmp;
    }
    private static bool TryStrToInt(string text, out int value)
    {
        text = text.Trim();
        bool negative = text.Length > 0 && text[0] == '-';
        bool positive = text.Length > 0 && text[0] == '+';
        string unsigned = negative || positive ? text[1..] : text;
        if (unsigned.StartsWith("$", StringComparison.Ordinal))
        {
            if (!long.TryParse(unsigned[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long parsed)) { value = 0; return false; }
            if (negative) parsed = -parsed;
            if (parsed < int.MinValue || parsed > int.MaxValue) { value = 0; return false; }
            value = (int)parsed; return true;
        }
        if (unsigned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!long.TryParse(unsigned[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long parsed)) { value = 0; return false; }
            if (negative) parsed = -parsed;
            if (parsed < int.MinValue || parsed > int.MaxValue) { value = 0; return false; }
            value = (int)parsed; return true;
        }
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);
    }
    private static int CompareDate(string a, string b, bool descending)
    {
        if (!DateTime.TryParse(a, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime ad) ||
            !DateTime.TryParse(b, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime bd)) return 0;
        int cmp = ad.CompareTo(bd); return descending ? -cmp : cmp;
    }
}

// Delphi's TDuplicates ordinal order is dupIgnore=0, dupAccept=1, dupError=2.
public enum TDuplicates { Ignore = 0, Accept = 1, Error = 2 }
public delegate int TValueListSortCompare(TValueList list, int index1, int index2);

/// <summary>
/// Managed port of the public TValueList contract. This keeps names separate from values,
/// optional case-insensitive sorted lookup, duplicate policy, object association, and update events.
/// Internally uses managed storage instead of Delphi's manually reallocated record array.
/// </summary>
public class TValueList : IDisposable
{
    public sealed class TValueListEntry
    {
        public string Name { get; internal set; }
        public string Value { get; internal set; }
        public object? Object { get; internal set; }
        internal TValueListEntry(string name, string value, object? obj) { Name = name; Value = value; Object = obj; }
    }

    private readonly List<TValueListEntry> _items = new();
    private int _updateCount;
    private bool _disposed;
    private bool _sorted;
    private bool _caseSensitive;
    public bool CaseSensitive { get => _caseSensitive; set { if (_caseSensitive == value) return; _caseSensitive = value; if (Sorted) Sort(); } }
    public bool Sorted { get => _sorted; set { if (_sorted == value) return; if (value) Sort(); _sorted = value; } }
    // Delphi FDuplicates is zero-initialized; dupIgnore has ordinal zero.
    public TDuplicates Duplicates { get; set; } = TDuplicates.Ignore;
    public Action<TValueList>? OnChange { get; set; }
    public Action<TValueList>? OnChanging { get; set; }
    public int Count => _items.Count;
    public int Capacity { get => _items.Capacity; set { if (value < Count) throw new ArgumentOutOfRangeException(nameof(value)); _items.Capacity = value; } }
    public string this[int index] { get => ItemAt(index).Value; set { if (Sorted) throw new InvalidOperationException("Cannot change a sorted list."); Changing(); ItemAt(index).Value = value; Changed(); } }
    public string GetName(int index) => ItemAt(index).Name;
    public void SetName(int index, string name) { if (Sorted) throw new InvalidOperationException("Cannot rename an item in a sorted list."); Changing(); ItemAt(index).Name = name ?? string.Empty; Changed(); }
    public object? GetObject(int index) => ItemAt(index).Object;
    public void PutObject(int index, object? value) { Changing(); ItemAt(index).Object = value; Changed(); }
    public int Add(string name, string value) => AddObject(name, value, null);
    public int AddObject(string name, string value, object? obj)
    {
        name ??= string.Empty; value ??= string.Empty;
        int index;
        if (Sorted)
        {
            // The original source passes S (the display/value text) to Find here,
            // although Find itself compares FName. This historical mismatch is observable.
            bool found = FindName(value, out index);
            if (found && Duplicates == TDuplicates.Ignore) return index;
            if (found && Duplicates == TDuplicates.Error) throw new ArgumentException("Duplicate item.", nameof(name));
        }
        else index = Count;
        InsertItem(index, name, value, obj); return index;
    }
    public void Insert(int index, string name, string value) => InsertObject(index, name, value, null);
    public void InsertObject(int index, string name, string value, object? obj)
    {
        if (Sorted) throw new InvalidOperationException("Cannot insert into a sorted list.");
        if ((uint)index > (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
        InsertItem(index, name ?? string.Empty, value ?? string.Empty, obj);
    }
    protected virtual void InsertItem(int index, string name, string value, object? obj) { Changing(); _items.Insert(index, new TValueListEntry(name, value, obj)); Changed(); }
    public void Clear()
    {
        if (Count == 0) return;
        Changing();
        _items.Clear();
        // Delphi Clear explicitly calls SetCapacity(0), unlike List<T>.Clear.
        _items.Capacity = 0;
        Changed();
    }
    public void Delete(int index) { _ = ItemAt(index); Changing(); _items.RemoveAt(index); Changed(); }
    public void Exchange(int first, int second) { _ = ItemAt(first); _ = ItemAt(second); Changing(); (_items[first], _items[second]) = (_items[second], _items[first]); Changed(); }
    // TValueList deliberately differs from Find when unsorted: inherited TStrings.IndexOf
    // searches the display/value strings. Sorted mode instead delegates to Find(name).
    public int IndexOf(string value)
    {
        if (Sorted) return FindName(value, out int sortedIndex) ? sortedIndex : -1;
        return _items.FindIndex(item => Compare(item.Value, value) == 0);
    }
    public bool Find(string name, out int index) => FindName(name, out index);
    public int GetIndex(string name)
    {
        // Keep the Delphi helper's custom binary search, even when Sorted is false.
        // Its comparer is independent of CaseSensitive: CompareStr for Sorted and
        // CompareText otherwise.
        int result = -1;
        if (Count == 0) return result;
        StringComparison comparison = Sorted ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase;
        if (Count == 1) return string.Compare(name, _items[0].Name, comparison) == 0 ? 0 : -1;
        int low = 0, high = Count - 1;
        int mid = (high - low) / 2 + low;
        while (true)
        {
            if (high - low == 1)
            {
                if (string.Compare(name, _items[high].Name, comparison) == 0) result = high;
                if (string.Compare(name, _items[low].Name, comparison) == 0) result = low;
                break;
            }
            int cmp = string.Compare(name, _items[mid].Name, comparison);
            if (cmp > 0) { low = mid; mid = (high - low) / 2 + low; continue; }
            if (cmp < 0) { high = mid; mid = (high - low) / 2 + low; continue; }
            result = mid;
            break;
        }
        return result;
    }

    // Source TValueList.Sort compares FString; Find/GetIndex compare FName. Preserve that unusual split.
    public void Sort() => CustomSort(static (list, i, j) => list.CompareValues(i, j));
    public void CustomSort(TValueListSortCompare compare)
    {
        ArgumentNullException.ThrowIfNull(compare);
        if (Sorted || Count <= 1) return;
        Changing();
        QuickSort(0, Count - 1, compare);
        Changed();
    }

    private void QuickSort(int left, int right, TValueListSortCompare compare)
    {
        int l = left, r = right;
        int pivot = (left + right) >> 1;
        do
        {
            while (compare(this, l, pivot) < 0) l++;
            while (compare(this, r, pivot) > 0) r--;
            if (l <= r)
            {
                (_items[l], _items[r]) = (_items[r], _items[l]);
                if (pivot == l) pivot = r;
                else if (pivot == r) pivot = l;
                l++;
                r--;
            }
        } while (l <= r);
        if (left < r) QuickSort(left, r, compare);
        if (l < right) QuickSort(l, right, compare);
    }

    public bool AddRecord(string name, int value) => AddRecord(name, string.Empty, value);
    public bool AddRecord(string name, string value) => AddRecord(name, value, 0);
    public bool AddRecord(string name, string value, int integerObject)
    {
        name ??= string.Empty; value ??= string.Empty;
        if (Count == 0) { AddObject(name, value, new IntPtr(integerObject)); return true; }
        object? obj = new IntPtr(integerObject);
        if (Count == 1)
        {
            int cmp = string.Compare(name, _items[0].Name,
                Sorted ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase);
            if (cmp > 0) AddObject(name, value, obj);
            else if (cmp < 0) InsertObject(0, name, value, obj);
            // Source returns true on equality without inserting when exactly one row exists.
            return true;
        }

        int low = 0, high = Count - 1, mid = (high - low) / 2 + low;
        StringComparison addComparison = Sorted ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase;
        while (true)
        {
            if (high - low == 1)
            {
                int cmp = string.Compare(name, _items[high].Name, addComparison);
                if (cmp > 0) { InsertObject(high + 1, name, value, obj); break; }
                cmp = string.Compare(name, _items[low].Name, addComparison);
                if (cmp > 0) { InsertObject(low + 1, name, value, obj); break; }
                if (cmp < 0) { InsertObject(low, name, value, obj); break; }
                return false;
            }
            int middleComparison = string.Compare(name, _items[mid].Name, addComparison);
            if (middleComparison > 0) { low = mid; mid = (high - low) / 2 + low; continue; }
            if (middleComparison < 0) { high = mid; mid = (high - low) / 2 + low; continue; }
            return false;
        }
        return true;
    }

    public void SortString(int min, int max)
    {
        if (Count == 0) return;
        SortStringCore(min, max);
    }

    private void SortStringCore(int min, int max)
    {
        int left = min, right = max;
        string pivot = GetName((min + max) >> 1);
        while (true)
        {
            while (string.Compare(GetName(left), pivot, StringComparison.CurrentCultureIgnoreCase) < 0) left++;
            while (string.Compare(GetName(right), pivot, StringComparison.CurrentCultureIgnoreCase) > 0) right--;
            if (left <= right) { Exchange(left, right); left++; right--; }
            if (left > right) break;
        }
        if (min < right) SortStringCore(min, right);
        if (left < max) SortStringCore(left, max);
    }

    public void BeginUpdate() { _updateCount++; if (_updateCount == 1) OnChanging?.Invoke(this); }
    public void EndUpdate() { if (_updateCount <= 0) throw new InvalidOperationException("Unbalanced EndUpdate."); _updateCount--; if (_updateCount == 0) OnChange?.Invoke(this); }
    protected virtual void Changing() { if (_updateCount == 0) OnChanging?.Invoke(this); }
    protected virtual void Changed() { if (_updateCount == 0) OnChange?.Invoke(this); }
    protected virtual int Compare(string? a, string? b) => string.Compare(a, b,
        CaseSensitive ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase);
    private int CompareValues(int i, int j) => Compare(_items[i].Value, _items[j].Value);
    private bool FindName(string name, out int index)
    {
        name ??= string.Empty;
        bool found = false;
        int low = 0, high = Count - 1;
        while (low <= high)
        {
            int mid = (low + high) >> 1;
            int cmp = Compare(_items[mid].Name, name);
            if (cmp < 0) low = mid + 1;
            else
            {
                high = mid - 1;
                if (cmp == 0)
                {
                    found = true;
                    // Delphi's Find returns a lower-bound insertion index for dupAccept,
                    // but retains each matching midpoint for dupIgnore/dupError.
                    if (Duplicates != TDuplicates.Accept) low = mid;
                }
            }
        }
        index = low;
        return found;
    }
    private TValueListEntry ItemAt(int index) => (uint)index < (uint)Count ? _items[index] : throw new ArgumentOutOfRangeException(nameof(index));
    public void Dispose()
    {
        if (_disposed) return;
        OnChange = null; OnChanging = null;
        _items.Clear(); _items.Capacity = 0;
        _disposed = true;
    }
}

public static class SdkSortFunctions
{
    public static int NumberSort1(IList<string> list, int i, int j) => CompareInt(list[i], list[j], true);
    public static int NumberSort2(IList<string> list, int i, int j) => CompareInt(list[i], list[j], false);
    public static int ObjIntegerSort1(IList<object?> objects, int i, int j) => CompareInt(ObjectInt(objects[i]), ObjectInt(objects[j]), true);
    public static int ObjIntegerSort2(IList<object?> objects, int i, int j) => CompareInt(ObjectInt(objects[i]), ObjectInt(objects[j]), false);
    public static int ObjLongWordSort1(IList<object?> objects, int i, int j) => CompareUInt(ObjectUInt(objects[i]), ObjectUInt(objects[j]), true);
    public static int ObjLongWordSort2(IList<object?> objects, int i, int j) => CompareUInt(ObjectUInt(objects[i]), ObjectUInt(objects[j]), false);
    private static int CompareInt(string a, string b, bool descending) => int.TryParse(a, NumberStyles.Integer, CultureInfo.CurrentCulture, out var x) && int.TryParse(b, NumberStyles.Integer, CultureInfo.CurrentCulture, out var y) ? (descending ? y.CompareTo(x) : x.CompareTo(y)) : 0;
    private static int CompareInt(int a, int b, bool descending) => descending ? b.CompareTo(a) : a.CompareTo(b);
    private static int CompareUInt(uint a, uint b, bool descending) => descending ? b.CompareTo(a) : a.CompareTo(b);
    private static int ObjectInt(object? value) => value switch { IntegerValue i => i.Value, IntPtr p => unchecked((int)p.ToInt64()), null => 0, _ => Convert.ToInt32(value, CultureInfo.InvariantCulture) };
    private static uint ObjectUInt(object? value) => value switch { UnsignedIntegerValue i => i.Value, IntPtr p => unchecked((uint)p.ToInt64()), UIntPtr p => unchecked((uint)p.ToUInt64()), null => 0, _ => Convert.ToUInt32(value, CultureInfo.InvariantCulture) };
    public sealed record IntegerValue(int Value);
    public sealed record UnsignedIntegerValue(uint Value);
}
