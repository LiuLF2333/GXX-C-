using System;
using System.Collections.Generic;
using System.IO;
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
    private static readonly byte[] ZeroBytes = new byte[4096];

    public static nint TMemoryAlloc(int size)
    {
        if (size <= 0) return 0;
        nint result = 0;
        try
        {
            result = Marshal.AllocHGlobal(size);
            ClearNativeMemory(result, size);
            return result;
        }
        catch (Exception)
        {
            if (result != 0)
            {
                try
                {
                    Marshal.FreeHGlobal(result);
                }
                catch (Exception)
                {
                }
            }
            return 0;
        }
    }

    public static void TMemoryFree(nint pointer)
    {
        if (pointer == 0) return;
        try
        {
            Marshal.FreeHGlobal(pointer);
        }
        catch (Exception)
        {
            // Delphi logs the exception and returns; this managed slice has no log sink.
        }
    }

    public static void TMemoryRealloc(nint pointer, int size)
    {
        try
        {
            if (size <= 0)
            {
                if (pointer != 0) Marshal.FreeHGlobal(pointer);
                return;
            }
            // The Delphi declaration passes P by value and drops ReallocMem's result.
            _ = Marshal.ReAllocHGlobal(pointer, size);
        }
        catch (Exception)
        {
            // Delphi catches allocation failures and leaves the caller's P unchanged.
        }
    }

    private static void ClearNativeMemory(nint pointer, int length)
    {
        int offset = 0;
        while (offset < length)
        {
            int count = Math.Min(ZeroBytes.Length, length - offset);
            Marshal.Copy(ZeroBytes, 0, pointer + offset, count);
            offset += count;
        }
    }

    public static PluginTList TListCreate() => new();
    public static void TListFree(PluginTList? list) => list?.Dispose();
    public static int TListCount(PluginTList list) => list.Count;
    public static void TListClear(PluginTList list) => list.Clear();
    public static void TListAdd(PluginTList list, nint item) { _ = list.Add(item); }
    public static void TListInsert(PluginTList list, int index, nint item) => list.Insert(index, item);
    public static void TListRemove(PluginTList list, nint item) => list.Remove(item);
    public static void TListDelete(PluginTList list, int index) => list.Delete(index);
    public static nint TListGetItem(PluginTList list, int index) => list[index];
    public static void TListSetItem(PluginTList list, int index, nint item) => list[index] = item;
    public static int TListIndexOf(PluginTList list, nint item) => list.IndexOf(item);
    public static void TListExchange(PluginTList list, int first, int second) => list.Exchange(first, second);
    public static void TListCopyTo(PluginTList source, PluginTList destination) => destination.Assign(source);

    public static PluginStringList TStringListCreate() => new();
    public static PluginStringList TStringListCreate(Encoding ansiEncoding, StringComparer? comparer = null) =>
        new(ansiEncoding, comparer);
    public static void TStringListFree(PluginStringList? list) => list?.Dispose();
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
    public static void TStringListAdd(PluginStringList list, string value) { _ = list.Add(value); }
    public static void TStringListAddObject(PluginStringList list, string value, nint obj) { _ = list.Add(value, obj); }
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
    public static void TMemoryStreamFree(PluginMemoryStream? stream) => stream?.Dispose();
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
        nint[] items = source.Snapshot();
        _items.Clear();
        if (!ReferenceEquals(source, this)) _items.AddRange(items);
    }

    internal nint[] Snapshot() { ThrowIfDisposed(); return _items.ToArray(); }
    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
    public void Dispose() { _items.Clear(); _disposed = true; }
}

public enum PluginDuplicates { Ignore, Accept }

/// <summary>
/// Managed TStringList compatibility subset used by plugin helper functions.
/// Bridge buffers use the injected server ANSI code page; file I/O tracks the
/// TStrings file encoding separately so BOM detection does not change PAnsiChar.
/// </summary>
public sealed class PluginStringList : IDisposable
{
    private static readonly byte[] Utf8Preamble = Encoding.UTF8.GetPreamble();
    private static readonly byte[] Utf16LePreamble = Encoding.Unicode.GetPreamble();
    private static readonly byte[] Utf16BePreamble = Encoding.BigEndianUnicode.GetPreamble();

    private readonly List<Entry> _items = new();
    private Encoding _defaultEncoding;
    private Encoding? _fileEncoding;
    private StringComparer _comparer;
    private bool _caseSensitive;
    private bool _sorted;
    private PluginDuplicates _duplicates;
    private bool _disposed;

    private readonly record struct Entry(string Text, nint ObjectHandle);

    public PluginStringList() : this(ResolveDefaultAnsiEncoding()) { }

    public PluginStringList(Encoding ansiEncoding, StringComparer? comparer = null)
    {
        _defaultEncoding = ansiEncoding ?? throw new ArgumentNullException(nameof(ansiEncoding));
        _comparer = comparer ?? StringComparer.OrdinalIgnoreCase;
        _caseSensitive = _comparer.Equals(StringComparer.Ordinal);
        _duplicates = PluginDuplicates.Ignore;
    }

