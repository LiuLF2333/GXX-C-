using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

/// <summary>
/// C# port of the ClientDatBuilder UnitDes routines. The original cipher is DES-CBC
/// with a 20-byte chaining unit; only the first eight bytes of each unit pass through
/// DES, while the remaining bytes participate in the CBC XOR. This unusual framing is
/// retained because Client.dat compatibility depends on it.
/// </summary>
public static class UnitDes
{
    public const int ChainingUnitSize = 20;
    public const uint PakEncryKey = 0xDC6DAC1E;
    public const uint NewEncryKey = 0xC08BE531;
    public const uint PakEncryKey2 = 0x3D5323F3;

    private const int DesBlockSize = 8;
    private static readonly Encoding Ansi = CreateAnsiEncoding();

    private static readonly int[] Shifts = [1, 1, 2, 2, 2, 2, 2, 2, 1, 2, 2, 2, 2, 2, 2, 1];
    private static readonly int[] InitialPermutation = [58,50,42,34,26,18,10,2,60,52,44,36,28,20,12,4,62,54,46,38,30,22,14,6,64,56,48,40,32,24,16,8,57,49,41,33,25,17,9,1,59,51,43,35,27,19,11,3,61,53,45,37,29,21,13,5,63,55,47,39,31,23,15,7];
    private static readonly int[] FinalPermutation = [40,8,48,16,56,24,64,32,39,7,47,15,55,23,63,31,38,6,46,14,54,22,62,30,37,5,45,13,53,21,61,29,36,4,44,12,52,20,60,28,35,3,43,11,51,19,59,27,34,2,42,10,50,18,58,26,33,1,41,9,49,17,57,25];
    private static readonly int[] Expansion = [32,1,2,3,4,5,4,5,6,7,8,9,8,9,10,11,12,13,12,13,14,15,16,17,16,17,18,19,20,21,20,21,22,23,24,25,24,25,26,27,28,29,28,29,30,31,32,1];
    private static readonly int[] PPermutation = [16,7,20,21,29,12,28,17,1,15,23,26,5,18,31,10,2,8,24,14,32,27,3,9,19,13,30,6,22,11,4,25];
    private static readonly int[] PermutedChoice1 = [57,49,41,33,25,17,9,1,58,50,42,34,26,18,10,2,59,51,43,35,27,19,11,3,60,52,44,36,63,55,47,39,31,23,15,7,62,54,46,38,30,22,14,6,61,53,45,37,29,21,13,5,28,20,12,4];
    private static readonly int[] PermutedChoice2 = [14,17,11,24,1,5,3,28,15,6,21,10,23,19,12,4,26,8,16,7,27,20,13,2,41,52,31,37,47,55,30,40,51,45,33,48,44,49,39,56,34,53,46,42,50,36,29,32];
    private static readonly byte[][] SBoxes =
    [
        [14,4,13,1,2,15,11,8,3,10,6,12,5,9,0,7,0,15,7,4,14,2,13,1,10,6,12,11,9,5,3,8,4,1,14,8,13,6,2,11,15,12,9,7,3,10,5,0,15,12,8,2,4,9,1,7,5,11,3,14,10,0,6,13],
        [15,1,8,14,6,11,3,4,9,7,2,13,12,0,5,10,3,13,4,7,15,2,8,14,12,0,1,10,6,9,11,5,0,14,7,11,10,4,13,1,5,8,12,6,9,3,2,15,13,8,10,1,3,15,4,2,11,6,7,12,0,5,14,9],
        [10,0,9,14,6,3,15,5,1,13,12,7,11,4,2,8,13,7,0,9,3,4,6,10,2,8,5,14,12,11,15,1,13,6,4,9,8,15,3,0,11,1,2,12,5,10,14,7,1,10,13,0,6,9,8,7,4,15,14,3,11,5,2,12],
        [7,13,14,3,0,6,9,10,1,2,8,5,11,12,4,15,13,8,11,5,6,15,0,3,4,7,2,12,1,10,14,9,10,6,9,0,12,11,7,13,15,1,3,14,5,2,8,4,3,15,0,6,10,1,13,8,9,4,5,11,12,7,2,14],
        [2,12,4,1,7,10,11,6,8,5,3,15,13,0,14,9,14,11,2,12,4,7,13,1,5,0,15,10,3,9,8,6,4,2,1,11,10,13,7,8,15,9,12,5,6,3,0,14,11,8,12,7,1,14,2,13,6,15,0,9,10,4,5,3],
        [12,1,10,15,9,2,6,8,0,13,3,4,14,7,5,11,10,15,4,2,7,12,9,5,6,1,13,14,0,11,3,8,9,14,15,5,2,8,12,3,7,0,4,10,1,13,11,6,4,3,2,12,9,5,15,10,11,14,1,7,6,0,8,13],
        [4,11,2,14,15,0,8,13,3,12,9,7,5,10,6,1,13,0,11,7,4,9,1,10,14,3,5,12,2,15,8,6,1,4,11,13,12,3,7,14,10,15,6,8,0,5,9,2,6,11,13,8,1,4,10,7,9,5,0,15,14,2,3,12],
        [13,2,8,4,6,15,11,1,10,9,3,14,5,0,12,7,1,15,13,8,10,3,7,4,12,5,6,11,0,14,9,2,7,11,4,1,9,12,14,2,0,6,10,13,15,3,5,8,2,1,14,7,4,10,8,13,15,12,9,0,3,5,6,11]
    ];

