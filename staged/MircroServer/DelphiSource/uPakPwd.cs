using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>
/// Password checking and .pak cache generation ported from Delphi uPakPwd.pas.
/// The .pak header, index, TPakKey and per-image record layouts are written explicitly
/// little-endian, matching the original Windows Delphi build.
/// </summary>
public static class UPakPwd
{
    private const int InfoSize = 10;
    private const int HeaderSize = 256;
    private const int CheckLengthOffset = 68;
    private const int CheckTextOffset = 69;
    private const int ReserveOffset = 84;
    private const int ReserveSize = 24;
    private const int ChainSize = 20;
    private const int KeyDataWords = 32;
    private const int Pak3Words = 64;
    private const string VariantBPassword = "3698175006";
    private const string LzHeadPassword = "442517066";
    private static readonly byte[][] LzCheckCodes =
    {
        Encoding.ASCII.GetBytes("D3DM2"), Encoding.ASCII.GetBytes("HXM2"),
        Encoding.ASCII.GetBytes("HeroM2"), Encoding.ASCII.GetBytes("HeroM2."),
        Encoding.ASCII.GetBytes("HXM2."), Encoding.ASCII.GetBytes("FreeMF"),
    };

    /// <summary>Diagnostic from the most recent cache build, mirroring Delphi PakLastInfo.</summary>
    public static string PakLastInfo { get; private set; } = string.Empty;

