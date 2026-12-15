using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>
/// Byte-level compatibility helpers from Delphi uMicroProto.pas. This class does not
/// own sockets. Delphi records are serialized explicitly as packed little-endian bytes.
/// .NET zlib framing is interoperable with the client; the compressed deflate stream may
/// differ byte-for-byte from the Delphi zlib 1.2.3 implementation when generating fresh data.
/// </summary>
public static class MicroProto
{
    public const uint MICRO_SOCKET_FLAG = 0xBBDDEE11;
    public const ushort CM_SOCKETCONNECT = 1000;
    public const ushort CM_CHECKCODE_RECV = 1001;
    public const ushort CM_UPDATEBUFFER = 1002;
    public const ushort CM_HEARTBEAT = 1003;
    public const ushort CM_CLEAR_MSG = 1004;
    public const ushort WM_CONNECT_RET = 5000;
    public const ushort WM_CHECK_CODE = 5001;
    public const ushort WM_UPDATE_STOP = 5002;
    public const ushort WM_DATA = 5003;
    public const ushort WM_COMPDATA = 5004;
    public const int MICRO_HEADER_SIZE = 20;
    private const uint CacheCrcSeed = 0x24399977;
    private const int MaxWzlImages = 20_000_000;

    public enum TMicroDataType : byte
    {
        mdtFileWav = 0,
        mdtFileMap = 1,
        mdtFileOther = 2,
        mdtImagePak = 3,
        mdtImageWzl = 4,
        mdtIndexPak = 5,
        mdtIndexWzl = 6
    }

    public enum TMicroServeKind
    {
        mskCompData,
        mskData,
        mskStop
    }

