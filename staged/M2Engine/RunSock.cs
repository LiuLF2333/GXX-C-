using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>The 20-byte Delphi TM2MsgHeader used between M2 and RunGate.</summary>
public readonly record struct RunGateMessageHeader(
    uint Code, int Socket, ushort GateSocketIndex, ushort Identifier, uint UserListIndex, int Length)
{
    public const int Size = 20;

    public byte[] Encode()
    {
        var bytes = new byte[Size];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Code);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), Socket);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), GateSocketIndex);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), Identifier);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), UserListIndex);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), Length);
        return bytes;
    }

    public static RunGateMessageHeader Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Size) throw new ArgumentException("A complete RunGate header is required.", nameof(bytes));
        return new RunGateMessageHeader(
            BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[10..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[16..]));
    }
}

/// <summary>Delphi TDefaultMessage: Int64 plus four little-endian Words (16 bytes).</summary>
public readonly record struct RunGateDefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series)
{
    public const int Size = 16;
    public byte[] Encode()
    {
        var bytes = new byte[Size];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), Param);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12), Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14), Series);
        return bytes;
    }

    public static RunGateDefaultMessage Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Size) throw new ArgumentException("A complete default message is required.", nameof(bytes));
        return new RunGateDefaultMessage(
            BinaryPrimitives.ReadInt64LittleEndian(bytes),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[14..]));
    }
}

public sealed record RunGateInboundFrame(RunGateMessageHeader Header, byte[] Body)
{
    /// <summary>When nLength is positive, the body starts with a TDefaultMessage.</summary>
    public bool IsCompressed => Header.Identifier == RunGateWireProtocol.CompressedMessageIdentifier &&
                                Header.Socket == unchecked((int)RunGateWireProtocol.RunGateCodeX);
    public RunGateDefaultMessage? DefaultMessage => !IsCompressed && Header.Length > 0 && Body.Length >= RunGateDefaultMessage.Size
        ? RunGateDefaultMessage.Decode(Body)
        : null;
    public ReadOnlyMemory<byte> Payload => !IsCompressed && Header.Length > 0 && Body.Length >= RunGateDefaultMessage.Size
        ? Body.AsMemory(RunGateDefaultMessage.Size)
        : Body;
}

/// <summary>
/// Actual gateway wire behavior from TSocketThread.Add and TRunSocket.ExecGateBuffers.
/// A negative nLength marks a raw body without TDefaultMessage; positive lengths include it.
/// </summary>
public static class RunGateWireProtocol
{
    public const uint RunGateCode = 0xAA55AA55;
    public const uint RunGateCodeX = 0xAA9AAA9A;
    public const ushort CompressedMessageIdentifier = 9;
    public const int MaxFrameSize = 0x7FFF;

    public static byte[] CreateOutgoingFrame(
        ushort identifier,
        int socket,
        ushort gateSocketIndex,
        uint userListIndex,
        RunGateDefaultMessage? message,
        ReadOnlySpan<byte> payload)
    {
        var bodyLength = checked((message is null ? 0 : RunGateDefaultMessage.Size) + payload.Length);
        var signedLength = message is null && payload.Length > 0 ? -payload.Length : bodyLength;
        var header = new RunGateMessageHeader(RunGateCode, socket, gateSocketIndex, identifier, userListIndex, signedLength);
        var frame = new byte[checked(RunGateMessageHeader.Size + bodyLength)];
        header.Encode().CopyTo(frame, 0);
        var offset = RunGateMessageHeader.Size;
        if (message is { } defaultMessage)
        {
            defaultMessage.Encode().CopyTo(frame, offset);
            offset += RunGateDefaultMessage.Size;
        }
        payload.CopyTo(frame.AsSpan(offset));
        return frame;
    }

    public static byte[] CreateCompressedFrame(ReadOnlySpan<byte> source, Func<ReadOnlyMemory<byte>, uint> crc, Func<ReadOnlyMemory<byte>, byte[]> compress)
    {
        ArgumentNullException.ThrowIfNull(crc);
        ArgumentNullException.ThrowIfNull(compress);
        var compressed = compress(source.ToArray());
        if (compressed.Length >= source.Length) return source.ToArray();
        var header = new RunGateMessageHeader(RunGateCode, unchecked((int)RunGateCodeX), 0, CompressedMessageIdentifier, crc(compressed), compressed.Length);
        var frame = new byte[checked(RunGateMessageHeader.Size + compressed.Length)];
        header.Encode().CopyTo(frame, 0);
        compressed.CopyTo(frame, RunGateMessageHeader.Size);
        return frame;
    }
}

/// <summary>
/// Incremental decoder matching ExecGateBuffers: scan one byte at a time until the magic and
/// a bounded signed-length header are found, emit complete frames, and retain an incomplete tail.
/// </summary>
public sealed class RunGateFrameDecoder
{
    private readonly uint _expectedCode;
    private byte[] _buffer = new byte[256];
    private int _count;

    public RunGateFrameDecoder(uint expectedCode = RunGateWireProtocol.RunGateCode) => _expectedCode = expectedCode;
    public int BufferedByteCount => _count;

