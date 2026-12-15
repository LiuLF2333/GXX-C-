using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Compatibility implementation of Common/MD5Util.pas. In this Unicode Delphi
/// project, MD5String passes a UTF-16 PChar but supplies Length(string) as a byte
/// count, so the default overload hashes that many bytes from the UTF-16LE data.
/// An explicit encoding remains available for callers that intentionally need an
/// encoded-string digest rather than the source unit's default behavior.
/// </summary>
public static class MD5Util
{
    private static readonly byte[] EmptyDigest = MD5.HashData(ReadOnlySpan<byte>.Empty);

    /// <summary>Returns the active Windows ANSI code-page encoding (936 on typical Chinese Windows).</summary>
    public static Encoding GetAnsiEncoding(int? codePage = null)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int selected = codePage ?? (OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252);
        return Encoding.GetEncoding(selected,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    /// <summary>
    /// Hashes the same bytes as Delphi's Unicode-string overload by default: Length(value)
    /// bytes from the UTF-16LE character data. Supplying an Encoding explicitly opts into
    /// hashing the full encoded string instead.
    /// </summary>
    public static byte[] MD5String(string? value, Encoding? ansiEncoding = null)
    {
        // A nil Delphi string has Length 0 and follows the same MD5 path as "".
        // Keep that behavior for callers that pass a null reference through C#.
        value ??= string.Empty;
        if (ansiEncoding is not null)
            return MD5.HashData(ansiEncoding.GetBytes(value));

        // The source's MD5Update(..., Length(value)) treats a UTF-16 character
        // count as a byte count. Construct the exact little-endian byte prefix;
        // this also preserves lone surrogate code units without encoder fallback.
        byte[] bytes = new byte[value.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            char codeUnit = value[i >> 1];
            bytes[i] = (byte)((i & 1) == 0 ? codeUnit : codeUnit >> 8);
        }
        return MD5.HashData(bytes);
    }

    public static byte[] MD5Memory(ReadOnlySpan<byte> buffer) => MD5.HashData(buffer);

    /// <summary>Hashes exactly the requested prefix; invalid ranges are rejected.</summary>
    public static byte[] MD5Memory(ReadOnlySpan<byte> buffer, long size)
    {
        if (size < 0 || size > buffer.Length) throw new ArgumentOutOfRangeException(nameof(size));
        return MD5.HashData(buffer[..checked((int)size)]);
    }

    public static byte[] MD5Stream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var md5 = System.Security.Cryptography.IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        byte[] buffer = new byte[81920];
        int count;
        while ((count = stream.Read(buffer, 0, buffer.Length)) != 0)
            md5.AppendData(buffer, 0, count);
        return md5.GetHashAndReset();
    }

    /// <summary>
    /// Mirrors the Pascal unit's failure behavior: an unavailable file yields the digest
    /// of an empty input because MD5Final still runs on the initialized context.
    /// </summary>
    public static byte[] MD5File(string? fileName)
    {
        // CreateFile(nil, ...) fails and the Delphi implementation still finalizes
        // its initialized context, so a null path hashes as empty input.
        if (fileName is null) return (byte[])EmptyDigest.Clone();
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.SequentialScan);
            return MD5Stream(stream);
        }
        catch (IOException) { return (byte[])EmptyDigest.Clone(); }
        catch (UnauthorizedAccessException) { return (byte[])EmptyDigest.Clone(); }
    }

    /// <summary>Lowercase hexadecimal digest, matching MD5Print.</summary>
    public static string MD5Print(ReadOnlySpan<byte> digest)
    {
        if (digest.Length != 16) throw new ArgumentException("An MD5 digest must contain 16 bytes.", nameof(digest));
        return Convert.ToHexStringLower(digest);
    }

    public static bool MD5Match(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second) =>
        first.Length == 16 && second.Length == 16 && CryptographicOperations.FixedTimeEquals(first, second);

    public static string RivestStr(string? value, Encoding? ansiEncoding = null) =>
        MD5Print(MD5String(value, ansiEncoding)).ToUpperInvariant();

    public static string RivestFile(string fileName) => MD5Print(MD5File(fileName));

    public static string RivestBuffer(ReadOnlySpan<byte> buffer) => MD5Print(MD5Memory(buffer));

    /// <summary>
    /// Parses exactly 32 ASCII hexadecimal digits. Like the Pascal var-parameter API,
    /// the destination remains untouched when parsing fails.
    /// </summary>
    public static bool StrToMD5Digest(string? text, ref byte[] digest)
    {
        if (text is null || text.Length != 32) return false;
        Span<byte> parsed = stackalloc byte[16];
        for (int i = 0; i < parsed.Length; i++)
        {
            int high = HexValue(text[i * 2]);
            int low = HexValue(text[i * 2 + 1]);
            if (high < 0 || low < 0) return false;
            parsed[i] = (byte)((high << 4) | low);
        }
        digest = parsed.ToArray();
        return true;
    }

    public static bool TryParseDigest(string? text, out byte[] digest)
    {
        byte[] parsed = new byte[16];
        bool success = StrToMD5Digest(text, ref parsed);
        digest = success ? parsed : Array.Empty<byte>();
        return success;
    }

    private static int HexValue(char value) => value switch
    {
        >= '0' and <= '9' => value - '0',
        >= 'A' and <= 'F' => value - 'A' + 10,
        >= 'a' and <= 'f' => value - 'a' + 10,
        _ => -1
    };

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetACP();
}
