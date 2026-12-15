using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// The Delphi TDefaultMessage record. Its native layout is 16 bytes on the
/// supported Delphi targets: Int64 followed by four UInt16 fields.
/// </summary>
public readonly record struct DefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series)
{
    public const int Size = 16;

    internal void WriteTo(Span<byte> destination)
    {
        if (destination.Length < Size) throw new ArgumentException("Destination is too small.", nameof(destination));
        BinaryPrimitives.WriteInt64LittleEndian(destination, Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[8..], Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[10..], Param);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[12..], Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[14..], Series);
    }

    internal static DefaultMessage ReadFrom(ReadOnlySpan<byte> source)
    {
        if (source.Length < Size) throw new ArgumentException("Source is too small.", nameof(source));
        return new DefaultMessage(
            BinaryPrimitives.ReadInt64LittleEndian(source),
            BinaryPrimitives.ReadUInt16LittleEndian(source[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[14..]));
    }
}

/// <summary>A decoded TDBMsgHeader and its payload.</summary>
public sealed record ServerPacket(DefaultMessage Message, byte[] Payload, uint Crc);

/// <summary>
/// Application-level handler boundary for ProcessServerMsg. The original
/// implementation dispatches into RoleDB, DBShare and shared Delphi records;
/// those types must be ported together before its DB_* handlers can be moved.
/// </summary>
public interface IServerMessageDispatcher
{
    void ProcessServerMessage(DefaultMessage message, ReadOnlyMemory<byte> payload);
}

/// <summary>Receives diagnostic messages that the Delphi unit sends to MainOutMessage.</summary>
public interface IServerClientLog
{
    void Write(string message);
}

/// <summary>
/// .NET port of the transport and packet-framing responsibilities in Delphi
/// TServerClient. Incoming DB operations are handed to an application
/// dispatcher because their DBShare/RoleDB record contracts are shared with
/// other Delphi units and are not available as C# types yet.
/// </summary>
public sealed class ServerClient : IDisposable
{
    public const int HeaderSize = 4 + 4 + DefaultMessage.Size + 4;
    private const int DefaultReceiveBufferSize = 8192;

    private readonly Socket _socket;
    private readonly IServerMessageDispatcher _dispatcher;
    private readonly IServerClientLog _log;
    private readonly uint _runGateCode;
    private readonly Func<ReadOnlyMemory<byte>, uint> _crc32;
    private readonly object _receiveLock = new();
    private readonly object _sendLock = new();
    private byte[] _pending = Array.Empty<byte>();
    private int _pendingCount;
    private long _lastReceiveTick;
    private long _lastKeepAliveTick;
    private long _maxReceiveIntervalMs;
    private int _closed;

    /// <summary>
    /// Creates a client bound to an already-connected socket. runGateCode must
    /// be the shared RUNGATECODE constant used by the Delphi server.
    /// </summary>
    public ServerClient(
        Socket socket,
        uint runGateCode,
        IServerMessageDispatcher dispatcher,
        IServerClientLog log,
        Func<ReadOnlyMemory<byte>, uint> crc32)
    {
        _socket = socket ?? throw new ArgumentNullException(nameof(socket));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _crc32 = crc32 ?? throw new ArgumentNullException(nameof(crc32));
        _runGateCode = runGateCode;
        _lastReceiveTick = _lastKeepAliveTick = Environment.TickCount64;
    }

    public bool Connected => Volatile.Read(ref _closed) == 0 && _socket.Connected;
    public long KeepAliveElapsedMilliseconds => Math.Max(0, Environment.TickCount64 - Interlocked.Read(ref _lastKeepAliveTick));
    public long LastReceiveIntervalMilliseconds { get; private set; }
    public long MaxReceiveIntervalMilliseconds => Interlocked.Read(ref _maxReceiveIntervalMs);

