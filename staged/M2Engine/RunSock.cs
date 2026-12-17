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

/// <summary>
/// Transport-facing slice of a gate connection; game/user dispatch stays in the host. A newly created
/// instance starts active at generation 1 for compatibility with existing callers. Socket adapters should
/// invoke OnConnected/OnDisconnected and pass the generation returned by OnConnected to socket callbacks so
/// late events from a replaced socket cannot mutate the new connection.
/// </summary>
public sealed class RunGateConnection
{
    private readonly object _sync = new();
    private readonly int _gateIndex;
    private IRunGateSocketWriter _socket;
    private readonly IRunGateServerHost _host;
    private readonly RunGateFrameDecoder _decoder;
    private readonly RunGateSendQueue _sendQueue;
    private bool _active = true;
    private long _connectionGeneration = 1;

    public RunGateConnection(int gateIndex, IRunGateSocketWriter socket, IRunGateServerHost host, int maxSendBlock)
    {
        _gateIndex = gateIndex;
        _socket = socket ?? throw new ArgumentNullException(nameof(socket));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _decoder = new RunGateFrameDecoder();
        _sendQueue = new RunGateSendQueue(maxSendBlock);
    }

    public bool IsConnected
    {
        get { lock (_sync) return _active && _socket.Connected; }
    }

    public long ConnectionGeneration
    {
        get { lock (_sync) return _connectionGeneration; }
    }

    public int PendingSendBytes
    {
        get { lock (_sync) return _sendQueue.PendingByteCount; }
    }

    public int BufferedReceiveBytes
    {
        get { lock (_sync) return _decoder.BufferedByteCount; }
    }

    /// <summary>
    /// Starts a fresh connection using the current writer, equivalent to TRunSocket.AddGate creating fresh
    /// buffers and a fresh TSocketThread. Returns the generation token for this connection.
    /// </summary>
    public long OnConnected()
    {
        lock (_sync) return ConnectCore(_socket);
    }

    /// <summary>Starts a fresh connection with a replacement socket and returns its generation token.</summary>
    public long OnConnected(IRunGateSocketWriter socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        lock (_sync) return ConnectCore(socket);
    }

    /// <summary>
    /// Handles the current socket's close notification, discarding both receive and pending send buffers
    /// like TRunSocket.CloseGate. Returns true when an active connection was closed.
    /// </summary>
    public bool OnDisconnected()
    {
        lock (_sync) return DisconnectCore();
    }

    /// <summary>Handles a close notification only if it belongs to the current connection generation.</summary>
    public bool OnDisconnected(long connectionGeneration)
    {
        lock (_sync)
        {
            if (connectionGeneration != _connectionGeneration) return false;
            return DisconnectCore();
        }
    }

    public void OnReceived(ReadOnlySpan<byte> bytes)
    {
        lock (_sync) ReceiveCore(_connectionGeneration, bytes);
    }

    /// <summary>
    /// Handles received bytes only if they belong to the current connection generation. Returns false when
    /// the callback was stale or the socket had already closed (mirroring Gate.Socket = Socket checks).
    /// </summary>
    public bool OnReceived(long connectionGeneration, ReadOnlySpan<byte> bytes)
    {
        lock (_sync) return ReceiveCore(connectionGeneration, bytes);
    }

    public void QueueMessage(ushort identifier, int socket, ushort gateSocketIndex, uint userListIndex,
        RunGateDefaultMessage? message, ReadOnlySpan<byte> payload)
    {
        lock (_sync)
        {
            if (!_active) return;
            if (!_socket.Connected)
            {
                DisconnectCore();
                return;
            }
            _sendQueue.Add(RunGateWireProtocol.CreateOutgoingFrame(
                identifier, socket, gateSocketIndex, userListIndex, message, payload));
        }
    }

    /// <summary>
    /// Handles TRunSocket.SocketWrite for the current generator: re-enables sending immediately and drains
    /// pending output. The 100ms retry window is only observed by SendPending, like TSocketThread.SendBuffer.
    /// </summary>
    public int OnWritable(uint nowTick, Action<string>? log = null)
    {
        lock (_sync) return SendCore(_connectionGeneration, nowTick, log, notifyWritable: true);
    }

    /// <summary>Handles SocketWrite only for the current connection generation.</summary>
    public int OnWritable(long connectionGeneration, uint nowTick, Action<string>? log = null)
    {
        lock (_sync) return SendCore(connectionGeneration, nowTick, log, notifyWritable: true);
    }

