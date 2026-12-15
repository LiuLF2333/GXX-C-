using System.Buffers.Binary;
using System.IO;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Host-independent behavior slice for SDK.pas ReadBuildTime. Delphi reads the PE
/// COFF timestamp, uses zero on every open/parse failure, then adds a fixed UTC+8
/// offset before returning a Delphi TDateTime value.
/// </summary>
public static class ClientSdkReadBuildTime
{
    private const double DelphiUnixStartDate = 25569.0;
    private const int DelphiDosHeaderSize = 64;
    private const int DelphiNtHeadersSize = 248;

    public static double FromExecutable(string executablePath)
    {
        ArgumentNullException.ThrowIfNull(executablePath);
        try
        {
            using var stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return FromPeStream(stream);
        }
        catch
        {
            return FromTimestamp(0);
        }
    }

    /// <summary>Reads an image stream using the IMAGE_DOS_HEADER/IMAGE_NT_HEADERS timestamp offsets.</summary>
    public static double FromPeStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        uint timestamp = 0;
        try
        {
            Span<byte> dosHeader = stackalloc byte[DelphiDosHeaderSize];
            stream.Position = 0;
            if (!ReadExactly(stream, dosHeader))
                return FromTimestamp(timestamp);

            int peOffset = BinaryPrimitives.ReadInt32LittleEndian(dosHeader[0x3c..0x40]);
            stream.Position = peOffset;
            Span<byte> ntHeaders = stackalloc byte[DelphiNtHeadersSize];
            if (!ReadExactly(stream, ntHeaders))
                return FromTimestamp(timestamp);

            // Delphi reads the whole TImageNtHeaders record before reading its COFF
            // TimeDateStamp. The RTL code does not validate MZ/PE signatures.
            timestamp = BinaryPrimitives.ReadUInt32LittleEndian(ntHeaders[8..12]);
        }
        catch
        {
            // Delphi's result remains the initialized zero timestamp on read/seek errors.
        }

        return FromTimestamp(timestamp);
    }

    /// <summary>Maps the unsigned PE timestamp to the same Delphi double TDateTime formula.</summary>
    public static double FromTimestamp(uint timestamp)
    {
        int nUsec = unchecked((int)timestamp); // Delphi LongInt assignment preserves the signed bit pattern.
        int shiftedUsec = unchecked(nUsec + 28_800); // Delphi performs this addition before floating-point division.
        return (shiftedUsec / 86_400.0) + DelphiUnixStartDate;
    }

    private static bool ReadExactly(Stream stream, Span<byte> destination)
    {
        int read = 0;
        while (read < destination.Length)
        {
            int count = stream.Read(destination[read..]);
            if (count == 0) return false;
            read += count;
        }
        return true;
    }
}
