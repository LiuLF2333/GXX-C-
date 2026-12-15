namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Minimal managed model of the SDK unit's TGStringList/TGHashStringList public
/// surface. TStringList's text/object pairs and case policy are retained; the
/// explicit Lock/UnLock pair is recursive like a Win32 critical section.
/// </summary>
public class ClientSdkStringList : IDisposable
{
    public sealed record Entry(string Text, object? Value);

    private readonly List<Entry> _entries = new();
    private readonly ReaderWriterLockSlim _gate = new(LockRecursionPolicy.SupportsRecursion);
    private bool _disposed;

    public bool CaseSensitive { get; set; }

    public int Count
    {
        get { _gate.EnterReadLock(); try { ThrowIfDisposed(); return _entries.Count; } finally { _gate.ExitReadLock(); } }
    }

    public string this[int index]
    {
        get { _gate.EnterReadLock(); try { ThrowIfDisposed(); return _entries[index].Text; } finally { _gate.ExitReadLock(); } }
        set { _gate.EnterWriteLock(); try { ThrowIfDisposed(); _entries[index] = _entries[index] with { Text = value }; } finally { _gate.ExitWriteLock(); } }
    }

    public object? ObjectAt(int index)
    {
        _gate.EnterReadLock(); try { ThrowIfDisposed(); return _entries[index].Value; } finally { _gate.ExitReadLock(); }
    }

    public void Lock() { ThrowIfDisposed(); _gate.EnterWriteLock(); }
    /// <summary>
    /// Non-blocking counterpart of Delphi's TryEnterCriticalSection used by
    /// shared TGStringList callers.  A successful call transfers ownership of
    /// one recursive write-lock level to the caller, which must call UnLock.
    /// </summary>
    public bool TryLock()
    {
        ThrowIfDisposed();
        return _gate.TryEnterWriteLock(0);
    }
    public void UnLock() { if (_gate.IsWriteLockHeld) _gate.ExitWriteLock(); }

    public int Add(string text)
    {
        _gate.EnterWriteLock();
        try { ThrowIfDisposed(); _entries.Add(new Entry(text ?? throw new ArgumentNullException(nameof(text)), null)); return _entries.Count - 1; }
        finally { _gate.ExitWriteLock(); }
    }

    public int AddObject(string text, object? value)
    {
        _gate.EnterWriteLock();
        try { ThrowIfDisposed(); _entries.Add(new Entry(text ?? throw new ArgumentNullException(nameof(text)), value)); return _entries.Count - 1; }
        finally { _gate.ExitWriteLock(); }
    }

    public void Insert(int index, string text, object? value = null)
    {
        _gate.EnterWriteLock();
        try { ThrowIfDisposed(); _entries.Insert(index, new Entry(text ?? throw new ArgumentNullException(nameof(text)), value)); }
        finally { _gate.ExitWriteLock(); }
    }

    public void Delete(int index)
    {
        _gate.EnterWriteLock(); try { ThrowIfDisposed(); _entries.RemoveAt(index); } finally { _gate.ExitWriteLock(); }
    }

    public void Clear()
    {
        _gate.EnterWriteLock(); try { ThrowIfDisposed(); _entries.Clear(); } finally { _gate.ExitWriteLock(); }
    }

    public int IndexOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _gate.EnterReadLock();
        try
        {
            ThrowIfDisposed();
            return _entries.FindIndex(entry => CaseSensitive
                ? string.Equals(entry.Text, text, StringComparison.Ordinal)
                : CompareDelphiText(entry.Text, text) == 0);
        }
        finally { _gate.ExitReadLock(); }
    }

    public int IndexOfObject(object? value)
    {
        _gate.EnterReadLock();
        try { ThrowIfDisposed(); return FindObjectIndexNoLock(value); }
        finally { _gate.ExitReadLock(); }
    }

    /// <summary>Replaces the TObject association without changing the text.</summary>
    public void SetObject(int index, object? value)
    {
        _gate.EnterWriteLock();
        try { ThrowIfDisposed(); _entries[index] = _entries[index] with { Value = value }; }
        finally { _gate.ExitWriteLock(); }
    }

    /// <summary>
    /// Moves the first row associated with <paramref name="value"/> one place
    /// toward the beginning, matching SDK.pas's TGStringList.Up operation.
    /// </summary>
    public void Up(object? value)
    {
        _gate.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            int index = FindObjectIndexNoLock(value);
            if (index <= 0) return;
            Entry row = _entries[index];
            _entries.RemoveAt(index);
            _entries.Insert(index - 1, row);
        }
        finally { _gate.ExitWriteLock(); }
    }

    /// <summary>Moves the first associated row one place toward the end.</summary>
    public void Down(object? value)
    {
        _gate.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            int index = FindObjectIndexNoLock(value);
            if (index < 0 || index >= _entries.Count - 1) return;
            Entry row = _entries[index];
            _entries.RemoveAt(index);
            _entries.Insert(index + 1, row);
        }
        finally { _gate.ExitWriteLock(); }
    }

    public IReadOnlyList<Entry> Snapshot()
    {
        _gate.EnterReadLock(); try { ThrowIfDisposed(); return _entries.ToArray(); } finally { _gate.ExitReadLock(); }
    }

    public virtual void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gate.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private int FindObjectIndexNoLock(object? value)
        => _entries.FindIndex(entry => ReferenceEquals(entry.Value, value));

    private static int CompareDelphiText(string left, string right)
    {
        // Client-HGE's Delphi 10.3 TStringList uses the same locale-independent
        // CompareText behavior verified for the sibling Delphi units: ASCII case
        // pairs fold, while non-ASCII code units remain ordinal-distinct.
        int length = Math.Min(left.Length, right.Length);
        for (int index = 0; index < length; index++)
        {
            char a = FoldAscii(left[index]), b = FoldAscii(right[index]);
            if (a != b) return a < b ? -1 : 1;
        }
        return left.Length.CompareTo(right.Length);
    }

    private static char FoldAscii(char value) => value is >= 'A' and <= 'Z' ? (char)(value + ('a' - 'A')) : value;
}

/// <summary>THashedStringList-compatible lock wrapper; inherited lookup remains case-insensitive by default.</summary>
public sealed class ClientSdkHashStringList : ClientSdkStringList { }

/// <summary>
/// Source-compatible sorting callbacks from SDK.TSortStringList. The comparison
/// callbacks return zero on parse errors, as the Delphi handlers do; the relative
/// placement of rows that compare equal is therefore deliberately unspecified.
/// </summary>
