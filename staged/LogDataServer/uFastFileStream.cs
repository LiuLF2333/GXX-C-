using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using Microsoft.Win32.SafeHandles;

namespace GameOfGeeM2.CSharp.LogDataServer;

// Ported from the FastFileStream original by Flamefire (2010), distributed under the
// MPL 1.1 / GPL 2.0 / LGPL 2.1 tri-license; see the retained Delphi source header.
/// <summary>
/// Managed port of LogDataServer/uFastFileStream.pas. It preserves the separate
/// logical file size and reserved physical size, allocation-granularity aligned
/// mapped windows, boundary-crossing partial reads/writes, writable preallocation,
/// and destructor truncation to the logical size.
/// </summary>
public sealed class TFastFileStream : Stream
{
    // Delphi SysUtils values used by the original constructor.
    public const ushort FmOpenRead = 0x0000;
    public const ushort FmOpenWrite = 0x0001;
    public const ushort FmOpenReadWrite = 0x0002;
    public const ushort FmShareCompat = 0x0000;
    public const ushort FmShareExclusive = 0x0010;
    public const ushort FmShareDenyWrite = 0x0020;
    public const ushort FmShareDenyRead = 0x0030;
    public const ushort FmShareDenyNone = 0x0040;
    public const ushort FmCreate = 0xffff;

    private readonly FileStream _file;
    private readonly bool _readOnly;
    private readonly int _allocationGranularity;
    private MemoryMappedFile? _mapping;
    private MemoryMappedViewAccessor? _view;
    private long _realSize;
    private long _virtualSize;
    private long _bufferPosition;
    private long _bufferSize;
    private long _currentBufferSize;
    private long _positionInBuffer;
    private int _disposed;

    public TFastFileStream(string fileName, ushort mode)
        : this(fileName, mode, 0)
    {
    }

    /// <summary>The source overload accepts Rights but does not use it.</summary>
    public TFastFileStream(string fileName, ushort mode, uint rights)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        FileName = fileName;

        bool create = mode == FmCreate;
        FileAccess access = create
            ? FileAccess.ReadWrite
            : (mode & 3) switch
            {
                0 => FileAccess.Read,
                1 => FileAccess.Write,
                _ => FileAccess.ReadWrite
            };
        _readOnly = !create && (mode & 3) == FmOpenRead;
        FileShare share = create ? FileShare.Read : DecodeShare(mode);
        FileMode fileMode = create ? FileMode.Create : FileMode.Open;
        _file = new FileStream(fileName, fileMode, access, share, 4096, FileOptions.RandomAccess);
        _realSize = _file.Length;
        _virtualSize = _realSize;

