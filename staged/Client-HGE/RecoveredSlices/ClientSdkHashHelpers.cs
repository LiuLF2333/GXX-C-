namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Source-exact ports of the small string helpers in Client-HGE/SDK.pas.
/// These routines operate on Delphi Unicode strings as implemented by Delphi 10.3.
/// </summary>
public static class ClientSdkHashHelpers
{
    /// <summary>Port of HashPJW: each UTF-16 code unit is added with 32-bit wraparound.</summary>
    public static int HashPJW(string? value)
    {
        if (value is null) return 0;

        int result = 0;
        unchecked
        {
            foreach (char character in value)
            {
                result = (result << 4) + character;
                int high = result & unchecked((int)0xF0000000u);
                if (high != 0)
                    result = (result ^ (int)((uint)high >> 24)) ^ high;
            }
        }
        return result;
    }

    /// <summary>
    /// Ports the original Win32 inline-assembly FastCharPos behavior, including its byte
    /// scan over UTF-16 storage. StartPos is a one-based Delphi string character offset,
    /// but the assembly adds that offset to the byte pointer and scans Length bytes; the
    /// returned value is therefore a one-based byte offset, not a UTF-16 character index.
    /// </summary>
    public static int FastCharPos(string source, char value, int startPos)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (startPos <= 0)
            throw new ArgumentOutOfRangeException(nameof(startPos), "Delphi asserts StartPos > 0.");

        int length = source.Length;
        if (length == 0 || startPos > length) return 0;

        byte needle = unchecked((byte)value);
        int startByte = startPos - 1;
        int scanLength = length - startByte;
        int endByte = startByte + scanLength;
        for (int byteIndex = startByte; byteIndex < endByte; byteIndex++)
        {
            char codeUnit = source[byteIndex >> 1];
            byte sourceByte = (byte)(((byteIndex & 1) == 0) ? codeUnit : (codeUnit >> 8));
            if (sourceByte == needle)
                return byteIndex + 1;
        }
        return 0;
    }
}
