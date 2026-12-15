using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed compatibility slice for PluginImplement.pas. The Delphi unit is the
/// server's 6,300-line plugin bridge; this slice ports its reusable collection,
/// ANSI text-buffer, and memory-stream helpers without pretending to implement
/// the many game-server callbacks that require the M2 runtime.
/// </summary>
public static class PluginImplement
{
    public static PluginTList TListCreate() => new();
    public static void TListFree(PluginTList list) => list.Dispose();
    public static int TListCount(PluginTList list) => list.Count;
    public static void TListClear(PluginTList list) => list.Clear();
    public static int TListAdd(PluginTList list, nint item) => list.Add(item);
    public static void TListInsert(PluginTList list, int index, nint item) => list.Insert(index, item);
    public static void TListRemove(PluginTList list, nint item) => list.Remove(item);
    public static void TListDelete(PluginTList list, int index) => list.Delete(index);
    public static nint TListGetItem(PluginTList list, int index) => list[index];
    public static void TListSetItem(PluginTList list, int index, nint item) => list[index] = item;
    public static int TListIndexOf(PluginTList list, nint item) => list.IndexOf(item);
    public static void TListExchange(PluginTList list, int first, int second) => list.Exchange(first, second);
    public static void TListCopyTo(PluginTList source, PluginTList destination) => destination.Assign(source);

    public static PluginStringList TStringListCreate(Encoding ansiEncoding, StringComparer? comparer = null) =>
        new(ansiEncoding, comparer);
    public static void TStringListFree(PluginStringList list) => list.Dispose();
    public static bool TStringListGetCaseSensitive(PluginStringList list) => list.CaseSensitive;
    public static void TStringListSetCaseSensitive(PluginStringList list, bool value) => list.CaseSensitive = value;
    public static bool TStringListGetSorted(PluginStringList list) => list.Sorted;
    public static void TStringListSetSorted(PluginStringList list, bool value) => list.Sorted = value;
    public static bool TStringListGetDuplicates(PluginStringList list) => list.Duplicates == PluginDuplicates.Accept;
    public static void TStringListSetDuplicates(PluginStringList list, bool value) =>
        list.Duplicates = value ? PluginDuplicates.Accept : PluginDuplicates.Ignore;
    public static int TStringListCount(PluginStringList list) => list.Count;
    public static bool TStringListGetText(PluginStringList list, Span<byte> destination, ref uint destinationLength) =>
        list.CopyTextTo(destination, ref destinationLength);
    public static void TStringListSetText(PluginStringList list, ReadOnlySpan<byte> source) => list.SetText(source);
    public static int TStringListAdd(PluginStringList list, string value) => list.Add(value);
    public static int TStringListAddObject(PluginStringList list, string value, nint obj) => list.Add(value, obj);
    public static void TStringListInsert(PluginStringList list, int index, string value) => list.Insert(index, value);
    public static void TStringListInsertObject(PluginStringList list, int index, string value, nint obj) => list.Insert(index, value, obj);
    public static void TStringListRemove(PluginStringList list, string value) => list.Remove(value);
    public static void TStringListDelete(PluginStringList list, int index) => list.Delete(index);
    public static bool TStringListGetItem(PluginStringList list, int index, Span<byte> destination, ref uint destinationLength) =>
        list.CopyItemTo(index, destination, ref destinationLength);
    public static void TStringListSetItem(PluginStringList list, int index, string value) => list.SetString(index, value);
    public static nint TStringListGetObject(PluginStringList list, int index) => list.GetObject(index);
    public static void TStringListSetObject(PluginStringList list, int index, nint obj) => list.SetObject(index, obj);
    public static int TStringListIndexOf(PluginStringList list, string value) => list.IndexOf(value);
    public static int TStringListIndexOfObject(PluginStringList list, nint obj) => list.IndexOfObject(obj);
    public static bool TStringListFind(PluginStringList list, string value, out int index) => list.Find(value, out index);
    public static void TStringListExchange(PluginStringList list, int first, int second) => list.Exchange(first, second);
    public static void TStringListLoadFromFile(PluginStringList list, string fileName) => list.LoadFromFile(fileName);
    public static void TStringListSaveToFile(PluginStringList list, string fileName) => list.SaveToFile(fileName);
    public static void TStringListCopyTo(PluginStringList source, PluginStringList destination) => destination.Assign(source);

