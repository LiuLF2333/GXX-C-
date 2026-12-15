using System;
using System.IO;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed counterpart of Common/MemoryStreamEx.pas. Position and the legacy
/// Length cursor are intentionally separate: callers use Length as their own
/// progress marker while Position is the stream's read/write cursor.
/// </summary>
public class TCustomMemoryStreamEx : Stream
{
    protected byte[] Buffer = Array.Empty<byte>();
    protected int DataSize;
    protected long StreamPosition;

    /// <summary>Backing storage, analogous to the Pascal Memory pointer.</summary>
    public byte[] Memory => Buffer;

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => true;
    public override long Length => DataSize;

    /// <summary>Pascal's stream Size is writable and aliases the allocated data size.</summary>
    public override long Position
    {
        get => StreamPosition;
        set => StreamPosition = value;
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin)
    {
        StreamPosition = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(StreamPosition + offset),
            SeekOrigin.End => checked(DataSize + offset),
            _ => StreamPosition
        };
        return StreamPosition;
    }

    public override int Read(Span<byte> destination)
    {
        if (StreamPosition < 0 || StreamPosition >= DataSize)
            return 0;

        int count = Math.Min(destination.Length, DataSize - (int)StreamPosition);
        if (count == 0) return 0;
        Buffer.AsSpan((int)StreamPosition, count).CopyTo(destination);
        StreamPosition += count;
        return count;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (count < 0) return 0; // Delphi's untyped-buffer overload returns zero for negative Count.
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (offset > buffer.Length - count) throw new ArgumentException("Offset and count exceed the buffer.");
        return Read(buffer.AsSpan(offset, count));
    }

    public override void Flush() { }

    public void SaveToStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (DataSize != 0) stream.Write(Buffer, 0, DataSize);
    }

    public void SaveToFile(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        SaveToStream(stream);
    }

    protected void SetPointer(byte[] memory, int size)
    {
        Buffer = memory;
        DataSize = size;
    }
}

/// <summary>Managed port of the Delphi TMemoryStreamEx buffer.</summary>
public sealed class TMemoryStreamEx : TCustomMemoryStreamEx
{
    private const int MemoryDelta = 0x2000;
    public const int MAXMEMORYSIZE = 1024 * 1024 * 4;
    private int _capacity;
    private int _length;

    public int Capacity => _capacity;
    public int Size => DataSize;

    /// <summary>
    /// Caller-managed progress cursor from Pascal's FLength field. Like the
    /// source property, setting it does not resize the buffer or move Position.
    /// Stream.Length remains available through a Stream reference.
    /// </summary>
    public new int Length
    {
        get => _length;
        set => _length = value;
    }

    public void Clear()
    {
        SetCapacity(0);
        DataSize = 0;
        StreamPosition = 0;
        _length = 0;
    }

    public void LoadFromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Position = 0;
        long streamSize = stream.Length;
        SetSize(streamSize);
        int count = (int)streamSize;
        int read = 0;
        while (read < count)
        {
            int amount = stream.Read(Buffer, read, count - read);
            if (amount == 0) throw new EndOfStreamException();
            read += amount;
        }
    }

    public void LoadFromFile(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        LoadFromStream(stream);
    }

    public override void SetLength(long value) => SetSize(value);

    /// <summary>Resizes logical contents and follows the original 8 KiB capacity rounding.</summary>
    public void SetSize(long newSize)
    {
        int size = CheckedSize(newSize);
        long oldPosition = StreamPosition;
        SetCapacity(size);
        DataSize = size;
        if (oldPosition > size) StreamPosition = size;
    }

    public override void Write(ReadOnlySpan<byte> source)
    {
        if (StreamPosition < 0) return;
        long end = StreamPosition + source.Length;
        if (end <= 0 || end > int.MaxValue) return;
        int position = (int)StreamPosition;
        int endPosition = (int)end;
        if (endPosition > DataSize)
        {
            if (endPosition > _capacity) SetCapacity(endPosition);
            DataSize = endPosition;
        }
        if (!source.IsEmpty) source.CopyTo(Buffer.AsSpan(position, source.Length));
        StreamPosition = endPosition;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (count < 0) return; // Delphi's untyped-buffer overload ignores negative Count.
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (offset > buffer.Length - count) throw new ArgumentException("Offset and count exceed the buffer.");
        Write(buffer.AsSpan(offset, count));
    }

    private void SetCapacity(int requested)
    {
        int newCapacity = requested;
        if (newCapacity > 0 && newCapacity != DataSize)
        {
            long rounded = ((long)newCapacity + MemoryDelta - 1) & ~(MemoryDelta - 1L);
            newCapacity = CheckedSize(rounded);
        }

        if (newCapacity != _capacity)
        {
            if (newCapacity == 0)
                Buffer = Array.Empty<byte>();
            else
                Array.Resize(ref Buffer, newCapacity);
            _capacity = newCapacity;
        }
        SetPointer(Buffer, DataSize);
    }

    private static int CheckedSize(long value)
    {
        if (value < 0 || value > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "MemoryStreamEx uses signed 32-bit sizes.");
        return (int)value;
    }
}