        _allocationGranularity = GetAllocationGranularity();
        _bufferPosition = 0;
        _bufferSize = _realSize >= 224L * _allocationGranularity
            ? 224L * _allocationGranularity
            : 16L * _allocationGranularity;
        _currentBufferSize = _bufferSize;
        _positionInBuffer = 0;
        ReInitView();
    }

    public string FileName { get; }
    public SafeFileHandle Handle => _file.SafeFileHandle;

    /// <summary>Requested view size; assignment rounds up to the next granularity boundary.</summary>
    public long BufferSize
    {
        get => _bufferSize;
        set
        {
            ThrowIfDisposed();
            if (value < 0) return;
            _bufferSize = checked((value / _allocationGranularity + 1) * _allocationGranularity);
            ReInitView();
        }
    }

    /// <summary>The error code last set by a source operation that uses SetLastError instead of raising.</summary>
    public int LastError { get; private set; }

    public override bool CanRead => VolatileDisposed == 0;
    public override bool CanSeek => VolatileDisposed == 0;
    public override bool CanWrite => VolatileDisposed == 0 && !_readOnly;
    public override long Length { get { ThrowIfDisposed(); return _virtualSize; } }
    public override long Position
    {
        get { ThrowIfDisposed(); return checked(_bufferPosition + _positionInBuffer); }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (offset > buffer.Length - count) throw new ArgumentException("Invalid buffer range.");
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        int requested = buffer.Length;
        int total = 0;
        while (total < requested)
        {
            long remaining = _currentBufferSize - _positionInBuffer;
            int count = requested - total;
            if (remaining < count)
            {
                if (Position >= _virtualSize) break;
                if (remaining > 0)
                {
                    int available = checked((int)Math.Min(remaining, count));
                    CopyFromView(buffer.Slice(total, available), _positionInBuffer, available);
                    total += available;
                }
                Seek(remaining, SeekOrigin.Current);
            }
            else
            {
                CopyFromView(buffer.Slice(total, count), _positionInBuffer, count);
                Seek(count, SeekOrigin.Current);
                total += count;
            }
        }
        return total;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (offset > buffer.Length - count) throw new ArgumentException("Invalid buffer range.");
        _ = WriteCount(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _ = WriteCount(buffer);
    }

    /// <summary>Returns the count written, matching Delphi TStream.Write's Longint result.</summary>
    public int WriteCount(ReadOnlySpan<byte> buffer)
    {
        ThrowIfDisposed();
        if (_readOnly)
        {
            LastError = 5; // ERROR_ACCESS_DENIED, as set by the Delphi implementation.
            return 0;
        }

        long currentPosition = Position;
        long end = checked(currentPosition + buffer.Length);
        if (end > _virtualSize) SetSizeInternal(end, setPosition: false);

        int written = 0;
        while (written < buffer.Length)
        {
            long remaining = _currentBufferSize - _positionInBuffer;
            int count = buffer.Length - written;
            if (remaining < count)
            {
                if (remaining > 0)
                {
                    int available = checked((int)Math.Min(remaining, count));
                    CopyToView(buffer.Slice(written, available), _positionInBuffer, available);
                    written += available;
                }
                Seek(remaining, SeekOrigin.Current);
            }
            else
            {
                CopyToView(buffer.Slice(written, count), _positionInBuffer, count);
                Seek(count, SeekOrigin.Current);
                written += count;
            }
        }
        return written;
    }

    /// <summary>Returns the current position on invalid negative seeks, matching the source stream.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();
        long newPosition;
        try
        {
            newPosition = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => checked(_bufferPosition + _positionInBuffer + offset),
                SeekOrigin.End => checked(_virtualSize + offset),
                _ => -1
            };
        }
        catch (OverflowException)
        {
            return Position;
        }

        if (newPosition >= 0)
        {
            if (newPosition < _bufferPosition || newPosition >= _bufferPosition + _currentBufferSize)
            {
                _bufferPosition = newPosition - newPosition % _allocationGranularity;
                _positionInBuffer = newPosition % _allocationGranularity;
                ReInitView();
            }
            else
                _positionInBuffer = newPosition - _bufferPosition;
        }
        return Position;
    }

    /// <summary>Implements TStream.SetSizeInternal including its non-throwing read-only behavior.</summary>
    public override void SetLength(long value)
    {
        ThrowIfDisposed();
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        SetSizeInternal(value, setPosition: true);
    }

    public override void Flush()
    {
        ThrowIfDisposed();
        _view?.Flush();
        _file.Flush(flushToDisk: false);
    }

    private int VolatileDisposed => System.Threading.Volatile.Read(ref _disposed);

    private void SetSizeInternal(long newSize, bool setPosition)
    {
        if (newSize != _virtualSize)
        {
            if (_readOnly)
            {
                LastError = 5; // Source sets ERROR_ACCESS_DENIED and leaves virtual size unchanged.
                return; // Delphi exits before the optional seek in SetSizeInternal.
            }
            else
            {
                _virtualSize = newSize;
                long newSizeWanted = RoundToNextGranularity(checked(_virtualSize + _bufferSize * 4));
                if (_virtualSize > _realSize || newSizeWanted - _bufferSize * 2 > _realSize)
                    SetFileSize(newSizeWanted, remap: true);
                else
                    ReInitView();
            }
        }
        if (setPosition) Seek(newSize, SeekOrigin.Begin);
    }

    private void SetFileSize(long newSize, bool remap)
    {
        if (_readOnly && remap) return;
        UnmapView();
        _mapping?.Dispose();
        _mapping = null;
        if (_readOnly) return;

        if (newSize < _realSize)
        {
            _file.SetLength(newSize);
            _file.Position = newSize;
        }
        else if (newSize > _realSize)
        {
            // This is the source's physical reserve. It is trimmed back to virtual size at Dispose.
            _file.SetLength(newSize);
        }

        _realSize = newSize;
        if (remap) ReInitView();
    }

    private void ReInitView()
    {
        UnmapView();
        _currentBufferSize = _virtualSize < _bufferPosition + _bufferSize
            ? (_virtualSize < _bufferPosition ? 0 : _virtualSize - _bufferPosition)
            : _bufferSize;
        long mappedSize = _realSize < _bufferPosition + _bufferSize
            ? (_realSize < _bufferPosition ? 0 : _realSize - _bufferPosition)
            : _bufferSize;
        if (mappedSize <= 0) return;

        _mapping ??= MemoryMappedFile.CreateFromFile(_file, null, capacity: 0,
            _readOnly ? MemoryMappedFileAccess.Read : MemoryMappedFileAccess.ReadWrite,
            HandleInheritability.None, leaveOpen: true);
        _view = _mapping.CreateViewAccessor(_bufferPosition, mappedSize,
            _readOnly ? MemoryMappedFileAccess.Read : MemoryMappedFileAccess.ReadWrite);
    }

    private void UnmapView()
    {
        if (_view is null) return;
        if (!_readOnly) _view.Flush();
        _view.Dispose();
        _view = null;
    }

    private void CopyFromView(Span<byte> destination, long viewPosition, int count)
    {
        if (_view is null) throw new IOException("The current mapped window is not available.");
        byte[] temporary = new byte[count];
        int read = _view.ReadArray(viewPosition, temporary, 0, count);
        if (read != count) throw new EndOfStreamException();
        temporary.AsSpan().CopyTo(destination);
    }

    private void CopyToView(ReadOnlySpan<byte> source, long viewPosition, int count)
    {
        if (_view is null) throw new IOException("The current mapped window is not available.");
        byte[] temporary = source[..count].ToArray();
        _view.WriteArray(viewPosition, temporary, 0, count);
    }

    private long RoundToNextGranularity(long size) =>
        checked((size / _allocationGranularity + 1) * _allocationGranularity);

    private static int GetAllocationGranularity()
    {
        if (OperatingSystem.IsWindows())
        {
            GetSystemInfo(out SystemInfo info);
            if (info.AllocationGranularity > 0) return checked((int)info.AllocationGranularity);
        }
        return 64 * 1024;
    }

    private static FileShare DecodeShare(ushort mode) => (mode & 0x0070) switch
    {
        FmShareExclusive or FmShareCompat => FileShare.None,
        FmShareDenyWrite => FileShare.Read,
        FmShareDenyRead => FileShare.Write,
        FmShareDenyNone => FileShare.ReadWrite,
        _ => FileShare.None
    };

    private void ThrowIfDisposed()
    {
        if (VolatileDisposed != 0) throw new ObjectDisposedException(nameof(TFastFileStream));
    }

    protected override void Dispose(bool disposing)
    {
        if (System.Threading.Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            if (disposing)
            {
                UnmapView();
                _mapping?.Dispose();
                _mapping = null;
                if (!_readOnly && _file.Length != _virtualSize)
                    _file.SetLength(_virtualSize); // Delphi destructor trims reserved physical bytes.
                _file.Dispose();
            }
        }
        finally { base.Dispose(disposing); }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SystemInfo
    {
        public ushort ProcessorArchitecture;
        public ushort Reserved;
        public uint PageSize;
        public IntPtr MinimumApplicationAddress;
        public IntPtr MaximumApplicationAddress;
        public UIntPtr ActiveProcessorMask;
        public uint NumberOfProcessors;
        public uint ProcessorType;
        public uint AllocationGranularity;
        public ushort ProcessorLevel;
        public ushort ProcessorRevision;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern void GetSystemInfo(out SystemInfo systemInfo);
}