    public static PluginMemoryStream TMemoryStreamCreate() => new();
    public static void TMemoryStreamFree(PluginMemoryStream stream) => stream.Dispose();
    public static long TMemoryStreamGetSize(PluginMemoryStream stream) => stream.Length;
    public static void TMemoryStreamSetSize(PluginMemoryStream stream, int size) => stream.SetLength(size);
    public static void TMemoryStreamClear(PluginMemoryStream stream) => stream.Clear();
    public static int TMemoryStreamRead(PluginMemoryStream stream, Span<byte> buffer) => stream.Read(buffer);
    public static int TMemoryStreamWrite(PluginMemoryStream stream, ReadOnlySpan<byte> buffer) => stream.Write(buffer);
    public static int TMemoryStreamSeek(PluginMemoryStream stream, int offset, ushort origin) => stream.Seek(offset, origin);
    public static nint TMemoryStreamMemory(PluginMemoryStream stream) => stream.Memory();
    public static void TMemoryStreamLoadFromFile(PluginMemoryStream stream, string fileName) => stream.LoadFromFile(fileName);
    public static void TMemoryStreamSaveToFile(PluginMemoryStream stream, string fileName) => stream.SaveToFile(fileName);
    public static byte[] TMemoryStreamToArray(PluginMemoryStream stream) => stream.ToArray();
    public static long TMemoryStreamGetPosition(PluginMemoryStream stream) => stream.Position;
    public static void TMemoryStreamSetPosition(PluginMemoryStream stream, long position) => stream.Position = position;
}

/// <summary>Delphi TList-compatible pointer collection. This is a managed collection, not a native ABI object.</summary>
public sealed class PluginTList : IDisposable
{
    private readonly List<nint> _items = new();
    private bool _disposed;

    public int Count { get { ThrowIfDisposed(); return _items.Count; } }
    public nint this[int index]
    {
        get { ThrowIfDisposed(); return _items[index]; }
        set { ThrowIfDisposed(); _items[index] = value; }
    }

    public int Add(nint item) { ThrowIfDisposed(); _items.Add(item); return _items.Count - 1; }
    public void Insert(int index, nint item) { ThrowIfDisposed(); _items.Insert(index, item); }
    public void Clear() { ThrowIfDisposed(); _items.Clear(); }
    public void Delete(int index) { ThrowIfDisposed(); _items.RemoveAt(index); }
    public void Remove(nint item) { ThrowIfDisposed(); int index = _items.IndexOf(item); if (index >= 0) _items.RemoveAt(index); }
    public int IndexOf(nint item) { ThrowIfDisposed(); return _items.IndexOf(item); }

    public void Exchange(int first, int second)
    {
        ThrowIfDisposed();
        nint temporary = _items[first];
        _items[first] = _items[second];
        _items[second] = temporary;
    }

    public void Assign(PluginTList source)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(source);
        _items.Clear();
        _items.AddRange(source.Snapshot());
    }

    internal nint[] Snapshot() { ThrowIfDisposed(); return _items.ToArray(); }
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
    public void Dispose() { _items.Clear(); _disposed = true; }
}

public enum PluginDuplicates { Ignore, Accept }

/// <summary>
/// Managed TStringList compatibility subset used by plugin helper functions.
/// Encoding is injected because PAnsiChar depends on the server's active ANSI code page.
/// </summary>
public sealed class PluginStringList : IDisposable
{
    private readonly List<Entry> _items = new();
    private readonly Encoding _encoding;
    private StringComparer _comparer;
    private bool _disposed;

    private readonly record struct Entry(string Text, nint ObjectHandle);

    public PluginStringList(Encoding ansiEncoding, StringComparer? comparer = null)
    {
        _encoding = ansiEncoding ?? throw new ArgumentNullException(nameof(ansiEncoding));
        _comparer = comparer ?? StringComparer.OrdinalIgnoreCase;
        Duplicates = PluginDuplicates.Ignore;
    }

