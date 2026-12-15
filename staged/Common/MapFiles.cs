using System.IO.MemoryMappedFiles;
using Microsoft.Win32.SafeHandles;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Read-only memory-mapped stream used by the original MapFiles unit.
/// Position changes beyond Size are ignored, reads shorter than the requested
/// count report the remaining byte count without copying or advancing, and the
/// original Write/SetSize methods are intentional no-ops.
/// </summary>
public sealed unsafe class TMapStream : IDisposable
{
    private FileStream? _file;
    private MemoryMappedFile? _mapping;
    private MemoryMappedViewAccessor? _view;
    private byte* _memory;
    private bool _pointerAcquired;
    private long _size;
    private long _position;
    private bool _initialized;
    private bool _disposed;

    public string FileName { get; private set; } = string.Empty;

    public long Position
    {
        get => _position;
        set
        {
            // Delphi SetPosition accepts every position <= Size, including negatives.
            if (value <= _size)
                _position = value;
        }
    }

    public long Size
    {
        get => _size;
        set => SetSize(value);
    }

    /// <summary>Pointer to the start of the mapped file, or IntPtr.Zero.</summary>
    public IntPtr Memory => (IntPtr)_memory;

    public bool IsInitialized => _initialized;

    public TMapStream()
    {
    }

    /// <summary>
    /// Opens and maps a file for read access while allowing other readers and
    /// writers, matching CreateFile(FILE_SHARE_READ | FILE_SHARE_WRITE).
    /// Any previous mapping is released first. Empty files cannot be mapped by
    /// the Win32 source implementation and therefore return false here as well.
    /// </summary>
    public bool LoadFromFile(string fileName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        CloseMapping();
        FileName = string.Empty;
        _size = 0;
        _position = 0;
        _initialized = false;
        FileName = fileName ?? string.Empty;

        try
        {
            _file = new FileStream(FileName, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite, bufferSize: 1, FileOptions.RandomAccess);
            _size = _file.Length;
            if (_size <= 0)
            {
                CloseMapping();
                _size = 0;
                return false;
            }

            _mapping = MemoryMappedFile.CreateFromFile(_file, mapName: null, capacity: 0,
                MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);
            _view = _mapping.CreateViewAccessor(0, _size, MemoryMappedFileAccess.Read);
            byte* pointer = null;
            SafeMemoryMappedViewHandle handle = _view.SafeMemoryMappedViewHandle;
            handle.AcquirePointer(ref pointer);
            _pointerAcquired = true;
            _memory = pointer + _view.PointerOffset;
            _initialized = true;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                                   ArgumentException or NotSupportedException or
                                   ObjectDisposedException or System.Security.SecurityException)
        {
            CloseMapping();
            _size = 0;
            _position = 0;
            _initialized = false;
            return false;
        }
    }

    /// <summary>
    /// Reads only when the entire requested count remains. On a short read it
    /// returns the number of remaining bytes, leaves destination unchanged, and
    /// does not advance Position, matching the source routine.
    /// </summary>
    public int Read(Span<byte> destination, int count)
    {
        if (count <= 0 || !_initialized)
            return 0;
        if (count > destination.Length)
            throw new ArgumentException("Destination is shorter than Count.", nameof(destination));

        // Delphi assigns Size - Position to the Longint function result before
        // testing Count, so remaining byte counts wrap to Int32 for large files.
        int remaining = unchecked((int)(_size - _position));
        if (remaining < count)
            return remaining;
        if (_position < 0)
            throw new ArgumentOutOfRangeException(nameof(Position), "The source accepts negative positions, but reading before the mapped view is invalid.");

        new ReadOnlySpan<byte>(_memory + _position, count).CopyTo(destination);
        _position += count;
        return count;
    }

    public int Read(Span<byte> destination) => Read(destination, destination.Length);

    /// <summary>Delphi seek origins: 0=beginning, 1=current position, 2=end.</summary>
    public int Seek(int offset, ushort origin)
    {
        switch (origin)
        {
            case 0:
                Position = offset;
                break;
            case 1:
                Position = unchecked(Position + offset);
                break;
            case 2:
                Position = unchecked(Size + offset);
                break;
        }

        return unchecked((int)Position);
    }

    /// <summary>The Delphi implementation is empty and does not write.</summary>
    public int Write(ReadOnlySpan<byte> source) => 0;

    /// <summary>Count-based overload matching TMapStream.Write(Buffer, Count).</summary>
    public int Write(ReadOnlySpan<byte> source, int count) => 0;

    /// <summary>The Delphi implementation is empty and does not resize.</summary>
    public void SetSize(long newSize)
    {
        // Intentionally empty: this stream is backed by a read-only file mapping.
    }

    private void CloseMapping()
    {
        if (_pointerAcquired && _view is not null)
        {
            _view.SafeMemoryMappedViewHandle.ReleasePointer();
            _pointerAcquired = false;
        }

        _memory = null;
        _view?.Dispose();
        _view = null;
        _mapping?.Dispose();
        _mapping = null;
        _file?.Dispose();
        _file = null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        CloseMapping();
        _initialized = false;
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