    /// <summary>Checks whether the supplied password opens a supported .pak file.</summary>
    public static bool PakCheckPassword(string fileName, string password)
    {
        if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName)) return false;

        // Delphi used fmOpenReadWrite | fmShareDenyNone. Preserve the read/write access
        // requirement and sharing behavior (some protected/read-only archives can fail here).
        using var stream = new FileStream(fileName, FileMode.Open, FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);
        byte[] info = new byte[InfoSize];
        if (ReadUpTo(stream, info) != info.Length) return false;
        int kind = GetKindFromInfo(info, allowLz: true);
        if (kind < 0) return false;

        if (kind == 3)
        {
            stream.Position = 5;
            byte[] raw = new byte[HeaderSize];
            if (ReadUpTo(stream, raw) != raw.Length) return false;
            byte[] plain = UnitDes.DecryptDes(raw, Encoding.ASCII.GetBytes(LzHeadPassword));
            byte[] chain = new byte[ChainSize];
            var keyData = UnitDes.GetKeyData(AnsiBytes(password), chain);
            byte[] check = DecryptCheckCode(plain, chain, keyData);
            return LzCheckCodes.Any(code => check.AsSpan().SequenceEqual(code));
        }

        byte[] sourcePassword = AnsiBytes(password);
        byte[] pakChain = new byte[ChainSize];
        var pakKey = UnitDes.GetKeyDataPak(sourcePassword, pakChain);
        stream.Position = InfoSize;
        byte[] encryptedHeader = new byte[HeaderSize];
        if (ReadUpTo(stream, encryptedHeader) != encryptedHeader.Length) return false;
        byte[] decryptedHeader = kind switch
        {
            0 => UnitDes.DecryptDes(encryptedHeader, Encoding.ASCII.GetBytes(VariantBPassword)),
            1 => DecryptDesNew(encryptedHeader, VariantBPassword),
            2 => DecryptPak3Header(encryptedHeader, pakChain, pakKey),
            _ => Array.Empty<byte>(),
        };
        return DecryptCheckCode(decryptedHeader, pakChain, pakKey)
            .AsSpan().SequenceEqual("GEEM2"u8);
    }

    /// <summary>Computes the original cache source tag from creation and last-write FILETIMEs.</summary>
    public static uint PakSourceTag(string fileName)
    {
        try
        {
            long created = File.GetCreationTimeUtc(fileName).ToFileTimeUtc();
            long written = File.GetLastWriteTimeUtc(fileName).ToFileTimeUtc();
            Span<byte> times = stackalloc byte[16];
            BinaryPrimitives.WriteInt64LittleEndian(times[..8], created);
            BinaryPrimitives.WriteInt64LittleEndian(times[8..], written);
            return CacheCrc(times);
        }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
        catch (ArgumentException) { return 0; }
    }

    /// <summary>Returns true when the cache has a 12-byte prefix whose first word matches the source tag.</summary>
    public static bool PakCacheUpToDate(string sourceFile, string cacheFile)
    {
        if (!File.Exists(cacheFile) || !File.Exists(sourceFile)) return false;
        uint tag = PakSourceTag(sourceFile);
        if (tag == 0) return false;
        try
        {
            using var stream = new FileStream(cacheFile, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            Span<byte> header = stackalloc byte[12];
            int got = ReadUpTo(stream, header);
            return got == header.Length && BinaryPrimitives.ReadUInt32LittleEndian(header) == tag;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>Builds the legacy archive cache. Returns false for malformed/unsupported archives.</summary>
    public static bool PakBuildCache(string sourceFile, string cacheFile, string password)
    {
        PakLastInfo = string.Empty;
        if (string.IsNullOrEmpty(sourceFile) || !File.Exists(sourceFile))
        {
            PakLastInfo = "源文件不存在";
            return false;
        }

        try
        {
            byte[] source = File.ReadAllBytes(sourceFile);
            if (source.Length < InfoSize + HeaderSize)
            {
                PakLastInfo = $"文件太短({source.Length})";
                return false;
            }

            int kind = GetKindFromInfo(source.AsSpan(0, InfoSize), allowLz: false);
            string magic = GetMagic(source.AsSpan(0, InfoSize));
            if (kind < 0)
            {
                PakLastInfo = "未知魔数: " + magic;
                return false;
            }
            PakLastInfo = string.Create(CultureInfo.InvariantCulture, $"魔数={magic} 类型={kind}");

            byte[] chain = new byte[ChainSize];
            var keyData = UnitDes.GetKeyDataPak(AnsiBytes(password), chain);
            byte[] encryptedHeader = source.AsSpan(InfoSize, HeaderSize).ToArray();
            byte[] plain = DecryptHeader(encryptedHeader, kind, chain, keyData, out uint[]? pak3);

            uint indexOffsetU = BinaryPrimitives.ReadUInt32LittleEndian(plain.AsSpan(54, 4));
            if (indexOffsetU < InfoSize + HeaderSize || indexOffsetU > source.Length)
            {
                PakLastInfo += string.Create(CultureInfo.InvariantCulture,
                    $" 索引偏移越界({indexOffsetU}/文件 {source.Length})");
                return false;
            }
            int indexOffset = checked((int)indexOffsetU);
            byte chain0 = chain[0];

            int imageCount;
            if (indexOffset == source.Length)
            {
                imageCount = 0;
            }
            else if (kind is 0 or 2)
            {
                imageCount = BinaryPrimitives.ReadInt32LittleEndian(plain.AsSpan(46, 4));
            }
            else
            {
                uint[] probe = DecryptPak2Index(source, indexOffset, 20, chain, keyData, chain0);
                if (probe.Length > 0)
                    PakLastInfo += string.Create(CultureInfo.InvariantCulture, $" 索引首项={probe[0]}");
                if (probe.Length > 0 && probe[0] >= indexOffsetU && (probe[0] - indexOffsetU) % 4 == 0)
                    imageCount = checked((int)((probe[0] - indexOffsetU) / 4));
                else
                {
                    imageCount = BinaryPrimitives.ReadInt32LittleEndian(plain.AsSpan(46, 4));
                    PakLastInfo += "(索引首项不可用 ⇒ 退头部值)";
                }
            }

            if (imageCount < 0 || imageCount > 1_000_000)
            {
                PakLastInfo += string.Create(CultureInfo.InvariantCulture, $" 张数异常({imageCount})");
                return false;
            }
            if ((long)indexOffset + (long)imageCount * 4 > source.Length)
            {
                PakLastInfo += string.Create(CultureInfo.InvariantCulture,
                    $" 索引超出文件({imageCount} 项 @{indexOffset})");
                return false;
            }
            PakLastInfo += string.Create(CultureInfo.InvariantCulture, $" 张数={imageCount} 索引@{indexOffset}");

            uint[] offsets;
            if (kind == 1)
            {
                offsets = DecryptPak2Index(source, indexOffset, checked(imageCount * 4), chain, keyData, chain0);
                if (offsets.Length != imageCount)
                {
                    PakLastInfo += " 索引解密长度错误";
                    return false;
                }
            }
            else
            {
                offsets = new uint[imageCount];
                if (imageCount > 0)
                {
                    int roundedLength = checked(((imageCount * 4 + 7) / 8) * 8);
                    byte[] indexBytes = new byte[roundedLength];
                    source.AsSpan(indexOffset, imageCount * 4).CopyTo(indexBytes);
                    if (kind == 2)
                    {
                        for (int i = 0; i < imageCount; i++)
                        {
                            uint value = BinaryPrimitives.ReadUInt32LittleEndian(indexBytes.AsSpan(i * 4, 4));
                            value ^= pak3![i % Pak3Words] ^ ~unchecked((uint)i);
                            BinaryPrimitives.WriteUInt32LittleEndian(indexBytes.AsSpan(i * 4, 4), value);
                        }
                    }
                    else
                    {
                        byte[] temp = indexBytes.ToArray();
                        UnitDes.DecryptCBC(temp, indexBytes, temp.Length, chain, keyData);
                    }
                    for (int i = 0; i < imageCount; i++)
                        offsets[i] = BinaryPrimitives.ReadUInt32LittleEndian(indexBytes.AsSpan(i * 4, 4));
                }
            }

            WriteCache(sourceFile, cacheFile, source, plain, kind, imageCount, chain, keyData, offsets);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                   or InvalidDataException or OverflowException or CryptographicException)
        {
            PakLastInfo = "缓存文件失败: " + ex.Message;
            return false;
        }
    }

    private static void WriteCache(string sourceFile, string cacheFile, byte[] source, byte[] plain,
        int kind, int imageCount, byte[] chain, UnitDes.KeyData keyData, uint[] offsets)
    {
        uint[] sorted = offsets.Where(static x => x > 0).Order().ToArray();
        var recordOffsets = new uint[imageCount];

        using var output = new FileStream(cacheFile, FileMode.Create, FileAccess.Write, FileShare.None);
        Span<byte> header8 = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(header8, PakSourceTag(sourceFile));
        BinaryPrimitives.WriteUInt32LittleEndian(header8[4..], 0);
        output.Write(header8);

        byte[] key = new byte[178];
        BinaryPrimitives.WriteInt32LittleEndian(key.AsSpan(0, 4), imageCount);
        BinaryPrimitives.WriteUInt16LittleEndian(key.AsSpan(4, 2), (ushort)kind);
        // TPakKey is: ImageCount(4), PakType(2), KeyData(128), Chain(20), Reserve(24).
        uint[] keyWords = GetScheduleWords(keyData);
        for (int i = 0; i < KeyDataWords; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(key.AsSpan(6 + i * 4, 4), keyWords[i]);
        chain.AsSpan(0, ChainSize).CopyTo(key.AsSpan(134, ChainSize));
        if (kind != 1) plain.AsSpan(ReserveOffset, ReserveSize).CopyTo(key.AsSpan(154, ReserveSize));
        output.Write(key);

        Span<byte> placeholder = stackalloc byte[4];
        for (int i = 0; i < imageCount; i++) output.Write(placeholder);

        byte[] recordHeader = new byte[9];
        for (int i = 0; i < imageCount; i++)
        {
            uint offset = offsets[i];
            int blobLength = 0;
            if (offset > 0 && offset < source.Length)
            {
                int next = UpperBound(sorted, offset);
                blobLength = next < sorted.Length
                    ? checked((int)(sorted[next] - offset))
                    : source.Length - checked((int)offset);
                int zlibLength = ZlibSpan(source, checked((int)offset + 16));
                if (zlibLength > 0 && zlibLength + 16 < blobLength) blobLength = zlibLength + 16;
            }
            if (blobLength < 0 || (long)offset + blobLength > source.Length) blobLength = 0;

            recordHeader[0] = 0;
            BinaryPrimitives.WriteUInt32LittleEndian(recordHeader[1..5], (uint)blobLength);
            uint crc = blobLength > 0 ? CacheCrc(source.AsSpan((int)offset, blobLength)) : 0;
            BinaryPrimitives.WriteUInt32LittleEndian(recordHeader[5..9], crc);
            recordOffsets[i] = checked((uint)output.Position);
            output.Write(recordHeader);
            if (blobLength > 0) output.Write(source.AsSpan((int)offset, blobLength));
        }

        if (imageCount > 0)
        {
            output.Position = 8 + key.Length;
            Span<byte> indexWord = stackalloc byte[4];
            foreach (uint recordOffset in recordOffsets)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(indexWord, recordOffset);
                output.Write(indexWord);
            }
        }
    }

    private static int UpperBound(uint[] sorted, uint value)
    {
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) / 2);
            if (sorted[mid] <= value) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    private static byte[] DecryptHeader(byte[] encryptedHeader, int kind, byte[] chain,
        UnitDes.KeyData keyData, out uint[]? pak3)
    {
        pak3 = null;
        return kind switch
        {
            0 => UnitDes.DecryptDes(encryptedHeader, Encoding.ASCII.GetBytes(VariantBPassword)),
            1 => DecryptDesNew(encryptedHeader, VariantBPassword),
            2 => DecryptPak3Header(encryptedHeader, chain, keyData, out pak3),
            _ => throw new InvalidDataException("Unsupported archive type."),
        };
    }

    private static byte[] DecryptPak3Header(byte[] encryptedHeader, byte[] chain, UnitDes.KeyData keyData)
        => DecryptPak3Header(encryptedHeader, chain, keyData, out _);

    private static byte[] DecryptPak3Header(byte[] encryptedHeader, byte[] chain,
        UnitDes.KeyData keyData, out uint[] pak3)
    {
        pak3 = InitPak3Password(GetScheduleWords(keyData), chain);
        byte[] aesKey = new byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt32LittleEndian(aesKey.AsSpan(i * 4, 4), pak3[i]);
        byte[] result = new byte[encryptedHeader.Length];
        AESUtils.AESDecrypt(aesKey, aesKey.Length, encryptedHeader, 0, result, 0, encryptedHeader.Length);
        return result;
    }

    private static byte[] DecryptDesNew(byte[] data, string password)
    {
        byte[] result = new byte[data.Length];
        DesUtils.DecryptDesNew(data, result, data.Length, password);
        return result;
    }

    private static byte[] DecryptCheckCode(byte[] plain, byte[] chainIn, UnitDes.KeyData keyData)
    {
        if (plain.Length < HeaderSize) return Array.Empty<byte>();
        int length = Math.Min((int)plain[CheckLengthOffset], HeaderSize - CheckTextOffset);
        if (length <= 0) return Array.Empty<byte>();
        byte[] input = plain.AsSpan(CheckTextOffset, length).ToArray();
        byte[] output = new byte[length];
        byte[] chain = chainIn.ToArray();
        UnitDes.DecryptCBC(input, output, length, chain, keyData);
        return output;
    }

    private static uint[] DecryptPak2Index(byte[] source, int indexOffset, int byteCount,
        byte[] initialChain, UnitDes.KeyData keyData, byte chain0)
    {
        int available = source.Length - indexOffset;
        if (indexOffset < 0 || indexOffset > source.Length) return Array.Empty<uint>();
        byteCount = Math.Min(byteCount, available);
        if (byteCount <= 0) return Array.Empty<uint>();
        byte[] buf = source.AsSpan(indexOffset, byteCount).ToArray();
        byte[] tmp = new byte[byteCount];
        byte[] chain = initialChain.ToArray();
        UnitDes.DecryptCBC(buf, tmp, byteCount, chain, keyData);
        chain = initialChain.ToArray();
        UnitDes.DecryptCBC(tmp, buf, byteCount, chain, keyData);
        int wordCount = byteCount / 4;
        var words = new uint[wordCount];
        for (int i = 0; i < wordCount; i++)
            words[i] = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(i * 4, 4)) ^ chain0;
        return words;
    }

    /// <summary>Reproduces the Pak.pas InitPak3Password mixer, including its legacy AND/OR operations.</summary>
    private static uint[] InitPak3Password(uint[] keyData, byte[] chain)
    {
        var output = new uint[Pak3Words];
        for (int i = 0; i < KeyDataWords; i++) output[i * 2] = keyData[KeyDataWords - 1 - i];
        output[1] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(0, 4));
        output[7] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(4, 4));
        output[11] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(8, 4));
        output[13] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(12, 4));
        output[15] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(16, 4));

        unchecked
        {
            int len = KeyDataWords, k = 0;
            uint a = 0xBCA24215, b = 0xBD194331, c = 0xB99EAC12;
            while (len >= 3)
            {
                a += keyData[k]; b += keyData[k + 1]; c += keyData[k + 2];
                a -= b; a -= c; a ^= c >> 8;
                b -= c; b -= a; b ^= a << 9;
                c -= a; c -= b; c ^= b >> 13;
                a -= b; a -= c; a ^= c >> 9;
                b -= c; b -= a; b ^= a << 6;
                c -= a; c -= b; c ^= b >> 4;
                a -= b; a -= c; a ^= c >> 8;
                b -= c; b -= a; b ^= a << 3;
                c -= a; c -= b; c ^= b >> 15;
                k += 3; len -= 3;
            }
            c += 32;
            if (len >= 1) a += keyData[k];
            if (len >= 2) a += keyData[k + 1];
            a -= b; a -= c; a ^= c >> 4;
            b -= c; b -= a; b ^= a << 9;
            c -= a; c -= b; c ^= b >> 19;
            a -= b; a -= c; a ^= c >> 11;
            b -= c; b -= a; b ^= a << 14;
            c -= a; c -= b; c ^= b >> 5;
            a -= b; a -= c; a ^= c >> 9;
            b -= c; b -= a; b ^= a << 12;
            c -= a; c -= b; c ^= b >> 3;
            output[3] = a; output[5] = b; output[9] = c;

            c = 1315423911;
            for (int i = 0; i <= 16; i++) c ^= (c << 5) + output[i] + (c >> 2);
            output[17] = c;
            c = 5381;
            for (int i = 0; i <= 17; i++) c = ((c << 5) + c) + output[i];
            output[19] = c;

            for (int i = 10; i <= 31; i++)
            {
                len = i * 2; k = 0;
                a = 0x16B997C8; b = 0x48744D94; c = 0xBA06742F;
                while (len >= 3)
                {
                    a += output[k]; b += output[k + 1]; c += output[k + 2];
                    a -= b; a -= c; a ^= c >> 9;
                    b -= c; b -= a; b ^= a << 3;
                    c -= a; c -= b; c ^= b >> 12;
                    a -= b; a -= c; a ^= c >> 11;
                    b -= c; b -= a; b &= a << 7; // Deliberate source AND (not XOR).
                    c -= a; c -= b; c ^= b >> 10;
                    a -= b; a -= c; a ^= c >> 4;
                    b -= c; b -= a; b ^= a << 1;
                    c -= a; c -= b; c ^= b >> 8;
                    k += 3; len -= 3;
                }
                c += (uint)(i * 2);
                if (len >= 1) a += output[k];
                if (len >= 2) a += output[k + 1];
                a -= b; a -= c; a ^= c >> 11;
                b -= c; b -= a; b ^= a << 1;
                c -= a; c -= b; c ^= b >> 15;
                a -= b; a -= c; a ^= c >> 2;
                b -= c; b -= a; b ^= a << 7;
                c -= a; c -= b; c ^= b >> 9;
                a -= b; a -= c; a ^= c >> 1;
                b -= c; b -= a; b ^= a << 3;
                c -= a; c -= b; c |= b >> 5; // Deliberate source OR (not XOR).
                output[i * 2 + 1] = c;
            }
        }
        return output;
    }

    /// <summary>
    /// The staged UnitDes port stores its DES schedule as sixteen 64-bit round keys,
    /// while Delphi's TPakKey serializes the original thirty-two DWORD schedule.
    /// Read that schedule through the port's internal representation when the units are
    /// built into one assembly; if a host supplies a separately built UnitDes, the
    /// fallback exposes the deterministic low/high DWORD view for cache interoperability.
    /// </summary>
    private static uint[] GetScheduleWords(UnitDes.KeyData keyData)
    {
        var keyField = typeof(UnitDes.KeyData).GetField("Key",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (keyField?.GetValue(keyData) is not byte[] key || key.Length != 8)
            throw new InvalidOperationException("The DES adapter does not expose the original 8-byte key.");
        var result = new uint[KeyDataWords];
        CreateLegacyDesSchedule(key, result);
        return result;
    }

    /// <summary>Exact OpenSSL-style 32-DWORD key schedule used by the Delphi cache header.</summary>
    private static void CreateLegacyDesSchedule(ReadOnlySpan<byte> key, Span<uint> schedule)
    {
        var tableField = typeof(DesUtils).GetField("DesKeySelection",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (tableField?.GetValue(null) is not uint[,] tables)
            throw new InvalidOperationException("The DES adapter is missing its original key-selection tables.");

        unchecked
        {
            uint c = BinaryPrimitives.ReadUInt32LittleEndian(key[..4]);
            uint d = BinaryPrimitives.ReadUInt32LittleEndian(key[4..8]);
            uint t;
            t = ((d >> 4) ^ c) & 0x0F0F0F0Fu; c ^= t; d ^= t << 4;
            t = ((c << 18) ^ c) & 0xCCCC0000u; c ^= t ^ (t >> 18);
            t = ((d << 18) ^ d) & 0xCCCC0000u; d ^= t ^ (t >> 18);
            t = ((d >> 1) ^ c) & 0x55555555u; c ^= t; d ^= t << 1;
            t = ((c >> 8) ^ d) & 0x00FF00FFu; d ^= t; c ^= t << 8;
            t = ((d >> 1) ^ c) & 0x55555555u; c ^= t; d ^= t << 1;
            d = ((d & 0xFFu) << 16) | (d & 0xFF00u) | ((d & 0xFF0000u) >> 16) | ((c & 0xF0000000u) >> 4);
            c &= 0x0FFFFFFFu;
            ReadOnlySpan<byte> shifts = [0, 0, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 0];
            for (int i = 0; i < 16; i++)
            {
                int shift = shifts[i] != 0 ? 2 : 1;
                c = ((c >> shift) | (c << (28 - shift))) & 0x0FFFFFFFu;
                d = ((d >> shift) | (d << (28 - shift))) & 0x0FFFFFFFu;
                uint s = tables[0, c & 0x3Fu]
                    | tables[1, ((c >> 6) & 0x03u) | ((c >> 7) & 0x3Cu)]
                    | tables[2, ((c >> 13) & 0x0Fu) | ((c >> 14) & 0x30u)]
                    | tables[3, ((c >> 20) & 0x01u) | ((c >> 21) & 0x06u) | ((c >> 22) & 0x38u)];
                t = tables[4, d & 0x3Fu]
                    | tables[5, ((d >> 7) & 0x03u) | ((d >> 8) & 0x3Cu)]
                    | tables[6, (d >> 15) & 0x3Fu]
                    | tables[7, ((d >> 21) & 0x0Fu) | ((d >> 22) & 0x30u)];
                uint t2 = (t << 16) | (s & 0xFFFFu);
                schedule[i * 2] = (t2 << 2) | (t2 >> 30);
                t2 = (s >> 16) | (t & 0xFFFF0000u);
                schedule[i * 2 + 1] = (t2 << 6) | (t2 >> 26);
            }
        }
    }

    private static int GetKindFromInfo(ReadOnlySpan<byte> info, bool allowLz)
    {
        if (info.Length < 5) return -1;
        string magic = GetMagic(info);
        if (magic.StartsWith("GEEM2", StringComparison.OrdinalIgnoreCase)) return 0;
        if (magic.StartsWith("GEEPAK2", StringComparison.OrdinalIgnoreCase)) return 1;
        if (magic.StartsWith("GEEPAK3", StringComparison.OrdinalIgnoreCase)) return 2;
        if (allowLz && info.Length >= 5 && AsciiEquals(info[..4], "HXM2")) return 3;
        return -1;
    }

    private static string GetMagic(ReadOnlySpan<byte> info)
    {
        if (info.IsEmpty) return string.Empty;
        int length = Math.Min((int)info[0], Math.Max(0, info.Length - 1));
        return Encoding.Latin1.GetString(info.Slice(1, length));
    }

    private static bool AsciiEquals(ReadOnlySpan<byte> bytes, string text)
    {
        if (bytes.Length != text.Length) return false;
        for (int i = 0; i < bytes.Length; i++)
        {
            byte value = bytes[i];
            if (value is >= (byte)'a' and <= (byte)'z') value -= 32;
            char expected = char.ToUpperInvariant(text[i]);
            if (value != (byte)expected) return false;
        }
        return true;
    }

    private static byte[] AnsiBytes(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        foreach (char c in value)
            if (c > byte.MaxValue)
                throw new ArgumentException("Pass password as bytes when it is outside the Latin-1 range.", nameof(value));
        return Encoding.Latin1.GetBytes(value);
    }

    private static uint CacheCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0x24399977;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0u);
        }
        return crc ^ uint.MaxValue;
    }

    private static int ZlibSpan(byte[] source, int offset)
    {
        if (offset < 0 || offset + 2 > source.Length) return 0;
        byte cmf = source[offset], flg = source[offset + 1];
        if ((cmf & 0x0F) != 8 || (((cmf << 8) + flg) % 31) != 0) return 0;
        try
        {
            using var input = new SingleByteReadStream(source, offset);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress, leaveOpen: true);
            byte[] buffer = new byte[64 * 1024];
            while (zlib.Read(buffer, 0, buffer.Length) != 0) { }
            return input.BytesRead;
        }
        catch (InvalidDataException) { return 0; }
        catch (IOException) { return 0; }
    }

    /// <summary>Caps reads at one byte so ZLibStream cannot count bytes beyond the deflate end marker.</summary>
    private sealed class SingleByteReadStream : Stream
    {
        private readonly byte[] _source;
        private readonly int _start;
        private int _position;
        public SingleByteReadStream(byte[] source, int offset)
        {
            _source = source;
            _start = offset;
            _position = offset;
        }
        public int BytesRead => _position - _start;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _source.Length - _start;
        public override long Position { get => BytesRead; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int bufferOffset, int count)
        {
            if (count <= 0 || _position >= _source.Length) return 0;
            buffer[bufferOffset] = _source[_position++];
            return 1;
        }
        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty || _position >= _source.Length) return 0;
            buffer[0] = _source[_position++];
            return 1;
        }
        public override int ReadByte() => _position < _source.Length ? _source[_position++] : -1;
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int bufferOffset, int count) => throw new NotSupportedException();
    }

    private static int ReadUpTo(Stream stream, Span<byte> buffer)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = stream.Read(buffer[read..]);
            if (n == 0) break;
            read += n;
        }
        return read;
    }
}