    public int Count { get { ThrowIfDisposed(); return _items.Count; } }
    public bool CaseSensitive
    {
        get { ThrowIfDisposed(); return _comparer.Equals(StringComparer.Ordinal); }
        set
        {
            ThrowIfDisposed();
            if (CaseSensitive == value) return;
            _comparer = value ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            if (_sorted) SortItems();
        }
    }
    public bool Sorted
    {
        get { ThrowIfDisposed(); return _sorted; }
        set
        {
            ThrowIfDisposed();
            if (_sorted == value) return;
            _sorted = value;
            if (value) SortItems();
        }
    }
    private bool _sorted;
    public PluginDuplicates Duplicates { get; set; }

    public int Add(string text) => Add(text, 0);

    public int Add(string text, nint objectHandle)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        if (_sorted)
        {
            bool found = Find(text, out int index);
            if (found && Duplicates == PluginDuplicates.Ignore) return index;
            _items.Insert(index, new Entry(text, objectHandle));
            return index;
        }
        _items.Add(new Entry(text, objectHandle));
        return _items.Count - 1;
    }

    public void Insert(int index, string text) => Insert(index, text, 0);
    public void Insert(int index, string text, nint objectHandle)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        if (_sorted) throw new InvalidOperationException("Cannot insert into a sorted list.");
        _items.Insert(index, new Entry(text, objectHandle));
    }

    public void Remove(string text)
    {
        int index = IndexOf(text);
        if (index >= 0) Delete(index);
    }

    public void Delete(int index) { ThrowIfDisposed(); _items.RemoveAt(index); }
    public string GetString(int index) { ThrowIfDisposed(); return _items[index].Text; }
    public void SetString(int index, string text) { ThrowIfDisposed(); ArgumentNullException.ThrowIfNull(text); _items[index] = _items[index] with { Text = text }; }
    public nint GetObject(int index) { ThrowIfDisposed(); return _items[index].ObjectHandle; }
    public void SetObject(int index, nint value) { ThrowIfDisposed(); _items[index] = _items[index] with { ObjectHandle = value }; }
    public int IndexOfObject(nint value) { ThrowIfDisposed(); return _items.FindIndex(entry => entry.ObjectHandle == value); }
    public int IndexOf(string text) { ThrowIfDisposed(); return _items.FindIndex(entry => _comparer.Equals(entry.Text, text)); }

    public bool Find(string text, out int index)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        if (!_sorted)
        {
            index = IndexOf(text);
            return index >= 0;
        }

        int low = 0, high = _items.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = _comparer.Compare(_items[middle].Text, text);
            if (comparison < 0) low = middle + 1;
            else if (comparison > 0) high = middle - 1;
            else { index = middle; return true; }
        }
        index = low;
        return false;
    }

    public void Exchange(int first, int second)
    {
        ThrowIfDisposed();
        Entry temporary = _items[first];
        _items[first] = _items[second];
        _items[second] = temporary;
    }

    public void Assign(PluginStringList source)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(source);
        _items.Clear();
        _items.AddRange(source.Snapshot());
        _sorted = source.Sorted;
        Duplicates = source.Duplicates;
        CaseSensitive = source.CaseSensitive;
    }

    public byte[] GetTextBytes()
    {
        ThrowIfDisposed();
        if (_items.Count == 0) return Array.Empty<byte>();
        string text = string.Concat(_items.Select(entry => entry.Text + "\r\n"));
        return _encoding.GetBytes(text);
    }

    /// <summary>Mirrors the Delphi buffer contract: capacity must include one trailing NUL byte.</summary>
    public bool CopyTextTo(Span<byte> destination, ref uint destinationLength) => CopyNullTerminated(GetTextBytes(), destination, ref destinationLength);

    public bool CopyItemTo(int index, Span<byte> destination, ref uint destinationLength)
    {
        ThrowIfDisposed();
        return CopyNullTerminated(_encoding.GetBytes(GetString(index)), destination, ref destinationLength);
    }

    public void SetText(ReadOnlySpan<byte> source)
    {
        ThrowIfDisposed();
        string text = _encoding.GetString(source);
        _items.Clear();
        if (text.Length == 0) return;

        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('\r' or '\n')) continue;
            Add(text[start..i]);
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }
        if (start < text.Length) Add(text[start..]);
    }

    /// <summary>Loads the exact bytes used by Delphi TStringList.LoadFromFile.</summary>
    public void LoadFromFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        SetText(File.ReadAllBytes(fileName));
    }

    /// <summary>Writes BOM-less ANSI bytes and CRLF separators like TStringList.SaveToFile.</summary>
    public void SaveToFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        File.WriteAllBytes(fileName, GetTextBytes());
    }

    private static bool CopyNullTerminated(ReadOnlySpan<byte> bytes, Span<byte> destination, ref uint length)
    {
        uint required = checked((uint)bytes.Length);
        // DestLen is an in/out capacity in the native helper.  Do not use the
        // Span length alone: callers can pass a larger managed span while
        // advertising a smaller native buffer.
        bool copied = length > required && destination.Length > bytes.Length;
        if (copied)
        {
            bytes.CopyTo(destination);
            destination[bytes.Length] = 0;
        }
        length = required;
        return copied;
    }

    private Entry[] Snapshot() { ThrowIfDisposed(); return _items.ToArray(); }
    private void SortItems() => _items.Sort((left, right) => _comparer.Compare(left.Text, right.Text));
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
    public void Dispose() { _items.Clear(); _disposed = true; }
}

