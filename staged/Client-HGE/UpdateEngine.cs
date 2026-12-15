using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Wire and payload-extraction slice ported from Client-HGE/UpdateEngine.pas.
/// It contains the packed 20-byte headers, frame buffering, custom CRC/check-code,
/// zlib decompression, and file payload dispatch. The Delphi auto-update worker,
/// request queues/timeouts, socket reconnect loop, Pak/Wzl image-index/cache lifecycle,
/// texture invalidation, and sound-engine writes remain outside this slice; a host must
/// provide transport and archive/audio extraction behavior explicitly. Actual ordinary
/// file writes are available only through an explicit root-confined file-store adapter.
/// This unit contains no installer, registry, or client-process mutation logic; any such
/// behavior in the surrounding client startup/update flow is not ported here.
/// </summary>
public static class UpdateEngineProtocol
{
    public const uint UpdateSocketFlag = 0xBBDDEE11;
    public const ushort CmSocketConnect = 1000;
    public const ushort CmCheckCodeRecv = 1001;
    public const ushort CmUpdateBuffer = 1002;
    public const ushort CmHeartbeat = 1003;
    public const ushort CmClearMsg = 1004;
    public const ushort WmConnectRet = 5000;
    public const ushort WmCheckCode = 5001;
    public const ushort WmUpdateStop = 5002;
    public const ushort WmData = 5003;
    public const ushort WmCompData = 5004;
    public const int ServerHeaderSize = 20;
    public const int ClientHeaderSize = 20;

    /// <summary>
    /// Delphi's enum values are zero based and stored in one byte inside this packed record.
    /// </summary>
    public enum UpdateDataType : byte
    {
        FileWav = 0,
        FileMap = 1,
        FileOther = 2,
        ImagePak = 3,
        ImageWzl = 4,
        IndexPak = 5,
        IndexWzl = 6
    }