    private static Encoding CreateAnsiEncoding()
    {
        // Delphi's default AnsiString uses the system ANSI code page, independently
        // of the managed thread culture. Encoding.Default is UTF-8 on modern .NET.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    /// <summary>Derives the 16-round DES key schedule and initial 20-byte chain from SHA-1.</summary>
    public static void GetKeyData(ReadOnlySpan<byte> key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyData(key, chain, keyData, 0x8F, pak2: false);

    public static void GetKeyData(string key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyData(Ansi.GetBytes(key), chain, keyData);

    public static void GetKeyDataPak(ReadOnlySpan<byte> key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyData(key, chain, keyData, 0x60, pak2: false);

    public static void GetKeyDataPak(string key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyDataPak(Ansi.GetBytes(key), chain, keyData);

    public static void GetKeyDataPak2(ReadOnlySpan<byte> key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyData(key, chain, keyData, 0x4F, pak2: true);

    public static void GetKeyDataPak2(string key, Span<byte> chain, Span<uint> keyData) =>
        GetKeyDataPak2(Ansi.GetBytes(key), chain, keyData);

    private static void GetKeyData(ReadOnlySpan<byte> key, Span<byte> chain, Span<uint> keyData, byte iv, bool pak2)
    {
        ValidateChain(chain);
        if (keyData.Length < 32) throw new ArgumentException("A DES schedule contains 32 uint values.", nameof(keyData));
        Span<byte> digest = stackalloc byte[20];
        SHA1.HashData(key, digest);
        if (pak2)
            for (var i = 1; i < digest.Length; i += 2)
                digest[i] = (byte)(digest[i - 1] ^ digest[i]);

        StoreKey(digest[..DesBlockSize], keyData);
        chain[..ChainingUnitSize].Fill(iv);
        TransformBlock(chain[..DesBlockSize], chain[..DesBlockSize], ReadSubkeys(keyData), decrypt: false);
    }

    /// <summary>
    /// Encrypts full 20-byte chaining units and the final partial unit using the original
    /// ClientDatBuilder CBC framing. The destination may alias the source.
    /// </summary>
    public static void EncryptCBC(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, ReadOnlySpan<uint> keyData) =>
        ProcessCbc(input, output, chain, ReadSubkeys(keyData), decrypt: false);

    public static void DecryptCBC(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, ReadOnlySpan<uint> keyData) =>
        ProcessCbc(input, output, chain, ReadSubkeys(keyData), decrypt: true);

    /// <summary>Uses three DES keys in EDE order for the CBC3 variants.</summary>
    public static void EncryptCBC3(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, ReadOnlySpan<uint> keyData) =>
        ProcessCbc3(input, output, chain, ReadTripleKey(keyData), decrypt: false);

    public static void DecryptCBC3(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, ReadOnlySpan<uint> keyData) =>
        ProcessCbc3(input, output, chain, ReadTripleKey(keyData), decrypt: true);

    public static byte[] EncryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
    {
        var output = new byte[input.Length];
        Span<byte> chain = stackalloc byte[ChainingUnitSize];
        Span<uint> keyData = stackalloc uint[32];
        GetKeyData(key, chain, keyData);
        EncryptCBC(input, output, chain, keyData);
        return output;
    }

    public static byte[] DecryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
    {
        var output = new byte[input.Length];
        Span<byte> chain = stackalloc byte[ChainingUnitSize];
        Span<uint> keyData = stackalloc uint[32];
        GetKeyData(key, chain, keyData);
        DecryptCBC(input, output, chain, keyData);
        return output;
    }

    // The Delphi result is an AnsiString byte buffer, so carry arbitrary encrypted bytes
    // through .NET strings with a one-byte mapping instead of decoding them as ANSI text.
    public static string EncryptStrDes(string source, string key) =>
        Encoding.Latin1.GetString(EncryptDes(Ansi.GetBytes(source), Ansi.GetBytes(key)));

    public static string DecryptStrDes(string source, string key) =>
        Ansi.GetString(DecryptDes(Encoding.Latin1.GetBytes(source), Ansi.GetBytes(key)));

    public static string EncryStringHex(string source, string key)
    {
        try
        {
            byte[] encrypted = EncryptDes(Ansi.GetBytes(source), Ansi.GetBytes(key));
            return Convert.ToHexString(encrypted).ToLowerInvariant();
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string DecryStringHex(string hex, string key)
    {
        try
        {
            var decoded = new byte[hex.Length / 2];
            for (var i = 0; i < decoded.Length; i++)
            {
                var value = 0;
                foreach (var ch in hex.AsSpan(i * 2, 2))
                {
                    if (ch is >= '0' and <= '9') value = unchecked(value * 16 + ch - '0');
                    else if (ch is >= 'A' and <= 'F') value = unchecked(value * 16 + ch - 'A' + 10);
                    else if (ch is >= 'a' and <= 'f') value = unchecked(value * 16 + ch - 'a' + 10);
                }
                decoded[i] = unchecked((byte)value);
            }
            return Ansi.GetString(DecryptDes(decoded, Ansi.GetBytes(key)));
        }
        catch
        {
            return string.Empty;
        }
    }

    private static void ProcessCbc(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, ulong[] subkeys, bool decrypt)
    {
        ValidateBuffers(input, output, chain);
        var offset = 0;
        Span<byte> saved = stackalloc byte[ChainingUnitSize];
        while (input.Length - offset >= ChainingUnitSize)
        {
            input.Slice(offset, ChainingUnitSize).CopyTo(saved);
            if (decrypt)
            {
                saved.CopyTo(output.Slice(offset, ChainingUnitSize));
                TransformBlock(saved[..DesBlockSize], output.Slice(offset, DesBlockSize), subkeys, decrypt: true);
                for (var i = 0; i < ChainingUnitSize; i++)
                    output[offset + i] ^= chain[i];
                saved.CopyTo(chain);
            }
            else
            {
                for (var i = 0; i < ChainingUnitSize; i++)
                    saved[i] ^= chain[i];
                saved.CopyTo(output.Slice(offset, ChainingUnitSize));
                TransformBlock(output.Slice(offset, DesBlockSize), output.Slice(offset, DesBlockSize), subkeys, decrypt: false);
                output.Slice(offset, ChainingUnitSize).CopyTo(chain);
            }
            offset += ChainingUnitSize;
        }

        var remainder = input.Length - offset;
        if (remainder == 0) return;
        TransformBlock(chain[..DesBlockSize], chain[..DesBlockSize], subkeys, decrypt: false);
        for (var i = 0; i < remainder; i++)
            output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
    }

    private static void ProcessCbc3(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain, TripleKey key, bool decrypt)
    {
        ValidateBuffers(input, output, chain);
        var offset = 0;
        Span<byte> saved = stackalloc byte[ChainingUnitSize];
        while (input.Length - offset >= ChainingUnitSize)
        {
            input.Slice(offset, ChainingUnitSize).CopyTo(saved);
            if (decrypt)
            {
                saved.CopyTo(output.Slice(offset, ChainingUnitSize));
                DecryptBlock3(saved[..DesBlockSize], output.Slice(offset, DesBlockSize), key);
                for (var i = 0; i < ChainingUnitSize; i++) output[offset + i] ^= chain[i];
                saved.CopyTo(chain);
            }
            else
            {
                for (var i = 0; i < ChainingUnitSize; i++) saved[i] ^= chain[i];
                saved.CopyTo(output.Slice(offset, ChainingUnitSize));
                EncryptBlock3(output.Slice(offset, DesBlockSize), output.Slice(offset, DesBlockSize), key);
                output.Slice(offset, ChainingUnitSize).CopyTo(chain);
            }
            offset += ChainingUnitSize;
        }

        var remainder = input.Length - offset;
        if (remainder == 0) return;
        EncryptBlock3(chain[..DesBlockSize], chain[..DesBlockSize], key);
        for (var i = 0; i < remainder; i++) output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
    }

    private static void EncryptBlock3(ReadOnlySpan<byte> input, Span<byte> output, TripleKey key)
    {
        Span<byte> block = stackalloc byte[DesBlockSize];
        TransformBlock(input, block, key.First, decrypt: false);
        TransformBlock(block, block, key.Second, decrypt: true);
        TransformBlock(block, output, key.Third, decrypt: false);
    }

    private static void DecryptBlock3(ReadOnlySpan<byte> input, Span<byte> output, TripleKey key)
    {
        Span<byte> block = stackalloc byte[DesBlockSize];
        TransformBlock(input, block, key.Third, decrypt: true);
        TransformBlock(block, block, key.Second, decrypt: false);
        TransformBlock(block, output, key.First, decrypt: true);
    }

    private static void EncryptBlock(ReadOnlySpan<byte> input, Span<byte> output, ReadOnlySpan<byte> key) => TransformBlock(input, output, CreateSubkeys(key), decrypt: false);
    private static void DecryptBlock(ReadOnlySpan<byte> input, Span<byte> output, ReadOnlySpan<byte> key) => TransformBlock(input, output, CreateSubkeys(key), decrypt: true);

    private static void TransformBlock(ReadOnlySpan<byte> input, Span<byte> output, ulong[] subkeys, bool decrypt)
    {
        if (input.Length < DesBlockSize || output.Length < DesBlockSize) throw new ArgumentException("DES requires an eight-byte block.");
        var block = BinaryPrimitives.ReadUInt64BigEndian(input);
        var permuted = Permute(block, 64, InitialPermutation);
        var left = (uint)(permuted >> 32);
        var right = (uint)permuted;
        for (var round = 0; round < 16; round++)
        {
            var keyIndex = decrypt ? 15 - round : round;
            var next = left ^ Feistel(right, subkeys[keyIndex]);
            left = right;
            right = next;
        }
        var result = Permute(((ulong)right << 32) | left, 64, FinalPermutation);
        BinaryPrimitives.WriteUInt64BigEndian(output, result);
    }

    private static uint Feistel(uint right, ulong subkey)
    {
        var expanded = Permute(right, 32, Expansion) ^ subkey;
        uint substituted = 0;
        for (var box = 0; box < 8; box++)
        {
            var six = (int)((expanded >> (42 - box * 6)) & 0x3F);
            var row = ((six & 0x20) >> 4) | (six & 1);
            var column = (six >> 1) & 0x0F;
            substituted = (substituted << 4) | SBoxes[box][row * 16 + column];
        }
        return (uint)Permute(substituted, 32, PPermutation);
    }

    private static ulong[] CreateSubkeys(ReadOnlySpan<byte> key)
    {
        if (key.Length < DesBlockSize) throw new ArgumentException("DES key material must contain at least eight bytes.", nameof(key));
        var key64 = BinaryPrimitives.ReadUInt64BigEndian(key);
        var selected = Permute(key64, 64, PermutedChoice1);
        var c = (uint)((selected >> 28) & 0x0FFFFFFF);
        var d = (uint)(selected & 0x0FFFFFFF);
        var subkeys = new ulong[16];
        for (var round = 0; round < 16; round++)
        {
            var shift = Shifts[round];
            c = ((c << shift) | (c >> (28 - shift))) & 0x0FFFFFFF;
            d = ((d << shift) | (d >> (28 - shift))) & 0x0FFFFFFF;
            subkeys[round] = Permute(((ulong)c << 28) | d, 56, PermutedChoice2);
        }
        return subkeys;
    }

    private static ulong Permute(ulong value, int inputBits, int[] table)
    {
        ulong output = 0;
        foreach (var position in table)
            output = (output << 1) | ((value >> (inputBits - position)) & 1);
        return output;
    }

    private static void StoreKey(ReadOnlySpan<byte> key, Span<uint> keyData)
    {
        if (keyData.Length < 32) throw new ArgumentException("A DES schedule contains 32 uint values.", nameof(keyData));
        var subkeys = CreateSubkeys(key);
        for (var i = 0; i < subkeys.Length; i++)
        {
            keyData[i * 2] = (uint)subkeys[i];
            keyData[i * 2 + 1] = (uint)(subkeys[i] >> 32);
        }
    }

    private static ulong[] ReadSubkeys(ReadOnlySpan<uint> keyData)
    {
        if (keyData.Length < 32) throw new ArgumentException("A DES schedule contains 32 uint values.", nameof(keyData));
        var subkeys = new ulong[16];
        for (var i = 0; i < subkeys.Length; i++)
            subkeys[i] = ((ulong)keyData[i * 2 + 1] << 32) | keyData[i * 2];
        return subkeys;
    }

    private static TripleKey ReadTripleKey(ReadOnlySpan<uint> keyData)
    {
        if (keyData.Length < 96) throw new ArgumentException("CBC3 requires three DES schedules (96 uint values).", nameof(keyData));
        return new TripleKey(ReadSubkeys(keyData[..32]), ReadSubkeys(keyData.Slice(32, 32)), ReadSubkeys(keyData.Slice(64, 32)));
    }

    private static void ValidateChain(Span<byte> chain)
    {
        if (chain.Length < ChainingUnitSize) throw new ArgumentException("The CBC chain must contain at least 20 bytes.", nameof(chain));
    }

    private static void ValidateBuffers(ReadOnlySpan<byte> input, Span<byte> output, Span<byte> chain)
    {
        if (output.Length < input.Length) throw new ArgumentException("The output span is shorter than the input.", nameof(output));
        ValidateChain(chain);
    }

    private readonly record struct TripleKey(ulong[] First, ulong[] Second, ulong[] Third);
}
