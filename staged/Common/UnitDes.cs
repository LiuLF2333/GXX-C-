using System;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Compatibility port of Common/UnitDes.pas. The original uses an OpenSSL-derived
/// DES core and UnitHash.Hash (SHA-1); the BCL DES and SHA-1 primitives replace
/// those implementation details. Its nonstandard 20-byte chaining unit and
/// partial-tail behavior are intentionally retained. The Delphi source also
/// declares 3DES CBC entry points but its key setup is private and inconsistent
/// (the 3DES block helper offsets schedules by one DWORD); those entry points
/// have no safe, unambiguous managed equivalent and are not exposed here.
/// </summary>
public static class UnitDes
{
    private const int ChainSize = 20;
    private static readonly Encoding AnsiEncoding = CreateAnsiEncoding();
    private static readonly Encoding OpaqueByteEncoding = Encoding.Latin1;

    public const uint PakEncryKey = 0xDC6DAC1E;
    public const uint NewEncryKey = 0xC08BE531;
    public const uint PakEncryKey2 = 0x3D5323F3;

    /// <summary>A DES key schedule plus the legacy 20-byte chaining value.</summary>
    public sealed class KeyData
    {
        internal KeyData(byte[] key, byte[] chain)
        {
            Key = key;
            Chain = chain;
        }

        internal byte[] Key { get; }
        public byte[] Chain { get; }
    }

    /// <summary>Derives the standard key and IV used by GetKeyData.</summary>
    public static KeyData GetKeyData(ReadOnlySpan<byte> key) => CreateKeyData(key, 0x8F, false);

    /// <summary>Derives the PAK-specific key and IV used by GetKeyDataPak.</summary>
    public static KeyData GetKeyDataPak(ReadOnlySpan<byte> key) => CreateKeyData(key, 0x60, false);

    /// <summary>Derives the second PAK key variant, including its digest folding.</summary>
    public static KeyData GetKeyDataPak2(ReadOnlySpan<byte> key) => CreateKeyData(key, 0x4F, true);

    public static KeyData GetKeyData(string key) => GetKeyData(AnsiEncoding.GetBytes(key));
    public static KeyData GetKeyDataPak(string key) => GetKeyDataPak(AnsiEncoding.GetBytes(key));
    public static KeyData GetKeyDataPak2(string key) => GetKeyDataPak2(AnsiEncoding.GetBytes(key));

    public static byte[] EncryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
    {
        var state = GetKeyData(key);
        var output = input.ToArray();
        EncryptCbcInPlace(output, state.Chain, state.Key);
        return output;
    }

    public static byte[] DecryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
    {
        var state = GetKeyData(key);
        var output = input.ToArray();
        DecryptCbcInPlace(output, state.Chain, state.Key);
        return output;
    }

    public static byte[] EncryptDes(ReadOnlySpan<byte> input, string key) => EncryptDes(input, AnsiEncoding.GetBytes(key));
    public static byte[] DecryptDes(ReadOnlySpan<byte> input, string key) => DecryptDes(input, AnsiEncoding.GetBytes(key));

    /// <summary>In-place equivalent of EncryptCBC; chain is updated after the call.</summary>
    public static void EncryptCbc(Span<byte> inputAndOutput, Span<byte> chain, KeyData keyData)
    {
        ArgumentNullException.ThrowIfNull(keyData);
        ValidateChain(chain, inputAndOutput.Length);
        EncryptCbcInPlace(inputAndOutput, chain, keyData.Key);
    }

    /// <summary>In-place equivalent of DecryptCBC; chain is updated after the call.</summary>
    public static void DecryptCbc(Span<byte> inputAndOutput, Span<byte> chain, KeyData keyData)
    {
        ArgumentNullException.ThrowIfNull(keyData);
        ValidateChain(chain, inputAndOutput.Length);
        DecryptCbcInPlace(inputAndOutput, chain, keyData.Key);
    }

    public static string EncryptStrDes(string source, string key)
    {
        var bytes = EncryptDes(AnsiEncoding.GetBytes(source), AnsiEncoding.GetBytes(key));
        return OpaqueByteEncoding.GetString(bytes);
    }

    public static string DecryptStrDes(string source, string key)
    {
        var bytes = DecryptDes(OpaqueByteEncoding.GetBytes(source), AnsiEncoding.GetBytes(key));
        return AnsiEncoding.GetString(bytes);
    }

    public static string DecryStringHex(string strHex, string key)
    {
        ArgumentNullException.ThrowIfNull(strHex);
        var length = strHex.Length / 2;
        var cipher = new byte[length];
        for (var i = 0; i < length; i++)
        {
            var value = 0;
            for (var j = 0; j < 2; j++)
            {
                var ch = strHex[i * 2 + j];
                if (ch is >= '0' and <= '9') value = value * 16 + ch - '0';
                else if (ch is >= 'A' and <= 'F') value = value * 16 + ch - 'A' + 10;
                else if (ch is >= 'a' and <= 'f') value = value * 16 + ch - 'a' + 10;
                // The Delphi implementation deliberately ignores non-hex digits.
            }
            cipher[i] = (byte)value;
        }

        try
        {
            return AnsiEncoding.GetString(DecryptDes(cipher, AnsiEncoding.GetBytes(key)));
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string EncryStringHex(string source, string key)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] encrypted;
        try
        {
            encrypted = EncryptDes(AnsiEncoding.GetBytes(source), AnsiEncoding.GetBytes(key));
        }
        catch
        {
            return string.Empty;
        }
        return Convert.ToHexStringLower(encrypted);
    }