/// <summary>Memory stream adapter preserving Delphi's TSeekOrigin ordinal values.</summary>
public sealed class PluginMemoryStream : IDisposable
{
    private readonly MemoryStream _stream = new();
    private GCHandle _memoryPin;
    private byte[]? _memorySnapshot;
    private bool _disposed;
    public long Length { get { ThrowIfDisposed(); return _stream.Length; } }
    public long Position { get { ThrowIfDisposed(); return _stream.Position; } set { ThrowIfDisposed(); _stream.Position = value; } }
    public int Read(Span<byte> buffer) { ThrowIfDisposed(); return _stream.Read(buffer); }
    public int Write(ReadOnlySpan<byte> buffer) { ThrowIfDisposed(); ReleaseMemoryPin(); _stream.Write(buffer); return buffer.Length; }
    public byte[] ToArray() { ThrowIfDisposed(); return _stream.ToArray(); }
    /// <summary>
    /// Returns a temporary pinned snapshot suitable for the native Memory
    /// helper.  The pointer remains valid until the next call, mutation, or
    /// disposal; callers must copy the bytes before then.
    /// </summary>
    public nint Memory()
    {
        ThrowIfDisposed();
        ReleaseMemoryPin();
        _memorySnapshot = _stream.ToArray();
        if (_memorySnapshot.Length == 0) return 0;
        _memoryPin = GCHandle.Alloc(_memorySnapshot, GCHandleType.Pinned);
        return _memoryPin.AddrOfPinnedObject();
    }
    public void Clear() { ThrowIfDisposed(); ReleaseMemoryPin(); _stream.SetLength(0); _stream.Position = 0; }
    public void SetLength(int size) { ThrowIfDisposed(); _stream.SetLength(size); ReleaseMemoryPin(); }

    public void LoadFromFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        _stream.SetLength(0);
        _stream.Position = 0;
        using FileStream file = new(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        file.CopyTo(_stream);
        _stream.Position = 0;
        ReleaseMemoryPin();
    }

    public void SaveToFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        using FileStream file = new(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        long position = _stream.Position;
        _stream.Position = 0;
        _stream.CopyTo(file);
        _stream.Position = position;
    }

    public int Seek(int offset, ushort origin)
    {
        ThrowIfDisposed();
        SeekOrigin seekOrigin = origin switch
        {
            0 => SeekOrigin.Begin,
            1 => SeekOrigin.Current,
            2 => SeekOrigin.End,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), "Delphi TSeekOrigin must be 0, 1, or 2.")
        };
        return checked((int)_stream.Seek(offset, seekOrigin));
    }

    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
    private void ReleaseMemoryPin()
    {
        if (_memoryPin.IsAllocated) _memoryPin.Free();
        _memorySnapshot = null;
    }

    public void Dispose() { if (_disposed) return; ReleaseMemoryPin(); _stream.Dispose(); _disposed = true; }
}