    public readonly record struct ServerHeader(
        uint MsgFlag, uint RequestId, ushort Ident, ushort Param, uint DataCrc, int DataLength)
    {
        public byte[] ToBytes()
        {
            byte[] bytes = new byte[ServerHeaderSize];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), MsgFlag);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), RequestId);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), Ident);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), Param);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), DataCrc);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), DataLength);
            return bytes;
        }

        public static ServerHeader FromBytes(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < ServerHeaderSize) throw new ArgumentException("Server header requires 20 bytes.", nameof(bytes));
            return new ServerHeader(
                BinaryPrimitives.ReadUInt32LittleEndian(bytes),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[10..]),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]),
                BinaryPrimitives.ReadInt32LittleEndian(bytes[16..]));
        }
    }

    public readonly record struct ClientHeader(
        uint MsgFlag, uint RequestId, ushort Ident, UpdateDataType DataType,
        byte Param, int Index, uint DataLength)
    {
        public byte[] ToBytes()
        {
            byte[] bytes = new byte[ClientHeaderSize];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), MsgFlag);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), RequestId);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), Ident);
            bytes[10] = (byte)DataType;
            bytes[11] = Param;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), Index);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), DataLength);
            return bytes;
        }

        public static ClientHeader FromBytes(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < ClientHeaderSize) throw new ArgumentException("Client header requires 20 bytes.", nameof(bytes));
            return new ClientHeader(
                BinaryPrimitives.ReadUInt32LittleEndian(bytes),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
                (UpdateDataType)bytes[10], bytes[11],
                BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]),
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]));
        }
    }

    public readonly record struct ServerFrame(ServerHeader Header, byte[] Payload);

    public enum FrameReadStatus
    {
        NeedMoreData,
        Frame,
        RejectedBadFlag,
        RejectedChecksum
    }

    /// <summary>
    /// Builds a client-to-server packet. Delphi leaves a few fields uninitialized for
    /// heartbeat/connect/clear packets; this managed builder writes deterministic zeros.
    /// </summary>
    public static byte[] BuildClientFrame(ClientHeader header, ReadOnlySpan<byte> payload = default)
    {
        if (header.MsgFlag != UpdateSocketFlag)
            throw new ArgumentException("Client frame must use the update socket marker.", nameof(header));
        if (header.DataLength != (uint)payload.Length)
            throw new ArgumentException("Header data length must match payload length.", nameof(header));

        byte[] frame = new byte[checked(ClientHeaderSize + payload.Length)];
        header.ToBytes().CopyTo(frame, 0);
        payload.CopyTo(frame.AsSpan(ClientHeaderSize));
        return frame;
    }

    public static byte[] BuildConnectFrame(string password, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(password);
        byte[] passwordBytes = (ansiEncoding ?? DefaultAnsiEncoding()).GetBytes(password);
        var header = new ClientHeader(UpdateSocketFlag, 0, CmSocketConnect, UpdateDataType.FileWav,
            0, 0, checked((uint)passwordBytes.Length));
        return BuildClientFrame(header, passwordBytes);
    }

    public static byte[] BuildUpdateRequestFrame(uint requestId, UpdateDataType dataType,
        int index, string fileName, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        byte[] nameBytes = (ansiEncoding ?? DefaultAnsiEncoding()).GetBytes(fileName);
        // TClientRequest.FileName is string[255], so Delphi truncates to at most 255
        // encoded bytes before the frame is sent.
        if (nameBytes.Length > 255)
            Array.Resize(ref nameBytes, 255);
        var header = new ClientHeader(UpdateSocketFlag, requestId, CmUpdateBuffer,
            dataType, 0, index, checked((uint)nameBytes.Length));
        return BuildClientFrame(header, nameBytes);
    }

    public static byte[] BuildControlFrame(ushort ident)
    {
        if (ident is not (CmHeartbeat or CmClearMsg))
            throw new ArgumentOutOfRangeException(nameof(ident), "Only heartbeat and clear are zero-payload control messages.");
        return BuildClientFrame(new ClientHeader(UpdateSocketFlag, 0, ident,
            UpdateDataType.FileWav, 0, 0, 0));
    }

    public static byte[] BuildCheckCodeResponse(uint requestId, uint dataCrc)
    {
        ComputeCheckCodeHashes(requestId, dataCrc, out uint hash1, out uint hash2);
        return BuildClientFrame(new ClientHeader(UpdateSocketFlag, hash1, CmCheckCodeRecv,
            UpdateDataType.FileWav, 0, unchecked((int)hash2), 0));
    }

    /// <summary>Matches UpdateEngine's custom two-hash WM_CHECK_CODE response.</summary>
    public static void ComputeCheckCodeHashes(uint requestId, uint dataCrc, out uint hash1, out uint hash2)
    {
        byte[] first = Encoding.ASCII.GetBytes("\x14\x28\x32" + requestId.ToString(CultureInfo.InvariantCulture));
        byte[] second = Encoding.ASCII.GetBytes("\x0B\x16\x0E" + dataCrc.ToString(CultureInfo.InvariantCulture));

        unchecked
        {
            uint current = 0xAAAAAAAA;
            for (int i = 0; i < first.Length; i++)
            {
                uint ch = first[i];
                if (((i + 1) & 1) == 0)
                    current ^= (current << 7) ^ ch ^ (current >> 3);
                else
                    current ^= ~((current << 13) ^ ch ^ (current >> 5));
            }
            hash1 = current;

            current = 0;
            foreach (byte ch in second)
            {
                current = (current << 4) + ch;
                uint temp = current & 0xF0000000;
                if (temp != 0) current ^= temp >> 24;
                current &= ~temp;
            }
            hash2 = current;
        }
    }

    private static Encoding DefaultAnsiEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding((int)GetACP(), EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
            }
            catch { }
        }
        return Encoding.Latin1;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>
/// Accumulates arbitrary TCP chunks and returns complete server frames. It preserves
/// remaining frames after a successful parse. As in Delphi, a bad marker clears all
/// buffered bytes; a checksum failure consumes only that one frame. Check-code frames
/// skip the body CRC check, also matching the source.
/// </summary>
public sealed class UpdateFrameAccumulator
{
    private readonly object _gate = new();
    private readonly MemoryStream _buffer = new();
    private readonly int _maxPayloadBytes;

