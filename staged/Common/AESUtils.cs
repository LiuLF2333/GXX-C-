using System;
using System.Security.Cryptography;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Key sizes supported by the original AESUtils unit.
/// </summary>
public enum TAESKeySizeType
{
    ks_128bit = 0,
    ks_192bit = 1,
    ks_256bit = 2
}

/// <summary>
/// AES counter-mode routines ported from GameOfGeeM2\Common\AESUtils.pas.
/// This is the original unit's specific counter construction, not the standard
/// full-width CTR convention: the 16-byte counter starts at zero and increments
/// big-endian bytes 7 through 0 only. Data is XORed with AES(counter), with no
/// padding and with a partial final block supported.
/// </summary>
public static class AESUtils
{
    private const int BlockSize = 16;

    /// <summary>
    /// Encrypts <paramref name="bufLen"/> bytes using the original unit's AES-CTR
    /// construction. The key is truncated or zero-padded to the selected AES key
    /// size, matching AESContextInit in the Delphi source.
    /// </summary>
    public static void AESEncrypt(
        byte[] keyBuf,
        int keyBufLen,
        byte[] inBuf,
        byte[] outBuf,
        int bufLen,
        TAESKeySizeType keySize = TAESKeySizeType.ks_128bit)
    {
        Transform(keyBuf, keyBufLen, inBuf, outBuf, bufLen, keySize);
    }

    /// <summary>
    /// Decrypts <paramref name="bufLen"/> bytes using AES-CTR. CTR encryption and
    /// decryption are the same XOR transform in the Delphi implementation.
    /// </summary>
    public static void AESDecrypt(
        byte[] keyBuf,
        int keyBufLen,
        byte[] inBuf,
        byte[] outBuf,
        int bufLen,
        TAESKeySizeType keySize = TAESKeySizeType.ks_128bit)
    {
        Transform(keyBuf, keyBufLen, inBuf, outBuf, bufLen, keySize);
    }

    private static void Transform(
        byte[] keyBuf,
        int keyBufLen,
        byte[] inBuf,
        byte[] outBuf,
        int bufLen,
        TAESKeySizeType keySize)
    {
        ArgumentNullException.ThrowIfNull(keyBuf);
        ArgumentNullException.ThrowIfNull(inBuf);
        ArgumentNullException.ThrowIfNull(outBuf);

        int keyLength = keySize switch
        {
            TAESKeySizeType.ks_128bit => 16,
            TAESKeySizeType.ks_192bit => 24,
            TAESKeySizeType.ks_256bit => 32,
            _ => throw new ArgumentOutOfRangeException(nameof(keySize), keySize, "Unsupported AES key size."),
        };

        if ((uint)keyBufLen > (uint)keyBuf.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(keyBufLen));
        }

        if (bufLen < 0 || bufLen > inBuf.Length || bufLen > outBuf.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bufLen));
        }

        // AESContextInit zero-fills the key schedule before copying the available
        // key bytes, so short keys are zero-padded instead of being key-derived.
        byte[] key = new byte[keyLength];
        Buffer.BlockCopy(keyBuf, 0, key, 0, Math.Min(keyBufLen, keyLength));

        using Aes aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        aes.Key = key;

        Span<byte> counter = stackalloc byte[BlockSize];
        Span<byte> keyStream = stackalloc byte[BlockSize];
        counter.Clear();

        int offset = 0;
        while (offset < bufLen)
        {
            aes.EncryptEcb(counter, keyStream, PaddingMode.None);

            int blockLength = Math.Min(BlockSize, bufLen - offset);
            for (int i = 0; i < blockLength; i++)
            {
                outBuf[offset + i] = (byte)(inBuf[offset + i] ^ keyStream[i]);
            }

            offset += blockLength;

            // The Delphi routine increments only after complete blocks. Its
            // carry starts at byte 7 and runs toward byte 0; bytes 8..15 stay 0.
            if (blockLength == BlockSize)
            {
                for (int i = 7; i >= 0; i--)
                {
                    counter[i]++;
                    if (counter[i] != 0)
                    {
                        break;
                    }
                }
            }
        }

        CryptographicOperations.ZeroMemory(key);
        CryptographicOperations.ZeroMemory(counter);
        CryptographicOperations.ZeroMemory(keyStream);
    }
}