    private static KeyData CreateKeyData(ReadOnlySpan<byte> inputKey, byte ivFill, bool foldDigest)
    {
        // UnitHash.Hash is SHA-1 over the exact AnsiString byte sequence.
        Span<byte> digest = stackalloc byte[20];
        SHA1.HashData(inputKey, digest);
        if (foldDigest)
        {
            for (var i = 1; i < digest.Length; i += 2)
                digest[i] ^= digest[i - 1];
        }

        var desKey = digest[..8].ToArray();
        var chain = new byte[ChainSize];
        chain.AsSpan().Fill(ivFill);
        TransformBlock(chain.AsSpan(0, 8), desKey, encrypt: true);
        return new KeyData(desKey, chain);
    }

    private static void EncryptCbcInPlace(Span<byte> data, Span<byte> chain, byte[] key)
    {
        using var transform = CreateTransform(key, encrypt: true);
        var wholeBlocks = data.Length / ChainSize;
        for (var blockIndex = 0; blockIndex < wholeBlocks; blockIndex++)
        {
            var block = data.Slice(blockIndex * ChainSize, ChainSize);
            Xor(block, chain[..ChainSize]);
            TransformBlock(block[..8], transform);
            block.CopyTo(chain);
        }

        var remainder = data.Length % ChainSize;
        if (remainder != 0)
        {
            TransformBlock(chain[..8], transform);
            var tail = data.Slice(wholeBlocks * ChainSize, remainder);
            Xor(tail, chain[..remainder]);
        }
    }

    private static void DecryptCbcInPlace(Span<byte> data, Span<byte> chain, byte[] key)
    {
        using var transform = CreateTransform(key, encrypt: false);
        var wholeBlocks = data.Length / ChainSize;
        Span<byte> savedCipherBlock = stackalloc byte[ChainSize];
        for (var blockIndex = 0; blockIndex < wholeBlocks; blockIndex++)
        {
            var block = data.Slice(blockIndex * ChainSize, ChainSize);
            block.CopyTo(savedCipherBlock);
            TransformBlock(block[..8], transform);
            Xor(block, chain[..ChainSize]);
            savedCipherBlock.CopyTo(chain);
        }

        var remainder = data.Length % ChainSize;
        if (remainder != 0)
        {
            // Legacy behavior uses encryption of the chain for a partial tail,
            // even when this is the decrypt path.
            using var encryptTransform = CreateTransform(key, encrypt: true);
            TransformBlock(chain[..8], encryptTransform);
            var tail = data.Slice(wholeBlocks * ChainSize, remainder);
            Xor(tail, chain[..remainder]);
        }
    }

    private static ICryptoTransform CreateTransform(byte[] key, bool encrypt)
    {
        using var des = System.Security.Cryptography.DES.Create();
        des.Mode = CipherMode.ECB;
        des.Padding = PaddingMode.None;
        des.Key = key;
        return encrypt ? des.CreateEncryptor() : des.CreateDecryptor();
    }

    private static void TransformBlock(Span<byte> block, byte[] key, bool encrypt)
    {
        using var transform = CreateTransform(key, encrypt);
        TransformBlock(block, transform);
    }

    private static void TransformBlock(Span<byte> block, ICryptoTransform transform)
    {
        if (block.Length < 8)
            throw new ArgumentException("The legacy DES block operation requires eight bytes.", nameof(block));
        var buffer = block[..8].ToArray();
        var written = transform.TransformBlock(buffer, 0, 8, buffer, 0);
        if (written != 8)
            throw new CryptographicException("The DES provider did not transform a complete block.");
        buffer.CopyTo(block);
    }

    private static void Xor(Span<byte> target, ReadOnlySpan<byte> mask)
    {
        if (target.Length > mask.Length)
            throw new ArgumentException("The chaining value is shorter than the data block.", nameof(mask));
        for (var i = 0; i < target.Length; i++) target[i] ^= mask[i];
    }

    private static void ValidateChain(ReadOnlySpan<byte> chain, int dataLength)
    {
        if (chain.Length < ChainSize)
            throw new ArgumentException($"The legacy chaining value must be at least {ChainSize} bytes.", nameof(chain));
        if (dataLength < 0)
            throw new ArgumentOutOfRangeException(nameof(dataLength));
    }

    private static Encoding CreateAnsiEncoding()
    {
        // Delphi AnsiString uses the process Windows ACP, independently of the
        // managed thread culture. Encoding.Default is UTF-8 on modern .NET and
        // CultureInfo.CurrentCulture.TextInfo.ANSICodePage can describe a user
        // locale that differs from the machine ACP, so query GetACP directly.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