    /// <summary>
    /// Periodic TSocketThread.SendBuffer equivalent. Unlike OnWritable, this respects the blocked-state
    /// age check and clears the blocked state only after more than 100ms have elapsed.
    /// </summary>
    public int SendPending(uint nowTick, Action<string>? log = null)
    {
        lock (_sync) return SendCore(_connectionGeneration, nowTick, log, notifyWritable: false);
    }

    /// <summary>Periodic send pump constrained to the current connection generation.</summary>
    public int SendPending(long connectionGeneration, uint nowTick, Action<string>? log = null)
    {
        lock (_sync) return SendCore(connectionGeneration, nowTick, log, notifyWritable: false);
    }

    private long ConnectCore(IRunGateSocketWriter socket)
    {
        _socket = socket;
        _active = true;
        _connectionGeneration++;
        _decoder.Reset();
        _sendQueue.Clear();
        return _connectionGeneration;
    }

    private bool DisconnectCore()
    {
        var wasActive = _active;
        _active = false;
        _decoder.Reset();
        _sendQueue.Clear();
        return wasActive;
    }

    private bool ReceiveCore(long connectionGeneration, ReadOnlySpan<byte> bytes)
    {
        if (connectionGeneration != _connectionGeneration || !_active) return false;
        if (!_socket.Connected)
        {
            DisconnectCore();
            return false;
        }

        IReadOnlyList<RunGateInboundFrame> frames;
        try
        {
            frames = _decoder.Feed(bytes);
        }
        catch (Exception ex)
        {
            _decoder.Reset();
            _host.OnRunGateProtocolError(_gateIndex, ex.Message);
            return true;
        }

        foreach (var frame in frames)
        {
            if (connectionGeneration != _connectionGeneration || !_active) break;
            if (!_socket.Connected)
            {
                DisconnectCore();
                break;
            }
            try
            {
                _host.OnRunGateFrame(_gateIndex, frame);
            }
            catch (Exception ex)
            {
                // ExecGateMsg swallows handler failures per message; framing remains aligned for later frames.
                _host.OnRunGateProtocolError(_gateIndex, $"RunGate frame handler failed: {ex.Message}");
            }
        }
        return true;
    }

    private int SendCore(long connectionGeneration, uint nowTick, Action<string>? log, bool notifyWritable)
    {
        if (connectionGeneration != _connectionGeneration || !_active) return 0;
        if (!_socket.Connected)
        {
            DisconnectCore();
            return 0;
        }

        if (notifyWritable) _sendQueue.MarkWritable();
        var socket = _socket;
        var sent = _sendQueue.SendPending(socket, nowTick, log);
        if (connectionGeneration == _connectionGeneration && _active && ReferenceEquals(socket, _socket) &&
            !_socket.Connected)
        {
            DisconnectCore();
        }
        return sent;
    }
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
    private long _version;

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

    /// <summary>Clears all pending output and resets send state after a connection closes or reconnects.</summary>
    public void Clear()
    {
        lock (_sync)
        {
            _pending.Clear();
            _canSend = true;
            _blockedAt = 0;
            _version++;
        }
    }

    /// <summary>Immediately re-enables sending for a TRunSocket.SocketWrite notification.</summary>
    public void MarkWritable()
    {
        lock (_sync)
        {
            _canSend = true;
            _blockedAt = 0;
        }
    }

    public int SendPending(IRunGateSocketWriter socket, uint nowTick, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(socket);
        lock (_sync)
        {
            var version = _version;
            if (!_canSend && unchecked(nowTick - _blockedAt) > 100)
            {
                _canSend = true;
                _blockedAt = nowTick;
            }
            if (!_canSend || !socket.Connected) return 0;
            var sentTotal = 0;
            while (_pending.Count > 0 && version == _version && socket.Connected)
            {
                var length = Math.Min(_maxSendBlock, _pending.Count);
                var result = socket.Send(_pending.GetRange(0, length).ToArray());
                if (result.BytesAccepted < 0 || result.BytesAccepted > length)
                    throw new InvalidOperationException("Socket writer returned an invalid accepted-byte count.");
                sentTotal += result.BytesAccepted;
                if (version != _version) return sentTotal;
                if (result.BytesAccepted > 0)
                {
                    _pending.RemoveRange(0, result.BytesAccepted);
                }
                var partial = result.BytesAccepted < length;
                if (result.WouldBlock && partial)
                {
                    _canSend = false;
                    _blockedAt = nowTick;
                    break;
                }
                if (partial)
                {
                    if (result.ErrorCode != 0) log?.Invoke($"RunGate send error {result.ErrorCode}; remaining bytes stay queued.");
                    break;
                }
            }
            return sentTotal;
        }
    }
}