    public IReadOnlyList<RunGateInboundFrame> Feed(ReadOnlySpan<byte> bytes)
    {
        Append(bytes);
        var frames = new List<RunGateInboundFrame>();
        var consumed = 0;
        while (_count - consumed >= RunGateMessageHeader.Size)
        {
            var remaining = _buffer.AsSpan(consumed, _count - consumed);
            var header = RunGateMessageHeader.Decode(remaining);
            var bodyLength = Math.Abs((long)header.Length);
            var totalLength = bodyLength + RunGateMessageHeader.Size;
            if (header.Code != _expectedCode || totalLength >= 0x8000)
            {
                consumed++;
                continue;
            }
            if (remaining.Length < totalLength) break;
            var body = remaining.Slice(RunGateMessageHeader.Size, (int)bodyLength).ToArray();
            frames.Add(new RunGateInboundFrame(header, body));
            consumed += (int)totalLength;
        }
        if (consumed > 0)
        {
            Buffer.BlockCopy(_buffer, consumed, _buffer, 0, _count - consumed);
            _count -= consumed;
        }
        // ExecGateBuffers scans corrupt input and only retains the final < 20 bytes.
        return frames;
    }

    public void Reset() => _count = 0;

    private void Append(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return;
        var needed = checked(_count + bytes.Length);
        if (needed > _buffer.Length)
        {
            var size = Math.Max(needed, checked(_buffer.Length * 2));
            Array.Resize(ref _buffer, size);
        }
        bytes.CopyTo(_buffer.AsSpan(_count));
        _count = needed;
    }
}

public interface IRunGateSocketWriter
{
    bool Connected { get; }
    RunGateSendResult Send(ReadOnlyMemory<byte> buffer);
}

public readonly record struct RunGateSendResult(int BytesAccepted, bool WouldBlock = false, int ErrorCode = 0);

public interface IRunGateServerHost
{
    void OnRunGateFrame(int gateIndex, RunGateInboundFrame frame);
    void OnRunGateProtocolError(int gateIndex, string reason);
}

/// <summary>Transport-facing slice of a gate connection; game/user dispatch stays in the host.</summary>
public sealed class RunGateConnection
{
    private readonly int _gateIndex;
    private readonly IRunGateSocketWriter _socket;
    private readonly IRunGateServerHost _host;
    private readonly RunGateFrameDecoder _decoder;
    private readonly RunGateSendQueue _sendQueue;

    public RunGateConnection(int gateIndex, IRunGateSocketWriter socket, IRunGateServerHost host, int maxSendBlock)
    {
        _gateIndex = gateIndex;
        _socket = socket ?? throw new ArgumentNullException(nameof(socket));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _decoder = new RunGateFrameDecoder();
        _sendQueue = new RunGateSendQueue(maxSendBlock);
    }

    public int PendingSendBytes => _sendQueue.PendingByteCount;
    public int BufferedReceiveBytes => _decoder.BufferedByteCount;

    public void OnReceived(ReadOnlySpan<byte> bytes)
    {
        try
        {
            foreach (var frame in _decoder.Feed(bytes)) _host.OnRunGateFrame(_gateIndex, frame);
        }
        catch (Exception ex)
        {
            _host.OnRunGateProtocolError(_gateIndex, ex.Message);
            _decoder.Reset();
        }
    }

    public void QueueMessage(ushort identifier, int socket, ushort gateSocketIndex, uint userListIndex,
        RunGateDefaultMessage? message, ReadOnlySpan<byte> payload)
    {
        _sendQueue.Add(RunGateWireProtocol.CreateOutgoingFrame(identifier, socket, gateSocketIndex, userListIndex, message, payload));
    }

    public int OnWritable(uint nowTick, Action<string>? log = null) => _sendQueue.SendPending(_socket, nowTick, log);
}

/// <summary>
/// Buffered writer equivalent to TSocketThread's two stream swap buffers. Caller serializes Add
/// against SendPending; partial sends advance exactly by accepted bytes and block until writable.
/// </summary>
public sealed class RunGateSendQueue
{
    private readonly object _sync = new();
    private readonly List<byte> _pending = new();
    private readonly int _maxSendBlock;
    private bool _canSend = true;
    private uint _blockedAt;

    public RunGateSendQueue(int maxSendBlock)
    {
        if (maxSendBlock <= 0) throw new ArgumentOutOfRangeException(nameof(maxSendBlock));
        _maxSendBlock = maxSendBlock;
    }

    public int PendingByteCount { get { lock (_sync) return _pending.Count; } }
    public bool CanSend { get { lock (_sync) return _canSend; } }

    public void Add(ReadOnlySpan<byte> frame)
    {
        lock (_sync) _pending.AddRange(frame.ToArray());
    }

    public int SendPending(IRunGateSocketWriter socket, uint nowTick, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(socket);
        lock (_sync)
        {
            if (!_canSend && unchecked(nowTick - _blockedAt) > 100) _canSend = true;
            if (!_canSend || !socket.Connected) return 0;
            var sentTotal = 0;
            while (_pending.Count > 0 && socket.Connected)
            {
                var length = Math.Min(_maxSendBlock, _pending.Count);
                var result = socket.Send(_pending.GetRange(0, length).ToArray());
                if (result.BytesAccepted < 0 || result.BytesAccepted > length)
                    throw new InvalidOperationException("Socket writer returned an invalid accepted-byte count.");
                if (result.BytesAccepted > 0)
                {
                    _pending.RemoveRange(0, result.BytesAccepted);
                    sentTotal += result.BytesAccepted;
                }
                if (result.WouldBlock)
                {
                    _canSend = false;
                    _blockedAt = nowTick;
                    break;
                }
                if (result.BytesAccepted < length)
                {
                    if (result.ErrorCode != 0) log?.Invoke($"RunGate send error {result.ErrorCode}; remaining bytes stay queued.");
                    break;
                }
            }
            return sentTotal;
        }
    }
}