    public int Count { get { ThrowIfDisposed(); return _items.Count; } }
    public bool CaseSensitive
    {
        get { ThrowIfDisposed(); return _caseSensitive; }
        set
        {
            ThrowIfDisposed();
            if (_caseSensitive == value) return;
            _caseSensitive = value;
            _comparer = value ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            if (_sorted)
            {
                _sorted = false;
                SortItems();
                _sorted = true;
            }
        }
    }
    public bool Sorted
    {
        get { ThrowIfDisposed(); return _sorted; }
        set
        {
            ThrowIfDisposed();
            if (_sorted == value) return;
            if (value) SortItems();
            _sorted = value;
        }
    }
    public PluginDuplicates Duplicates
    {
        get { ThrowIfDisposed(); return _duplicates; }
        set { ThrowIfDisposed(); _duplicates = value; }
    }

    public int Add(string text) => Add(text, 0);

    public int Add(string text, nint objectHandle)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        if (_sorted)
        {
            bool found = Find(text, out int index);
            if (found && _duplicates == PluginDuplicates.Ignore) return index;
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
        if (_sorted) throw new InvalidOperationException("Cannot insert into a sorted list.");
        ArgumentNullException.ThrowIfNull(text);
        _items.Insert(index, new Entry(text, objectHandle));
    }

    public void Remove(string text)
    {
        int index = IndexOf(text);
        if (index >= 0) Delete(index);
    }

