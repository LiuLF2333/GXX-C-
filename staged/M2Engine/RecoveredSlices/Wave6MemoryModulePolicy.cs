using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Pure pointer-shape helpers from MemoryModuleEx's IMAGE_* ordinal macros.</summary>
public static class Wave6MemoryModulePolicy
{
    /// <summary>Equivalent to IMAGE_SNAP_BY_ORDINAL32/64.</summary>
    public static bool IsOrdinalPointer(nuint value, bool x64) =>
        (value & (x64 ? unchecked((nuint)0x8000_0000_0000_0000UL) : (nuint)0x8000_0000u)) != 0;

    /// <summary>Equivalent to IMAGE_ORDINAL: retain the low Word.</summary>
    public static ushort ImageOrdinal(nuint value) => unchecked((ushort)(value & 0xFFFFu));

    /// <summary>Read a bounded PAnsiChar-like name, stopping at the first NUL.</summary>
    public static string DecodeAnsiName(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        int nul = bytes.IndexOf((byte)0);
        if (nul >= 0) bytes = bytes[..nul];
        return encoding.GetString(bytes);
    }
}

