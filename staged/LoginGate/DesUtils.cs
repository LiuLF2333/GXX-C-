using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// C# port of LoginGate's legacy DesUtils unit. The unit uses DES-CBC-like
/// chaining over 20-byte records: the DES primitive transforms the first
/// eight bytes, while XOR chaining covers the full record.
/// </summary>
public static class DesUtils
{
    private const int RecordSize = 20;
    private const int DesBlockSize = 8;

    /// <summary>Encrypts <paramref name="size"/> bytes using the legacy format.</summary>
    public static void EncryptDes_New(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
        => Transform(input, output, size, key, decrypt: false);

    /// <summary>Decrypts <paramref name="size"/> bytes using the legacy format.</summary>
    public static void DecryptDes_New(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
        => Transform(input, output, size, key, decrypt: true);

    /// <summary>Returns an encrypted copy of the entire input.</summary>
    public static byte[] EncryptDes_New(ReadOnlySpan<byte> input, string key)
    {
        var output = new byte[input.Length];
        EncryptDes_New(input, output, input.Length, key);
        return output;
    }

    /// <summary>Returns a decrypted copy of the entire input.</summary>
    public static byte[] DecryptDes_New(ReadOnlySpan<byte> input, string key)
    {
        var output = new byte[input.Length];
        DecryptDes_New(input, output, input.Length, key);
        return output;
    }

    private static void Transform(ReadOnlySpan<byte> input, Span<byte> output, int size, string key, bool decrypt)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (size < 0 || size > input.Length || size > output.Length)
            throw new ArgumentOutOfRangeException(nameof(size));

        // The Delphi API accepts untyped pointers and permits in-place operation.
        // Snapshot the requested bytes so overlapping spans retain that behavior.
        var source = input[..size].ToArray();
        var destination = output[..size];
        var desKey = DeriveDesKey(key);

#pragma warning disable SYSLIB0021 // DES is required for compatibility with the legacy wire/file format.
        using var des = DES.Create();
#pragma warning restore SYSLIB0021
        des.Mode = CipherMode.ECB;
        des.Padding = PaddingMode.None;
        des.Key = desKey;
        using var encryptor = des.CreateEncryptor();
        using var decryptor = des.CreateDecryptor();

        Span<byte> chain = stackalloc byte[RecordSize];
        chain.Fill(0x8F);
        TransformDesBlock(encryptor, chain[..DesBlockSize]);

        var fullRecordBytes = size / RecordSize * RecordSize;
        for (var offset = 0; offset < fullRecordBytes; offset += RecordSize)
        {
            var ciphertext = new byte[RecordSize];
            source.AsSpan(offset, RecordSize).CopyTo(destination[offset..]);

            if (!decrypt)
            {
                Xor(destination.Slice(offset, RecordSize), chain);
                TransformDesBlock(encryptor, destination.Slice(offset, DesBlockSize));
                destination.Slice(offset, RecordSize).CopyTo(ciphertext);
                ciphertext.CopyTo(chain);
            }
            else
            {
                destination.Slice(offset, RecordSize).CopyTo(ciphertext);
                TransformDesBlock(decryptor, destination.Slice(offset, DesBlockSize));
                Xor(destination.Slice(offset, RecordSize), chain);
                ciphertext.CopyTo(chain);
            }
        }

        var remainder = size - fullRecordBytes;
        if (remainder != 0)
        {
            TransformDesBlock(encryptor, chain[..DesBlockSize]);
            for (var i = 0; i < remainder; i++)
                destination[fullRecordBytes + i] = (byte)(source[fullRecordBytes + i] ^ chain[i]);
        }

        CryptographicOperations.ZeroMemory(desKey);
        CryptographicOperations.ZeroMemory(source);
        CryptographicOperations.ZeroMemory(chain);
    }

    private static void TransformDesBlock(ICryptoTransform transform, Span<byte> block)
    {
        // TransformBlock requires arrays; retain the legacy in-place operation.
        var input = block.ToArray();
        var output = new byte[DesBlockSize];
        if (transform.TransformBlock(input, 0, DesBlockSize, output, 0) != DesBlockSize)
            throw new CryptographicException("The DES provider did not transform a complete block.");
        output.CopyTo(block);
        CryptographicOperations.ZeroMemory(input);
        CryptographicOperations.ZeroMemory(output);
    }

    private static void Xor(Span<byte> target, ReadOnlySpan<byte> mask)
    {
        for (var i = 0; i < target.Length; i++)
            target[i] ^= mask[i];
    }

    private static byte[] DeriveDesKey(string key)
    {
        uint keyA = 0;
        uint keyB = 0;

        if (key.Length != 0)
        {
            // Delphi's PByte(@Key[1]) walks the in-memory string bytes, but the
            // loop count is Length(Key). For Unicode Delphi strings this means
            // the first Length(Key) bytes of UTF-16LE storage.
            var utf16 = Encoding.Unicode.GetBytes(key);
            keyA = 0xDBC66688u ^ 0xFFFFFFFFu;
            for (var i = 0; i < key.Length; i++)
                keyA = CrcTable[(int)((keyA ^ utf16[i]) & 0xFF)] ^ (keyA >> 8);
            keyA ^= 0xFFFFFFFFu;
            CryptographicOperations.ZeroMemory(utf16);

            var chars = key.AsSpan();
            var length = chars.Length;
            var k = 0;
            uint a = 0x8F36793Fu;
            uint b = 0x2D175FC2u;
            uint c = 0xFE2D624Au;

            while (length >= 12)
            {
                a = unchecked(a + (uint)(chars[k] | chars[k + 1] << 8 | chars[k + 2] << 16 | chars[k + 3] << 24));
                b = unchecked(b + (uint)(chars[k + 5] | chars[k + 4] << 8 | chars[k + 6] << 16 | chars[k + 7] << 24));
                c = unchecked(c + (uint)(chars[k + 8] | chars[k + 9] << 8 | chars[k + 10] << 16 | chars[k + 11] << 24));
                Mix(ref a, ref b, ref c);
                k += 12;
                length -= 12;
            }

            c = unchecked(c + (uint)chars.Length);
            if (length >= 11) c = unchecked(c + ((uint)chars[k + 10] << 24));
            if (length >= 10) c = unchecked(c + ((uint)chars[k + 9] << 16));
            if (length >= 9) c = unchecked(c + ((uint)chars[k + 8] << 8));
            if (length >= 8) b = unchecked(b + ((uint)chars[k + 7] << 24));
            if (length >= 7) b = unchecked(b + ((uint)chars[k + 6] << 16));
            if (length >= 6) b = unchecked(b + ((uint)chars[k + 4] << 8));
            if (length >= 5) b = unchecked(b + chars[k + 5]);
            if (length >= 4) a = unchecked(a + ((uint)chars[k + 3] << 24));
            if (length >= 3) a = unchecked(a + ((uint)chars[k + 2] << 16));
            if (length >= 2) a = unchecked(a + ((uint)chars[k + 1] << 8));
            if (length >= 1) a = unchecked(a + chars[k]);
            Mix(ref a, ref b, ref c);

            keyB = c;
            keyA ^= keyB;
        }

        // The original passes @KeyB to DoInit; in its Delphi stack layout the
        // following DWORD is KeyA. Preserve that byte order for the DES key.
        var result = new byte[DesBlockSize];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), keyB);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), keyA);
        return result;
    }

    private static void Mix(ref uint a, ref uint b, ref uint c)
    {
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 13;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 8;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 11;
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 12;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 17;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 5;
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 3;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 10;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 15;
    }

    private static readonly uint[] CrcTable =
    {
        0x00000000,0x77073096,0xEE0E612C,0x990951BA,0x076DC419,0x706AF48F,0xE963A535,0x9E6495A3,
        0x0EDB8832,0x79DCB8A4,0xE0D5E91E,0x97D2D988,0x09B64C2B,0x7EB17CBD,0xE7B82D07,0x90BF1D91,
        0x1DB71064,0x6AB020F2,0xF3B97148,0x84BE41DE,0x1ADAD47D,0x6DDDE4EB,0xF4D4B551,0x83D385C7,
        0x136C9856,0x646BA8C0,0xFD62F97A,0x8A65C9EC,0x14015C4F,0x63066CD9,0xFA0F3D63,0x8D080DF5,
        0x3B6E20C8,0x4C69105E,0xD56041E4,0xA2677172,0x3C03E4D1,0x4B04D447,0xD20D85FD,0xA50AB56B,
        0x35B5A8FA,0x42B2986C,0xDBBBC9D6,0xACBCF940,0x32D86CE3,0x45DF5C75,0xDCD60DCF,0xABD13D59,
        0x26D930AC,0x51DE003A,0xC8D75180,0xBFD06116,0x21B4F4B5,0x56B3C423,0xCFBA9599,0xB8BDA50F,
        0x2802B89E,0x5F058808,0xC60CD9B2,0xB10BE924,0x2F6F7C87,0x58684C11,0xC1611DAB,0xB6662D3D,
        0x76DC4190,0x01DB7106,0x98D220BC,0xEFD5102A,0x71B18589,0x06B6B51F,0x9FBFE4A5,0xE8B8D433,
        0x7807C9A2,0x0F00F934,0x9609A88E,0xE10E9818,0x7F6A0DBB,0x086D3D2D,0x91646C97,0xE6635C01,
        0x6B6B51F4,0x1C6C6162,0x856530D8,0xF262004E,0x6C0695ED,0x1B01A57B,0x8208F4C1,0xF50FC457,
        0x65B0D9C6,0x12B7E950,0x8BBEB8EA,0xFCB9887C,0x62DD1DDF,0x15DA2D49,0x8CD37CF3,0xFBD44C65,
        0x4DB26158,0x3AB551CE,0xA3BC0074,0xD4BB30E2,0x4ADFA541,0x3DD895D7,0xA4D1C46D,0xD3D6F4FB,
        0x4369E96A,0x346ED9FC,0xAD678846,0xDA60B8D0,0x44042D73,0x33031DE5,0xAA0A4C5F,0xDD0D7CC9,
        0x5005713C,0x270241AA,0xBE0B1010,0xC90C2086,0x5768B525,0x206F85B3,0xB966D409,0xCE61E49F,
        0x5EDEF90E,0x29D9C998,0xB0D09822,0xC7D7A8B4,0x59B33D17,0x2EB40D81,0xB7BD5C3B,0xC0BA6CAD,
        0xEDB88320,0x9ABFB3B6,0x03B6E20C,0x74B1D29A,0xEAD54739,0x9DD277AF,0x04DB2615,0x73DC1683,
        0xE3630B12,0x94643B84,0x0D6D6A3E,0x7A6A5AA8,0xE40ECF0B,0x9309FF9D,0x0A00AE27,0x7D079EB1,
        0xF00F9344,0x8708A3D2,0x1E01F268,0x6906C2FE,0xF762575D,0x806567CB,0x196C3671,0x6E6B06E7,
        0xFED41B76,0x89D32BE0,0x10DA7A5A,0x67DD4ACC,0xF9B9DF6F,0x8EBEEFF9,0x17B7BE43,0x60B08ED5,
        0xD6D6A3E8,0xA1D1937E,0x38D8C2C4,0x4FDFF252,0xD1BB67F1,0xA6BC5767,0x3FB506DD,0x48B2364B,
        0xD80D2BDA,0xAF0A1B4C,0x36034AF6,0x41047A60,0xDF60EFC3,0xA867DF55,0x316E8EEF,0x4669BE79,
        0xCB61B38C,0xBC66831A,0x256FD2A0,0x5268E236,0xCC0C7795,0xBB0B4703,0x220216B9,0x5505262F,
        0xC5BA3BBE,0xB2BD0B28,0x2BB45A92,0x5CB36A04,0xC2D7FFA7,0xB5D0CF31,0x2CD99E8B,0x5BDEAE1D,
        0x9B64C2B0,0xEC63F226,0x756AA39C,0x026D930A,0x9C0906A9,0xEB0E363F,0x72076785,0x05005713,
        0x95BF4A82,0xE2B87A14,0x7BB12BAE,0x0CB61B38,0x92D28E9B,0xE5D5BE0D,0x7CDCEFB7,0x0BDBDF21,
        0x86D3D2D4,0xF1D4E242,0x68DDB3F8,0x1FDA836E,0x81BE16CD,0xF6B9265B,0x6FB077E1,0x18B74777,
        0x88085AE6,0xFF0F6A70,0x66063BCA,0x11010B5C,0x8F659EFF,0xF862AE69,0x616BFFD3,0x166CCF45,
        0xA00AE278,0xD70DD2EE,0x4E048354,0x3903B3C2,0xA7672661,0xD06016F7,0x4969474D,0x3E6E77DB,
        0xAED16A4A,0xD9D65ADC,0x40DF0B66,0x37D83BF0,0xA9BCAE53,0xDEBB9EC5,0x47B2CF7F,0x30B5FFE9,
        0xBDBDF21C,0xCABAC28A,0x53B39330,0x24B4A3A6,0xBAD03605,0xCDD70693,0x54DE5729,0x23D967BF,
        0xB3667A2E,0xC4614AB8,0x5D681B02,0x2A6F2B94,0xB40BBE37,0xC30C8EA1,0x5A05DF1B,0x2D02EF8D
    };
}
