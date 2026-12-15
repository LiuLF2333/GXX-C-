using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed projections of the three list helpers in Common/MudUtil.pas.
/// Delphi ShortString[30] fields are capped by encoded byte count. Callers may
/// supply the ANSI encoding used by the original Delphi build.
/// </summary>
public sealed class TQuickID
{
    public TQuickID(string account, string characterName, nint index, int selectId, bool isHero,
        Encoding? legacyEncoding = null)
    {
        LegacyEncoding = legacyEncoding ?? Encoding.Latin1;
        Account = FitShortString(account, LegacyEncoding);
        CharacterName = FitShortString(characterName, LegacyEncoding);
        Index = index;
        SelectId = selectId;
        IsHero = isHero;
    }

    private Encoding LegacyEncoding { get; }
    public string Account { get; }
    public string CharacterName { get; }
    public nint Index { get; }
    public int SelectId { get; }
    public bool IsHero { get; }

    private static string FitShortString(string? value, Encoding encoding)
    {
        string text = value ?? string.Empty;
        byte[] bytes = encoding.GetBytes(text);
        if (bytes.Length <= 30) return text;

        // Delphi ShortString truncates its encoded byte payload, not UTF-16 chars.
        // Decode with replacement fallback if a multibyte sequence crosses byte 30.
        return encoding.GetString(bytes, 0, 30);
    }
}

    /// <summary>
    /// Sorted name-to-native-index list. In the source, AddRecord maintains an
    /// ordered list itself and rejects duplicates; GetIndex returns the list
    /// position, not the associated NativeInt object value.
    /// </summary>
public sealed class TQuickList : IDisposable
{
    private readonly object _gate = new();
    private readonly List<Entry> _entries = new();
    private bool _caseSensitive;
    private bool _sorted;
    private bool _disposed;

    private readonly record struct Entry(string Name, nint Index);

    public TQuickList(bool caseSensitive = false, bool sorted = false)
    {
        _caseSensitive = caseSensitive;
        _sorted = sorted;
    }

    public bool CaseSensitive
    {
        get { lock (_gate) return _caseSensitive; }
        set { lock (_gate) { ThrowIfDisposed(); _caseSensitive = value; } }
    }

    public bool Sorted
    {
        get { lock (_gate) return _sorted; }
        set
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                _sorted = value;
                // TStringList.SetSorted(True) sorts the existing strings.
                if (value)
                    _entries.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.Ordinal));
            }
        }
    }

    public int Count { get { lock (_gate) return _entries.Count; } }
    public string this[int index] { get { lock (_gate) return _entries[index].Name; } }
    public nint ObjectAt(int index) { lock (_gate) return _entries[index].Index; }

    public void Lock()
    {
        System.Threading.Monitor.Enter(_gate);
        ThrowIfDisposed();
    }

    public void UnLock() => System.Threading.Monitor.Exit(_gate);

    /// <summary>Inserts in the source's active comparison order; equal keys are rejected.</summary>
    public bool AddRecord(string name, nint index)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_entries.Count == 0)
            {
                _entries.Add(new Entry(name, index));
                return true;
            }

            // The Delphi implementation explicitly calls CompareStr in its
            // Sorted branch and CompareText in the unsorted branch.
            StringComparison comparison = _sorted ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (_entries.Count == 1)
            {
                int onlyOrder = string.Compare(name, _entries[0].Name, comparison);
                if (onlyOrder > 0) _entries.Add(new Entry(name, index));
                else if (onlyOrder < 0) _entries.Insert(0, new Entry(name, index));
                // Preserve the source's one-entry duplicate quirk: it reports
                // success even though the equal name is not inserted.
                return true;
            }
            int low = 0, high = _entries.Count;
            while (low < high)
            {
                int mid = low + ((high - low) >> 1);
                int order = string.Compare(name, _entries[mid].Name, comparison);
                if (order == 0) return false;
                if (order > 0) low = mid + 1;
                else high = mid;
            }
            _entries.Insert(low, new Entry(name, index));
            return true;
        }
    }

    public nint GetIndex(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            ThrowIfDisposed();
            // GetIndex selects CompareStr when Sorted is true and CompareText
            // otherwise. The Pascal method does not consult CaseSensitive.
            int found = FindIndex(name, _sorted ? ExactComparison() : IgnoreCaseComparison());
            return found;
        }
    }

    public int IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            ThrowIfDisposed();
            return FindIndex(name, _sorted ? ExactComparison() : IgnoreCaseComparison());
        }
    }

    /// <summary>Quicksort identical to SortString's case-insensitive source ordering.</summary>
    public void SortString(int minimum, int maximum)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_entries.Count == 0) return;
            if (minimum < 0 || maximum >= _entries.Count || minimum > maximum) return;
            QuickSort(minimum, maximum);
        }
    }

    private void QuickSort(int min, int max)
    {
        int low = min, high = max;
        string pivot = _entries[min + ((max - min) >> 1)].Name;
        while (low <= high)
        {
            while (string.Compare(_entries[low].Name, pivot, StringComparison.OrdinalIgnoreCase) < 0) low++;
            while (string.Compare(_entries[high].Name, pivot, StringComparison.OrdinalIgnoreCase) > 0) high--;
            if (low <= high)
            {
                (_entries[low], _entries[high]) = (_entries[high], _entries[low]);
                low++;
                high--;
            }
        }
        if (min < high) QuickSort(min, high);
        if (low < max) QuickSort(low, max);
    }

    private int FindIndex(string name, StringComparison comparison)
    {
        if (_entries.Count == 0) return -1;
        int low = 0, high = _entries.Count - 1;
        while (low <= high)
        {
            int mid = low + ((high - low) >> 1);
            int order = string.Compare(name, _entries[mid].Name, comparison);
            if (order == 0) return mid;
            if (order < 0) high = mid - 1;
            else low = mid + 1;
        }
        return -1;
    }

    private StringComparison ComparisonForInsertion() =>
        _sorted ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    private StringComparison ExactComparison() =>
        _sorted ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    private StringComparison IgnoreCaseComparison() => StringComparison.OrdinalIgnoreCase;

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _entries.Clear();
        }
    }
}