    public void Delete(int index) { ThrowIfDisposed(); _items.RemoveAt(index); }
    public string GetString(int index) { ThrowIfDisposed(); return _items[index].Text; }
    public void SetString(int index, string text)
    {
        ThrowIfDisposed();
        if (_sorted) throw new InvalidOperationException("Cannot replace an item in a sorted list.");
        ArgumentNullException.ThrowIfNull(text);
        _items[index] = _items[index] with { Text = text };
    }
    public nint GetObject(int index) { ThrowIfDisposed(); return _items[index].ObjectHandle; }
    public void SetObject(int index, nint value) { ThrowIfDisposed(); _items[index] = _items[index] with { ObjectHandle = value }; }
    public int IndexOfObject(nint value) { ThrowIfDisposed(); return _items.FindIndex(entry => entry.ObjectHandle == value); }
    public int IndexOf(string text)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        if (_sorted) return Find(text, out int index) ? index : -1;
        return _items.FindIndex(entry => _comparer.Equals(entry.Text, text));
    }

    public bool Find(string text, out int index)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(text);
        bool found = false;
        int low = 0, high = _items.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = _comparer.Compare(_items[middle].Text, text);
            if (comparison < 0) low = middle + 1;
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    found = true;
                    if (_duplicates != PluginDuplicates.Accept) low = middle;
                }
            }
        }
        index = low;
        return found;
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
        Entry[] items = source.Snapshot();
        _defaultEncoding = source._defaultEncoding;
        _fileEncoding = source._fileEncoding;
        _comparer = source._comparer;
        _caseSensitive = source._caseSensitive;
        _sorted = source._sorted;
        _duplicates = source._duplicates;
        _items.Clear();
        if (!ReferenceEquals(source, this)) _items.AddRange(items);
    }

    public byte[] GetTextBytes()
    {
        ThrowIfDisposed();
        return _defaultEncoding.GetBytes(GetText());
    }

    /// <summary>Mirrors the Delphi buffer contract: capacity must include one trailing NUL byte.</summary>
    public bool CopyTextTo(Span<byte> destination, ref uint destinationLength) => CopyNullTerminated(GetTextBytes(), destination, ref destinationLength);

    public bool CopyItemTo(int index, Span<byte> destination, ref uint destinationLength)
    {
        ThrowIfDisposed();
        return CopyNullTerminated(_defaultEncoding.GetBytes(GetString(index)), destination, ref destinationLength);
    }

    public void SetText(ReadOnlySpan<byte> source)
    {
        ThrowIfDisposed();
        SetTextCore(_defaultEncoding.GetString(source));
    }

    /// <summary>Loads a file using Delphi TStrings BOM detection and updates the file encoding.</summary>
    public void LoadFromFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        byte[] data = File.ReadAllBytes(fileName);
        (Encoding encoding, int preambleLength) = DetectFileEncoding(data, _defaultEncoding);
        _fileEncoding = encoding;
        SetTextCore(encoding.GetString(data, preambleLength, data.Length - preambleLength));
    }

    /// <summary>Writes the Delphi TStrings text and any encoding preamble with exclusive create.</summary>
    public void SaveToFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        using FileStream file = new(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        Encoding encoding = _fileEncoding ?? _defaultEncoding;
        byte[] content = encoding.GetBytes(GetText());
        byte[] preamble = encoding.GetPreamble();
        if (preamble.Length != 0) file.Write(preamble);
        file.Write(content);
    }

    private void SetTextCore(string text)
    {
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

    private string GetText()
    {
        if (_items.Count == 0) return string.Empty;
        StringBuilder builder = new();
        foreach (Entry entry in _items)
        {
            builder.Append(entry.Text);
            builder.Append("\r\n");
        }
        return builder.ToString();
    }

    private static Encoding ResolveDefaultAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            return Encoding.GetEncoding(0);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return Encoding.Default;
        }
    }

    private static (Encoding Encoding, int PreambleLength) DetectFileEncoding(byte[] data, Encoding defaultEncoding)
    {
        ReadOnlySpan<byte> bytes = data;
        if (bytes.StartsWith(Utf8Preamble)) return (Encoding.UTF8, Utf8Preamble.Length);
        if (bytes.StartsWith(Utf16LePreamble)) return (Encoding.Unicode, Utf16LePreamble.Length);
        if (bytes.StartsWith(Utf16BePreamble)) return (Encoding.BigEndianUnicode, Utf16BePreamble.Length);
        return (defaultEncoding, 0);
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
    private const int MemoryDelta = 0x2000;

    private byte[] _buffer = Array.Empty<byte>();
    private int _length;
    private long _position;
    private GCHandle _memoryPin;
    private bool _disposed;

    public long Length { get { ThrowIfDisposed(); return _length; } }
    public long Position { get { ThrowIfDisposed(); return _position; } set { ThrowIfDisposed(); _position = value; } }

    public int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        if (_position < 0 || _position >= _length) return 0;
        int offset = (int)_position;
        int count = Math.Min(buffer.Length, _length - offset);
        _buffer.AsSpan(offset, count).CopyTo(buffer);
        _position += count;
        return count;
    }

    public int Write(ReadOnlySpan<byte> buffer)
    {
        ThrowIfDisposed();
        if (_position < 0) return 0;
        long end = unchecked(_position + buffer.Length);
        if (end <= 0) return 0;
        if (end > int.MaxValue)
            throw new IOException("The memory stream size exceeds the supported range.");

        int newLength = (int)end;
        if (newLength > _length)
        {
            EnsureCapacity(newLength);
            if (newLength > _length) _buffer.AsSpan(_length, newLength - _length).Clear();
            _length = newLength;
        }

        buffer.CopyTo(_buffer.AsSpan((int)_position, buffer.Length));
        _position = end;
        return buffer.Length;
    }

    public byte[] ToArray()
    {
        ThrowIfDisposed();
        return _buffer.AsSpan(0, _length).ToArray();
    }

    /// <summary>
    /// Pins and returns the stream's actual backing bytes. Writes through the
    /// pointer are visible to the stream. The pointer is invalidated when the
    /// buffer is cleared, reallocated, replaced, or disposed.
    /// </summary>
    public nint Memory()
    {
        ThrowIfDisposed();
        if (_length == 0) return 0;
        if (!_memoryPin.IsAllocated) _memoryPin = GCHandle.Alloc(_buffer, GCHandleType.Pinned);
        return _memoryPin.AddrOfPinnedObject();
    }

    public void Clear()
    {
        ThrowIfDisposed();
        ReleaseMemoryPin();
        _buffer = Array.Empty<byte>();
        _length = 0;
        _position = 0;
    }

    public void SetLength(int size)
    {
        ThrowIfDisposed();
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));

        if (size == 0)
        {
            ReleaseMemoryPin();
            _buffer = Array.Empty<byte>();
        }
        else if (size > _buffer.Length)
        {
            byte[] replacement = new byte[RoundCapacity(size)];
            Buffer.BlockCopy(_buffer, 0, replacement, 0, _length);
            ReleaseMemoryPin();
            _buffer = replacement;
        }
        else if (size > _length)
        {
            _buffer.AsSpan(_length, size - _length).Clear();
        }

        _length = size;
        if (_position > size) _position = size;
    }

    public void LoadFromFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        byte[] data = File.ReadAllBytes(fileName);
        ReleaseMemoryPin();
        _buffer = data;
        _length = data.Length;
        if (_position > _length) _position = _length;
    }

    public void SaveToFile(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        using FileStream file = new(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        if (_length != 0) file.Write(_buffer.AsSpan(0, _length));
    }

    public int Seek(int offset, ushort origin)
    {
        ThrowIfDisposed();
        switch (origin)
        {
            case 0:
                _position = offset;
                break;
            case 1:
                _position += offset;
                break;
            case 2:
                _position = _length + (long)offset;
                break;
        }
        return unchecked((int)_position);
    }

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length) return;
        byte[] replacement = new byte[RoundCapacity(required)];
        Buffer.BlockCopy(_buffer, 0, replacement, 0, _length);
        ReleaseMemoryPin();
        _buffer = replacement;
    }

    private static int RoundCapacity(int required)
    {
        long rounded = ((long)required + (MemoryDelta - 1)) & ~(long)(MemoryDelta - 1);
        return rounded > int.MaxValue ? required : (int)rounded;
    }

    private void ThrowIfDisposed() { ObjectDisposedException.ThrowIf(_disposed, this); }
    private void ReleaseMemoryPin()
    {
        if (_memoryPin.IsAllocated) _memoryPin.Free();
    }

    public void Dispose()
    {
        if (_disposed) return;
        ReleaseMemoryPin();
        _buffer = Array.Empty<byte>();
        _length = 0;
        _position = 0;
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    ~PluginMemoryStream()
    {
        Dispose();
    }
}