    /// <summary>Equivalent to Delphi SendKeepAlivePacket: updates the activity tick.</summary>
    public void SendKeepAlivePacket() => Interlocked.Exchange(ref _lastKeepAliveTick, Environment.TickCount64);

    /// <summary>
    /// Appends a received socket fragment and processes every complete packet.
    /// The Delphi receiver scans past bytes until it finds RUNGATECODE; this
    /// implementation retains that resynchronization behavior.
    /// </summary>
    public void ProcessServerPacket(ReadOnlySpan<byte> buffer)
    {
        if (Volatile.Read(ref _closed) != 0) return;
        Interlocked.Exchange(ref _lastKeepAliveTick, Environment.TickCount64);
        try
        {
            lock (_receiveLock)
            {
                AppendPending(buffer);
                ProcessPendingPackets();
            }

            var now = Environment.TickCount64;
            LastReceiveIntervalMilliseconds = Math.Max(0, now - Interlocked.Read(ref _lastReceiveTick));
            Interlocked.Exchange(ref _lastReceiveTick, now);
            long observed;
            while (LastReceiveIntervalMilliseconds > (observed = Interlocked.Read(ref _maxReceiveIntervalMs)) &&
                   Interlocked.CompareExchange(ref _maxReceiveIntervalMs, LastReceiveIntervalMilliseconds, observed) != observed)
            {
            }
        }
        catch (Exception ex)
        {
            _log.Write($"[Exception] TServerClient::ProcessServerPacket: {ex.Message}");
        }
    }