/// <summary>
/// Account-sorted list of character metadata. Each account owns an insertion-ordered
/// group, matching the TStringList + TList layout used by TQuickIDList.
/// </summary>
public sealed class TQuickIDList : IDisposable
{
    private readonly object _gate = new();
    private readonly List<AccountGroup> _accounts = new();
    private bool _disposed;

    private sealed class AccountGroup(string account)
    {
        public string Account { get; } = account;
        public List<TQuickID> Characters { get; } = new();
    }

    public int Count { get { lock (_gate) return _accounts.Count; } }

    public void AddRecord(string account, string characterName, int index, int selectId, bool isHero,
        Encoding? legacyEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(characterName);
        lock (_gate)
        {
            ThrowIfDisposed();
            int at = FindAccount(account);
            if (at < 0)
            {
                at = ~at;
                // The TStringList account key is a Delphi Unicode string. Only
                // the copy inside packed TQuickID is a 30-byte ShortString.
                _accounts.Insert(at, new AccountGroup(account));
            }
            _accounts[at].Characters.Add(new TQuickID(account, characterName, (nint)index, selectId, isHero, legacyEncoding));
        }
    }

    public void DelRecord(int accountIndex, string characterName)
    {
        ArgumentNullException.ThrowIfNull(characterName);
        lock (_gate)
        {
            ThrowIfDisposed();
            if ((uint)accountIndex >= (uint)_accounts.Count) return;
            AccountGroup group = _accounts[accountIndex];
            int at = group.Characters.FindIndex(x => string.Equals(x.CharacterName, characterName, StringComparison.Ordinal));
            if (at >= 0) group.Characters.RemoveAt(at);
            if (group.Characters.Count == 0) _accounts.RemoveAt(accountIndex);
        }
    }

    /// <returns>Account group index or -1 when not found.</returns>
    public int GetChrList(string account, out IList<TQuickID>? characters)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_gate)
        {
            ThrowIfDisposed();
            int index = FindAccount(account);
            characters = index < 0 ? null : _accounts[index].Characters;
            return index;
        }
    }

    public IReadOnlyList<string> Accounts
    {
        get { lock (_gate) { ThrowIfDisposed(); return _accounts.ConvertAll(x => x.Account); } }
    }

    private int FindAccount(string account)
    {
        int low = 0, high = _accounts.Count - 1;
        while (low <= high)
        {
            int mid = low + ((high - low) >> 1);
            int order = string.Compare(account, _accounts[mid].Account, StringComparison.Ordinal);
            if (order == 0) return mid;
            if (order < 0) high = mid - 1;
            else low = mid + 1;
        }
        return ~low;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _accounts.Clear();
        }
    }
}
