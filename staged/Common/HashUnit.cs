using System.Security.Cryptography;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/HashUnit.pas. The algorithm is SHA-1. The original
/// Delphi 10.3 API accepts a UnicodeString, but treats its address as bytes while
/// using Length(Key) as the byte count; therefore the input is the first N bytes
/// of UTF-16LE storage, where N is the number of UTF-16 code units. This preserves
/// raw code units, including unpaired surrogates, without encoder fallback rules.
///
/// This is intentionally distinct from Launcher/ClientDatBuilder/UnitHash, whose
/// AnsiString API hashes all already-encoded bytes.
/// </summary>
public static class HashUnit
{
    /// <summary>Hashes the exact byte sequence consumed by the Delphi UnicodeString API.</summary>
    public static byte[] Hash(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return SHA1.HashData(GetDelphiInputBytes(key));
    }

    /// <summary>Writes the 20-byte SHA-1 digest into the caller's digest buffer.</summary>
    public static void Hash(string key, Span<byte> digest)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (digest.Length < 20)
            throw new ArgumentException("The digest buffer must contain at least 20 bytes.", nameof(digest));

        SHA1.HashData(GetDelphiInputBytes(key), digest[..20]);
    }

    /// <summary>
    /// Hashes a byte buffer directly. This is the SHA-1 core used by the Delphi
    /// implementation and is useful where the caller already has explicit bytes.
    /// </summary>
    public static byte[] HashBytes(ReadOnlySpan<byte> key) => SHA1.HashData(key);

    /// <summary>Writes the 20-byte SHA-1 of raw bytes into the caller's digest buffer.</summary>
    public static void HashBytes(ReadOnlySpan<byte> key, Span<byte> digest)
    {
        if (digest.Length < 20)
            throw new ArgumentException("The digest buffer must contain at least 20 bytes.", nameof(digest));
        SHA1.HashData(key, digest[..20]);
    }

    private static byte[] GetDelphiInputBytes(string key)
    {
        // Delphi indexes UnicodeString in 16-bit code units and hashes Length(Key)
        // bytes starting at the UTF-16LE storage address. Do not use Encoding.Unicode
        // here: its default fallback replaces an unpaired surrogate instead of
        // preserving the code unit stored by Delphi.
        byte[] bytes = new byte[key.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            char codeUnit = key[i >> 1];
            bytes[i] = (byte)(codeUnit >> ((i & 1) * 8));
        }
        return bytes;
    }
}