    /// <summary>
    /// Encodes and sends one TDBMsgHeader packet, retrying partial writes and
    /// would-block results as the Delphi SendSocket loop does.
    /// </summary>
    public void SendSocket(DefaultMessage message, ReadOnlyMemory<byte> payload = default, int? declaredLength = null)
    {
        if (!Connected) return;
        if (payload.Length > int.MaxValue - HeaderSize) throw new ArgumentOutOfRangeException(nameof(payload));
        var wireLength = declaredLength ?? payload.Length;
        if (wireLength > 0 && wireLength != payload.Length)
            throw new ArgumentException("A positive wire length must match the payload length.", nameof(declaredLength));
        if (wireLength <= 0 && !payload.IsEmpty)
            throw new ArgumentException("A non-positive wire length cannot carry a payload.", nameof(payload));

        var packet = new byte[HeaderSize + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(packet, _runGateCode);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4), payload.IsEmpty ? 0 : _crc32(payload));
        message.WriteTo(packet.AsSpan(8, DefaultMessage.Size));
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(8 + DefaultMessage.Size), wireLength);
        payload.Span.CopyTo(packet.AsSpan(HeaderSize));

        lock (_sendLock)
        {
            var offset = 0;
            var started = Environment.TickCount64;
            while (offset < packet.Length && Connected)
            {
                try
                {
                    var sent = _socket.Send(packet, offset, packet.Length - offset, SocketFlags.None);
                    if (sent <= 0)
                    {
                        Close();
                        return;
                    }
                    offset += sent;
                }
                catch (SocketException ex) when (ex.SocketErrorCode is SocketError.WouldBlock or SocketError.IOPending or SocketError.NoBufferSpaceAvailable)
                {
                    Thread.Sleep(10);
                }
                catch (SocketException ex)
                {
                    _log.Write($"TServerClient.SendSocket错误 (代码:{(int)ex.SocketErrorCode}, 描述:{ex.Message})");
                    return;
                }

                if (offset < packet.Length && Environment.TickCount64 - started >= 60_000)
                {
                    _log.Write("TServerClient.SendSocket 失败，数据发送超时");
                    return;
                }
            }
        }
    }

    /// <summary>Runs the socket read loop with the Delphi unit's 2 second wait cadence.</summary>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var receiveBuffer = new byte[DefaultReceiveBufferSize];
        try
        {
            while (Connected && !cancellationToken.IsCancellationRequested)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(2));
                try
                {
                    var count = await _socket.ReceiveAsync(receiveBuffer, SocketFlags.None, timeout.Token).ConfigureAwait(false);
                    if (count <= 0)
                    {
                        Close();
                        break;
                    }
                    ProcessServerPacket(receiveBuffer.AsSpan(0, count));
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Delphi WaitForData(2000) returns to the outer loop on timeout.
                }
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            if (!cancellationToken.IsCancellationRequested)
                _log.Write($"[Exception] TServerClient::ClientExecute: {ex.Message}");
            Close();
        }
    }

    /// <summary>Closes the socket and prevents further reads or writes.</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        lock (_receiveLock)
        {
            // Delphi Close clears the receive stream before terminating the
            // worker. Do the same so a late callback cannot retain a partial
            // frame in a reusable host wrapper.
            _pendingCount = 0;
            if (_pending.Length > 0) Array.Clear(_pending);
        }
        try { _socket.Shutdown(SocketShutdown.Both); }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        _socket.Dispose();
    }

    public void Dispose() => Close();

    private void AppendPending(ReadOnlySpan<byte> incoming)
    {
        var required = checked(_pendingCount + incoming.Length);
        if (_pending.Length < required)
        {
            var capacity = Math.Max(required, Math.Max(DefaultReceiveBufferSize, _pending.Length * 2));
            Array.Resize(ref _pending, capacity);
        }
        incoming.CopyTo(_pending.AsSpan(_pendingCount));
        _pendingCount = required;
    }

    private void ProcessPendingPackets()
    {
        var offset = 0;
        while (_pendingCount - offset >= HeaderSize)
        {
            var remaining = _pending.AsSpan(offset, _pendingCount - offset);
            if (BinaryPrimitives.ReadUInt32LittleEndian(remaining) != _runGateCode)
            {
                offset++;
                continue;
            }

            var signedLength = BinaryPrimitives.ReadInt32LittleEndian(remaining[(8 + DefaultMessage.Size)..]);
            // Negative lengths are used by DBR_M2CACHERANKDATA to send a header-only
            // sentinel; they have no body despite the legacy availability check using abs().
            var payloadLength = signedLength > 0 ? signedLength : 0L;
            if (payloadLength > int.MaxValue - HeaderSize)
            {
                // Invalid header: advance one byte and retain the original scanner's resynchronization behavior.
                offset++;
                continue;
            }
            var packetLength = HeaderSize + (int)payloadLength;
            if (remaining.Length < packetLength) break;

            var crc = BinaryPrimitives.ReadUInt32LittleEndian(remaining[4..]);
            var message = DefaultMessage.ReadFrom(remaining[8..]);
            // Delphi's receiver checks abs(nLength) for availability, but its sender emits negative
            // values as header-only control packets. Treat non-positive lengths as header-only here.
            var payload = signedLength > 0 ? remaining.Slice(HeaderSize, signedLength).ToArray() : Array.Empty<byte>();
            offset += packetLength;
            try
            {
                _dispatcher.ProcessServerMessage(message, payload);
            }
            catch (Exception ex)
            {
                _log.Write($"[Exception] TServerClient::ExecGateMsg: {ex.Message}");
            }
        }

        if (offset > 0)
        {
            _pendingCount -= offset;
            if (_pendingCount > 0) Buffer.BlockCopy(_pending, offset, _pending, 0, _pendingCount);
        }
    }
}

/// <summary>
/// Delphi's CRC routine is supplied through BufferCrc in a sibling unit.
/// This implementation mirrors CheckUnit.BufferCrc -> CheckCrc.Crc32, including
/// that repository routine's non-standard initial CRC seed.
/// </summary>
public static class StandardCrc32
{
    public static uint Compute(ReadOnlyMemory<byte> data)
    {
        var crc = 0xDBC6_6688u ^ 0xFFFF_FFFFu;
        foreach (var value in data.Span)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB8_8320u : crc >> 1;
        }
        return ~crc;
    }
}