    /// <summary>20-byte packed client request header.</summary>
    public readonly record struct TMicroClientHeader(
        uint MsgFlag, uint RequestID, ushort Ident, TMicroDataType DataType,
        byte Param, int Index, uint DataLen)
    {
        public byte[] ToBytes()
        {
            byte[] bytes = new byte[MICRO_HEADER_SIZE];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), MsgFlag);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), RequestID);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), Ident);
            bytes[10] = (byte)DataType;
            bytes[11] = Param;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), Index);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), DataLen);
            return bytes;
        }

        public static TMicroClientHeader FromBytes(ReadOnlySpan<byte> bytes)
        {
            RequireHeader(bytes);
            return new TMicroClientHeader(
                BinaryPrimitives.ReadUInt32LittleEndian(bytes),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
                (TMicroDataType)bytes[10], bytes[11],
                BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]));
        }
    }

    /// <summary>20-byte packed server response header.</summary>
    public readonly record struct TMicroServerHeader(
        uint MsgFlag, uint RequestID, ushort Ident, ushort Param, uint DataCrc, int DataLen)
    {
        public byte[] ToBytes()
        {
            byte[] bytes = new byte[MICRO_HEADER_SIZE];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), MsgFlag);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), RequestID);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), Ident);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), Param);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), DataCrc);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), DataLen);
            return bytes;
        }

        public static TMicroServerHeader FromBytes(ReadOnlySpan<byte> bytes)
        {
            RequireHeader(bytes);
            return new TMicroServerHeader(
                BinaryPrimitives.ReadUInt32LittleEndian(bytes),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[10..]),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]),
                BinaryPrimitives.ReadInt32LittleEndian(bytes[16..]));
        }
    }

    public static uint MicroCrc32(ReadOnlySpan<byte> data) => CheckUnit.Crc32(data);

    /// <summary>
    /// Calculates the two WM_CHECK_CODE response words using the client's original
    /// decimal ANSI text and salt bytes 20,40,50 / 11,22,14.
    /// </summary>
    public static void MicroCheckCodeHashes(uint requestId, uint dataCrc, out uint hash1, out uint hash2)
    {
        byte[] first = Join([20, 40, 50], Encoding.ASCII.GetBytes(requestId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        byte[] second = Join([11, 22, 14], Encoding.ASCII.GetBytes(dataCrc.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        unchecked
        {
            uint h = 0xAAAAAAAA;
            for (int i = 0; i < first.Length; i++)
            {
                uint c = first[i];
                if (((i + 1) & 1) == 0)
                    h ^= (h << 7) ^ c ^ (h >> 3);
                else
                    h ^= ~((h << 13) ^ c ^ (h >> 5));
            }
            hash1 = h;

            h = 0;
            foreach (byte c in second)
            {
                h = (h << 4) + c;
                uint temp = h & 0xF0000000;
                if (temp != 0) h ^= temp >> 24;
                h &= ~temp;
            }
            hash2 = h;
        }
    }

    /// <summary>zlib compression used by the original service. Empty input maps to empty output.</summary>
    public static byte[] MicroCompress(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return Array.Empty<byte>();
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            compressor.Write(data);
        return output.ToArray();
    }

    /// <summary>
    /// Reads a source .cache payload (9-byte metadata prefix followed by zlib bytes).
    /// As in the Delphi code, an absent/empty source skips source CRC verification.
    /// </summary>
    public static bool MicroCachedPayload(string sourceFile, out byte[] payload)
    {
        payload = Array.Empty<byte>();
        string cacheFile = sourceFile + ".cache";
        if (!File.Exists(cacheFile)) return false;
        byte[] cache = File.ReadAllBytes(cacheFile);
        if (cache.Length < 12) return false; // Delphi reads a 12-byte header before seeking to byte 9.

        if (File.Exists(sourceFile))
        {
            byte[] source = File.ReadAllBytes(sourceFile);
            if (source.Length > 0 && BinaryPrimitives.ReadUInt32LittleEndian(cache) != CacheCrcOf(source))
                return false;
        }

        payload = cache.AsSpan(9).ToArray();
        return payload.Length > 0;
    }

    public static bool MicroServeWholeFile(string sourceFile, out TMicroServeKind kind,
        out byte[] body, out string reason)
    {
        kind = TMicroServeKind.mskStop;
        body = Array.Empty<byte>();
        reason = string.Empty;
        if (!File.Exists(sourceFile))
        {
            reason = "资源不存在";
            return false;
        }

        if (MicroCachedPayload(sourceFile, out body))
        {
            kind = TMicroServeKind.mskCompData;
            return true;
        }

        byte[] raw = File.ReadAllBytes(sourceFile);
        body = MicroCompress(raw);
        if (body.Length > 0)
        {
            kind = TMicroServeKind.mskCompData;
            return true;
        }

        body = raw;
        kind = TMicroServeKind.mskData;
        return true;
    }

    public static bool MicroPakIndexPayload(string pakFile, out byte[] payload, out string reason)
    {
        payload = Array.Empty<byte>();
        reason = string.Empty;
        string cacheFile = pakFile + ".cache";
        if (!File.Exists(cacheFile)) { reason = "没有缓存(索引在缓存里)"; return false; }
        byte[] cache = File.ReadAllBytes(cacheFile);
        if (cache.Length < 186) { reason = "缓存太短"; return false; }
        if (BinaryPrimitives.ReadUInt32LittleEndian(cache) != UPakPwd.PakSourceTag(pakFile))
        { reason = "缓存已过期"; return false; }
        payload = cache.AsSpan(8, 178).ToArray();
        return true;
    }

    public static bool MicroPakImagePayload(string pakFile, int index, out byte[] payload, out string reason)
    {
        payload = Array.Empty<byte>();
        reason = string.Empty;
        string cacheFile = pakFile + ".cache";
        if (!File.Exists(cacheFile)) { reason = "没有缓存"; return false; }
        byte[] cache = File.ReadAllBytes(cacheFile);
        if (cache.Length < 186) { reason = "缓存太短"; return false; }
        int count = BinaryPrimitives.ReadInt32LittleEndian(cache.AsSpan(8));
        if (index < 0 || index >= count) { reason = $"索引越界 {index}(共 {count} 张)"; return false; }
        long indexOffset = 186L + index * 4L;
        if (indexOffset + 4 > cache.Length) { reason = "缓存索引越界"; return false; }
        int recordOffset = BinaryPrimitives.ReadInt32LittleEndian(cache.AsSpan((int)indexOffset));
        if (recordOffset <= 0 || (long)recordOffset + 9 > cache.Length)
        { reason = $"空图片/记录偏移无效({recordOffset})"; return false; }
        int length = BinaryPrimitives.ReadInt32LittleEndian(cache.AsSpan(recordOffset + 1));
        if (length < 0 || (long)recordOffset + 9L + length > cache.Length)
        { reason = "记录长度越界"; return false; }
        payload = cache.AsSpan(recordOffset + 9, length).ToArray();
        return true;
    }

    public static bool MicroWzlIndexPayload(string wzlFile, out byte[] payload, out string reason)
    {
        payload = Array.Empty<byte>();
        if (!TryParseWzlIndex(wzlFile, out int count, out int[] offsets, out reason)) return false;
        payload = new byte[checked(4 + count * 4)];
        BinaryPrimitives.WriteInt32LittleEndian(payload, count);
        for (int i = 0; i < count; i++) BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4 + i * 4), offsets[i]);
        return true;
    }

    public static bool MicroWzlImagePayload(string wzlFile, int index, out byte[] payload, out string reason)
    {
        payload = Array.Empty<byte>();
        if (!TryParseWzlIndex(wzlFile, out int count, out int[] offsets, out reason)) return false;
        if (index < 0 || index >= count) { reason = $"索引越界 {index}(共 {count} 张)"; return false; }
        int start = offsets[index];
        if (!TryReadRange(wzlFile, start, 16, out byte[] header)) { reason = "读取图片头失败"; return false; }
        int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12));
        if (length < 0 || length > MaxWzlImages) { reason = $"图片长度异常({length})"; return false; }
        if (!TryReadRange(wzlFile, start, checked(16 + length), out payload))
        { reason = "读取图片数据失败"; return false; }
        return true;
    }

    public static string MicroDataTypeName(TMicroDataType type) => type switch
    {
        TMicroDataType.mdtFileWav => "Wav",
        TMicroDataType.mdtFileMap => "Map",
        TMicroDataType.mdtFileOther => "Other",
        TMicroDataType.mdtImagePak => "ImagePak",
        TMicroDataType.mdtImageWzl => "ImageWzl",
        TMicroDataType.mdtIndexPak => "IndexPak",
        TMicroDataType.mdtIndexWzl => "IndexWzl",
        _ => $"Unknown({(byte)type})"
    };

    public static string MicroIdentName(ushort ident) => ident switch
    {
        CM_SOCKETCONNECT => nameof(CM_SOCKETCONNECT),
        CM_CHECKCODE_RECV => nameof(CM_CHECKCODE_RECV),
        CM_UPDATEBUFFER => nameof(CM_UPDATEBUFFER),
        CM_HEARTBEAT => nameof(CM_HEARTBEAT),
        CM_CLEAR_MSG => nameof(CM_CLEAR_MSG),
        WM_CONNECT_RET => nameof(WM_CONNECT_RET),
        WM_CHECK_CODE => nameof(WM_CHECK_CODE),
        WM_UPDATE_STOP => nameof(WM_UPDATE_STOP),
        WM_DATA => nameof(WM_DATA),
        WM_COMPDATA => nameof(WM_COMPDATA),
        _ => $"UNKNOWN({ident})"
    };

    private static bool TryParseWzlIndex(string wzlFile, out int count, out int[] offsets, out string reason)
    {
        count = 0;
        offsets = Array.Empty<int>();
        reason = string.Empty;
        string wzxFile = Path.ChangeExtension(wzlFile, ".wzx");
        if (File.Exists(wzxFile))
        {
            byte[] data;
            try { data = File.ReadAllBytes(wzxFile); }
            catch (IOException) { reason = "读取 .wzx 失败"; return false; }
            if (data.Length < 45) { reason = $".wzx 太小({data.Length})"; return false; }
            int header = 0;
            if (data.Length >= 48)
            {
                int n = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(44));
                if (n >= 0 && n <= MaxWzlImages && 48L + n * 4L == data.Length) { header = 48; count = n; }
            }
            if (header == 0)
            {
                int n = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(41));
                if (n >= 0 && n <= MaxWzlImages && 45L + n * 4L == data.Length) { header = 45; count = n; }
            }
            if (header == 0) { reason = $".wzx 布局不符(文件 {data.Length} 字节)"; return false; }
            offsets = new int[count];
            for (int i = 0; i < count; i++) offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(header + i * 4));
            return true;
        }

        if (!File.Exists(wzlFile)) { reason = "数据文件不存在"; return false; }
        long fileLength = new FileInfo(wzlFile).Length;
        if (!TryReadRange(wzlFile, 0, 48, out byte[] headerBytes)) { reason = "读取 .wzl 头失败"; return false; }
        int embeddedCount = BinaryPrimitives.ReadInt32LittleEndian(headerBytes.AsSpan(44));
        if (embeddedCount <= 0 || embeddedCount > MaxWzlImages)
        { reason = $"内嵌索引数异常({embeddedCount})"; return false; }
        if (64L + embeddedCount * 4L > fileLength)
        { reason = $"内嵌索引越界({embeddedCount} 项 / 文件 {fileLength})"; return false; }
        if (!TryReadRange(wzlFile, 64, checked(embeddedCount * 4), out byte[] indexBytes))
        { reason = "读取内嵌索引失败"; return false; }
        count = embeddedCount;
        offsets = new int[count];
        for (int i = 0; i < count; i++) offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(indexBytes.AsSpan(i * 4));
        return true;
    }

    private static bool TryReadRange(string fileName, long offset, int length, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (offset < 0 || length < 0 || !File.Exists(fileName)) return false;
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (offset > stream.Length || offset + length > stream.Length) return false;
            bytes = new byte[length];
            stream.Position = offset;
            int read = 0;
            while (read < length)
            {
                int n = stream.Read(bytes, read, length - read);
                if (n == 0) { bytes = Array.Empty<byte>(); return false; }
                read += n;
            }
            return true;
        }
        catch (IOException) { bytes = Array.Empty<byte>(); return false; }
        catch (UnauthorizedAccessException) { bytes = Array.Empty<byte>(); return false; }
    }

    private static uint CacheCrcOf(ReadOnlySpan<byte> bytes)
    {
        uint crc = CacheCrcSeed;
        foreach (byte b in bytes) crc = (crc >> 8) ^ CacheCrcTable[(crc ^ b) & 0xFF];
        return crc ^ 0xFFFFFFFF;
    }

    private static readonly uint[] CacheCrcTable = BuildCacheCrcTable();
    private static uint[] BuildCacheCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint value = n;
            for (int k = 0; k < 8; k++) value = (value & 1) != 0 ? (value >> 1) ^ 0xEDB88320 : value >> 1;
            table[n] = value;
        }
        return table;
    }

    private static byte[] Join(ReadOnlySpan<byte> prefix, ReadOnlySpan<byte> suffix)
    {
        byte[] result = new byte[prefix.Length + suffix.Length];
        prefix.CopyTo(result);
        suffix.CopyTo(result.AsSpan(prefix.Length));
        return result;
    }

    private static void RequireHeader(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < MICRO_HEADER_SIZE) throw new ArgumentException("Micro protocol header must be 20 bytes.", nameof(bytes));
    }
}
