using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/CheckUnit.pas and its CheckCrc dependency. The CRC table
/// uses the source's reflected IEEE polynomial and its nonstandard initial seed
/// ($DBC66688), which differs from the common CRC-32 initial value.
/// </summary>
public static class CheckUnit
{
    private const uint Polynomial = 0xEDB88320;
    private const uint InitialSeed = 0xDBC66688;
    private static readonly object TableLock = new();
    private static uint[] _crcTable = BuildCrcTable(Polynomial);

    /// <summary>Matches CheckCrc.DynamicMakeCRCTableFlage. When true, the source regenerates its table on each CRC call.</summary>
    public static bool DynamicMakeCRCTableFlage { get; set; }

    /// <summary>Legacy string byte encoding. Pass the Delphi application's ANSI code page at integration time.</summary>
    public static Encoding LegacyEncoding { get; set; } = Encoding.Latin1;

    /// <summary>Calculates the custom-seed CRC-32 over a byte buffer.</summary>
    public static uint Crc32(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty)
            return 0;

        uint[] table;
        if (DynamicMakeCRCTableFlage)
        {
            lock (TableLock)
            {
                _crcTable = BuildCrcTable(Polynomial);
                table = _crcTable;
            }
        }
        else
        {
            table = _crcTable;
        }

        uint crc = InitialSeed ^ 0xFFFFFFFF;
        int offset = 0;
        int remaining = buffer.Length;

        // The Delphi implementation unrolls eight steps; preserve that exact
        // byte order and then process the remainder identically.
        while (remaining >= 8)
        {
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);
            remaining -= 8;
        }

        while (remaining-- > 0)
            crc = table[(byte)(crc ^ buffer[offset++])] ^ (crc >> 8);

        return crc ^ 0xFFFFFFFF;
    }

    /// <summary>Pascal-compatible alias for <see cref="Crc32(ReadOnlySpan{byte})"/>.</summary>
    public static uint BufferCrc(ReadOnlySpan<byte> buffer, int size)
    {
        if (size <= 0 || buffer.IsEmpty)
            return 0;
        if (size > buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(size), "Size exceeds the supplied buffer.");
        return Crc32(buffer[..size]);
    }

    /// <summary>Calculates the CRC for an ANSI string's encoded bytes.</summary>
    public static uint StringCrc(string? value, Encoding? encoding = null)
    {
        if (string.IsNullOrEmpty(value))
            return 0;
        return Crc32((encoding ?? LegacyEncoding).GetBytes(value));
    }

    /// <summary>Calculates the CRC of a file; absent or unreadable files yield zero, as in CheckUnit.pas.</summary>
    public static uint FileCrc(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return Crc32(memory.GetBuffer().AsSpan(0, checked((int)memory.Length)));
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Ports CalcFileCRC's separate word-XOR checksum: only complete little-endian
    /// 32-bit words are included, and any 1–3 trailing bytes are ignored.
    /// </summary>
    public static int CalcFileCRC(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            int completeLength = checked((int)(stream.Length & ~3L));
            byte[] buffer = new byte[completeLength];
            int read = 0;
            while (read < completeLength)
            {
                int amount = stream.Read(buffer, read, completeLength - read);
                if (amount == 0) break;
                read += amount;
            }
            int result = 0;
            for (int offset = 0; offset + 4 <= read; offset += 4)
                result ^= BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(offset, 4));
            return result;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>Delphi HashPJW over encoded ANSI bytes, with 32-bit wraparound.</summary>
    public static int HashPJW(string? value, Encoding? encoding = null) =>
        HashPJW(value is null ? ReadOnlySpan<byte>.Empty : (encoding ?? LegacyEncoding).GetBytes(value));

    /// <summary>Delphi HashPJW over raw bytes.</summary>
    public static int HashPJW(ReadOnlySpan<byte> value)
    {
        uint result = 0;
        foreach (byte current in value)
        {
            result = unchecked((result << 4) + current);
            uint high = result & 0xF0000000;
            if (high != 0)
                result = (result ^ (high >> 24)) ^ high;
        }
        return unchecked((int)result);
    }

    /// <summary>Regenerates and installs the standard reflected table as CheckCrc.make_crc_table does.</summary>
    public static void MakeCrcTable()
    {
        lock (TableLock)
            _crcTable = BuildCrcTable(Polynomial);
    }

    private static uint[] BuildCrcTable(uint polynomial)
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? polynomial ^ (value >> 1) : value >> 1;
            table[index] = value;
        }
        return table;
    }
}