    public UpdateFrameAccumulator(int maxPayloadBytes = 64 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPayloadBytes);
        _maxPayloadBytes = maxPayloadBytes;
    }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        lock (_gate) _buffer.Write(bytes);
    }

    public UpdateEngineProtocol.FrameReadStatus TryRead(out UpdateEngineProtocol.ServerFrame frame)
    {
        lock (_gate)
        {
            frame = default;
            ReadOnlySpan<byte> bytes = _buffer.GetBuffer().AsSpan(0, checked((int)_buffer.Length));
            if (bytes.Length < UpdateEngineProtocol.ServerHeaderSize)
                return UpdateEngineProtocol.FrameReadStatus.NeedMoreData;

            var header = UpdateEngineProtocol.ServerHeader.FromBytes(bytes);
            if (header.DataLength < 0 || header.DataLength > _maxPayloadBytes)
                throw new InvalidDataException($"Invalid update payload size {header.DataLength}.");

            int frameSize = checked(UpdateEngineProtocol.ServerHeaderSize + header.DataLength);
            if (bytes.Length < frameSize)
                return UpdateEngineProtocol.FrameReadStatus.NeedMoreData;

            if (header.MsgFlag != UpdateEngineProtocol.UpdateSocketFlag)
            {
                _buffer.SetLength(0);
                _buffer.Position = 0;
                return UpdateEngineProtocol.FrameReadStatus.RejectedBadFlag;
            }

            ReadOnlySpan<byte> payload = bytes.Slice(UpdateEngineProtocol.ServerHeaderSize, header.DataLength);
            Consume(frameSize);
            if (header.Ident != UpdateEngineProtocol.WmCheckCode &&
                header.DataLength > 0 && CheckUnit.Crc32(payload) != header.DataCrc)
                return UpdateEngineProtocol.FrameReadStatus.RejectedChecksum;

            frame = new UpdateEngineProtocol.ServerFrame(header, payload.ToArray());
            return UpdateEngineProtocol.FrameReadStatus.Frame;
        }
    }

    private void Consume(int count)
    {
        int remaining = checked((int)_buffer.Length - count);
        if (remaining > 0)
            Buffer.BlockCopy(_buffer.GetBuffer(), count, _buffer.GetBuffer(), 0, remaining);
        _buffer.SetLength(remaining);
        _buffer.Position = remaining;
    }
}

/// <summary>Reads one complete server frame from a possibly short-reading network stream.</summary>
public sealed class UpdateNetworkFrameReader
{
    private readonly Stream _stream;
    private readonly int _maxPayloadBytes;

    public UpdateNetworkFrameReader(Stream stream, int maxPayloadBytes = 64 * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("Stream must be readable.", nameof(stream));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPayloadBytes);
        _stream = stream;
        _maxPayloadBytes = maxPayloadBytes;
    }

    public async ValueTask<UpdateEngineProtocol.ServerFrame?> ReadNextAsync(CancellationToken cancellationToken = default)
    {
        byte[] headerBytes = new byte[UpdateEngineProtocol.ServerHeaderSize];
        if (!await ReadExactlyOrEofAsync(headerBytes, allowCleanEof: true, cancellationToken).ConfigureAwait(false))
            return null;

        var header = UpdateEngineProtocol.ServerHeader.FromBytes(headerBytes);
        if (header.MsgFlag != UpdateEngineProtocol.UpdateSocketFlag)
            throw new InvalidDataException("Invalid update server message marker.");
        if (header.DataLength < 0 || header.DataLength > _maxPayloadBytes)
            throw new InvalidDataException($"Invalid update payload size {header.DataLength}.");

        byte[] payload = new byte[header.DataLength];
        if (payload.Length > 0)
            _ = await ReadExactlyOrEofAsync(payload, allowCleanEof: false, cancellationToken).ConfigureAwait(false);

        if (header.Ident != UpdateEngineProtocol.WmCheckCode && payload.Length > 0 &&
            CheckUnit.Crc32(payload) != header.DataCrc)
            throw new InvalidDataException("Update payload checksum mismatch.");
        return new UpdateEngineProtocol.ServerFrame(header, payload);
    }

    private async ValueTask<bool> ReadExactlyOrEofAsync(Memory<byte> destination, bool allowCleanEof,
        CancellationToken cancellationToken)
    {
        int offset = 0;
        while (offset < destination.Length)
        {
            int read = await _stream.ReadAsync(destination[offset..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                if (allowCleanEof && offset == 0) return false;
                throw new EndOfStreamException("Connection ended inside an update frame.");
            }
            offset += read;
        }
        return true;
    }
}

