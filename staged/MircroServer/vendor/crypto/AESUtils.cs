using System;
using System.Security.Cryptography;

namespace GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto;

/// <summary>The AES key size selected by the original Delphi API.</summary>
public enum AesKeySizeType
{
    Ks128Bit = 0,
    Ks192Bit = 1,
    Ks256Bit = 2,
}

/// <summary>
/// Port of the AES-CTR routines from the original AESUtils.pas unit.
/// The original routine zero-fills short keys, truncates long keys, starts
/// with an all-zero counter, increments counter bytes 7..0 as a big-endian
/// 64-bit value, and leaves bytes 8..15 of the counter unchanged.
/// </summary>
public static class AESUtils
{
    /// <summary>Encrypts with the legacy AES-CTR counter convention.</summary>
    public static void AESEncrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> input,
        Span<byte> output,
        AesKeySizeType keySize = AesKeySizeType.Ks128Bit) =>
        Transform(key, input, output, keySize);

    /// <summary>Decrypts with the legacy AES-CTR counter convention.</summary>
    public static void AESDecrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> input,
        Span<byte> output,
        AesKeySizeType keySize = AesKeySizeType.Ks128Bit) =>
        Transform(key, input, output, keySize);

    /// <summary>
    /// Array-based overload matching the pointer/length shape of the Delphi API.
    /// Only the first <paramref name="keyLength"/> bytes of <paramref name="keyBuf"/>
    /// are considered; the selected AES key is then zero-padded or truncated.
    /// </summary>
    public static void AESEncrypt(
        byte[] keyBuf,
        int keyLength,
        byte[] inBuf,
        int inOffset,
        byte[] outBuf,
        int outOffset,
        int bufLength,
        AesKeySizeType keySize = AesKeySizeType.Ks128Bit) =>
        TransformArrays(keyBuf, keyLength, inBuf, inOffset, outBuf, outOffset, bufLength, keySize);

    /// <inheritdoc cref="AESEncrypt(byte[], int, byte[], int, byte[], int, int, AesKeySizeType)"/>
    public static void AESDecrypt(
        byte[] keyBuf,
        int keyLength,
        byte[] inBuf,
        int inOffset,
        byte[] outBuf,
        int outOffset,
        int bufLength,
        AesKeySizeType keySize = AesKeySizeType.Ks128Bit) =>
        TransformArrays(keyBuf, keyLength, inBuf, inOffset, outBuf, outOffset, bufLength, keySize);

    private static void TransformArrays(
        byte[] keyBuf,
        int keyLength,
        byte[] inBuf,
        int inOffset,
        byte[] outBuf,
        int outOffset,
        int bufLength,
        AesKeySizeType keySize)
    {
        ArgumentNullException.ThrowIfNull(keyBuf);
        ArgumentNullException.ThrowIfNull(inBuf);
        ArgumentNullException.ThrowIfNull(outBuf);
        ArgumentOutOfRangeException.ThrowIfNegative(keyLength);
        ArgumentOutOfRangeException.ThrowIfNegative(inOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(outOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(bufLength);

        if (keyLength > keyBuf.Length)
            throw new ArgumentException("Key length exceeds the key buffer.", nameof(keyLength));
        if (inOffset > inBuf.Length - bufLength)
            throw new ArgumentException("Input range exceeds the input buffer.", nameof(bufLength));
        if (outOffset > outBuf.Length - bufLength)
            throw new ArgumentException("Output range exceeds the output buffer.", nameof(bufLength));

        Transform(keyBuf.AsSpan(0, keyLength), inBuf.AsSpan(inOffset, bufLength),
            outBuf.AsSpan(outOffset, bufLength), keySize);
    }

    private static void Transform(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> input,
        Span<byte> output,
        AesKeySizeType keySize)
    {
        int keyLength = keySize switch
        {
            AesKeySizeType.Ks128Bit => 16,
            AesKeySizeType.Ks192Bit => 24,
            AesKeySizeType.Ks256Bit => 32,
            _ => throw new ArgumentOutOfRangeException(nameof(keySize)),
        };

        if (output.Length < input.Length)
            throw new ArgumentException("The output buffer is shorter than the input.", nameof(output));

        Span<byte> aesKey = stackalloc byte[32];
        aesKey[..keyLength].Clear();
        key[..Math.Min(key.Length, keyLength)].CopyTo(aesKey);

        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        aes.KeySize = keyLength * 8;
        aes.Key = aesKey[..keyLength].ToArray();

        Span<byte> counter = stackalloc byte[16];
        Span<byte> keyStream = stackalloc byte[16];
        counter.Clear();

        int offset = 0;
        while (offset < input.Length)
        {
            aes.EncryptEcb(counter, keyStream, PaddingMode.None);
            int blockLength = Math.Min(16, input.Length - offset);
            for (int i = 0; i < blockLength; i++)
                output[offset + i] = (byte)(input[offset + i] ^ keyStream[i]);

            offset += blockLength;
            if (blockLength == 16)
                IncrementLegacyCounter(counter);
        }
    }

    private static void IncrementLegacyCounter(Span<byte> counter)
    {
        // The Delphi code increments Block[7] first and carries toward Block[0].
        for (int index = 7; index >= 0; index--)
        {
            counter[index]++;
            if (counter[index] != 0)
                break;
        }
    }
}