public interface IUpdatePayloadSink
{
    /// <summary>Writes/replaces a complete ordinary resource file.</summary>
    void SaveOther(string fileName, Stream data);
    /// <summary>Delegates WAV decoding/storage to the client's sound adapter.</summary>
    void SaveWav(string fileName, int index, Stream data);
    /// <summary>Delegates map bytes or indexed map updates to the caller.</summary>
    void SaveMap(string fileName, int mapPosition, Stream data);
}

/// <summary>
/// Root-confined ordinary file writer. Map and sound handlers remain injectable because
/// the original delegates map offsets and WAV placement into client-specific storage.
/// </summary>
public sealed class FileSystemUpdatePayloadSink : IUpdatePayloadSink
{
    private readonly string _root;
    private readonly Action<string, int, Stream> _saveWav;
    private readonly Action<string, int, Stream>? _saveMap;

    public FileSystemUpdatePayloadSink(string root, Action<string, int, Stream> saveWav,
        Action<string, int, Stream>? saveMap = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(saveWav);
        _root = Path.GetFullPath(root);
        _saveWav = saveWav;
        _saveMap = saveMap;
    }

    public void SaveOther(string fileName, Stream data) => WriteFile(fileName, data);

    public void SaveWav(string fileName, int index, Stream data) => _saveWav(fileName, index, data);

    public void SaveMap(string fileName, int mapPosition, Stream data)
    {
        if (_saveMap is not null)
            _saveMap(fileName, mapPosition, data);
        else
            WriteFile(fileName, data);
    }

    private void WriteFile(string fileName, Stream data)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(data);
        string fullPath = Path.GetFullPath(Path.Combine(_root, fileName));
        string rootWithSeparator = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Update file path escapes the configured root.");

        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        using var target = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        data.CopyTo(target);
    }
}

/// <summary>
/// Decompresses WM_COMPDATA zlib bodies and dispatches ordinary file payloads through
/// an injected sink. Pak/Wzl image and index updates require engine state and are not
/// implemented here; call sites must use their matching archive adapter.
/// </summary>
public static class UpdatePayloadExtractor
{
    public static byte[] DecodePayload(UpdateEngineProtocol.ServerFrame frame, int maxExpandedBytes = 256 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExpandedBytes);
        if (frame.Header.Ident == UpdateEngineProtocol.WmData)
        {
            if (frame.Payload.Length > maxExpandedBytes)
                throw new InvalidDataException("Update payload exceeds expanded-size limit.");
            return frame.Payload.ToArray();
        }
        if (frame.Header.Ident != UpdateEngineProtocol.WmCompData)
            throw new ArgumentOutOfRangeException(nameof(frame), "Only data and compressed-data frames contain extractable files.");

        using var input = new MemoryStream(frame.Payload, writable: false);
        using var inflater = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        byte[] buffer = new byte[81920];
        while (true)
        {
            int read = inflater.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            if (output.Length + read > maxExpandedBytes)
                throw new InvalidDataException("Decompressed update payload exceeds expanded-size limit.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    public static void ExtractFile(UpdateEngineProtocol.ServerFrame frame,
        UpdateEngineProtocol.UpdateDataType type, string fileName, int index,
        IUpdatePayloadSink sink, int maxExpandedBytes = 256 * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(sink);
        byte[] payload = DecodePayload(frame, maxExpandedBytes);
        using var stream = new MemoryStream(payload, writable: false);
        switch (type)
        {
            case UpdateEngineProtocol.UpdateDataType.FileWav:
                sink.SaveWav(fileName, index, stream);
                break;
            case UpdateEngineProtocol.UpdateDataType.FileMap:
                sink.SaveMap(fileName, index, stream);
                break;
            case UpdateEngineProtocol.UpdateDataType.FileOther:
                sink.SaveOther(fileName, stream);
                break;
            default:
                throw new NotSupportedException("Pak/Wzl image and index extraction requires the unported archive-engine lifecycle.");
        }
    }
}
