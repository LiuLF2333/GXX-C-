using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Return codes declared by LoginGate/SendQueue.pas.</summary>
public enum AddBufferToQueueResult
{
    Ok = 0,
    DeathUser = 1,
    FullBuffer = 2,
    OtherError = 3,
    SendError = 4
}

/// <summary>
/// Managed view of one Delphi TSendQueueNode. The fixed 8 KiB staging buffer and
/// 1 KiB send chunks retain the source's two-region append/compaction behavior.
/// A successful PostSend represents submitting one WSASend; the socket owner must
/// call GetBuffer once that operation completes, matching the Delphi IOCP callback.
/// </summary>
public sealed class SendQueueNode
{
    internal const int BufferLength = 8 * 1024;
    internal const int BlockLength = 1 * 1024;

    internal readonly object Sync = new();
    internal readonly byte[] Buffer = new byte[BufferLength];
    internal readonly Queue<byte[]> DynamicPackets = new();
    internal int BufLPos;
    internal int BufRPos;
    internal int LeftLen;
    internal int RightLen = BufferLength;
    internal int SendLen;
    internal int SendOffset;
    internal bool InSend;
    internal bool IsFreed;

    internal SendQueueNode(long memIndex, object? socket)
    {
        MemIndex = memIndex;
        Socket = socket;
    }

    public long MemIndex { get; }
    public object? Socket { get; }
    public bool IsSending { get { lock (Sync) return InSend; } }
    public int DynamicPacketCount { get { lock (Sync) return DynamicPackets.Count; } }

    /// <summary>The exact memory range currently submitted to the transport.</summary>
    public ReadOnlyMemory<byte> CurrentSendBuffer
    {
        get
        {
            lock (Sync)
            {
                if (!InSend) return ReadOnlyMemory<byte>.Empty;
                return Buffer.AsMemory(SendOffset, SendLen);
            }
        }
    }
}

/// <summary>Bridge to WSA/IOCP posting and socket cleanup owned by the gate.</summary>
public interface ILoginGateSendQueueTransport
{
    bool PostSend(SendQueueNode queue, ReadOnlyMemory<byte> bytes, out int errorCode);
    void FreeSocket(object? socket);
}

/// <summary>
/// Managed port of LoginGate/SendQueue.pas. Packet order is FIFO: once a packet
/// cannot fit in the fixed buffer, later packets are queued dynamically until all
/// buffered bytes have drained. Send completion advances by the full previously
/// submitted chunk, as the Delphi completion path does.
/// </summary>
public sealed class TSendQueue : IDisposable
{
    public const int SEND_BUFFER_LEN = SendQueueNode.BufferLength;
    public const int SEND_BLOCK_LEN = SendQueueNode.BlockLength;
    public const int ADD_BUFFER_TO_QUEUE_OK = (int)AddBufferToQueueResult.Ok;
    public const int ADD_BUFFER_TO_QUEUE_DEATH_USER = (int)AddBufferToQueueResult.DeathUser;
    public const int ADD_BUFFER_TO_QUEUE_FULL_BUFFRE = (int)AddBufferToQueueResult.FullBuffer;
    public const int ADD_BUFFER_TO_QUEUE_OTHER_ERROR = (int)AddBufferToQueueResult.OtherError;
    public const int ADD_BUFFER_TO_QUEUE_SEND_ERROR = (int)AddBufferToQueueResult.SendError;

    private readonly object _poolLock = new();
    private readonly HashSet<SendQueueNode> _allocated = new();
    private readonly int _maxUser;
    private readonly ILoginGateSendQueueTransport _transport;
    private long _nextMemIndex;
    private bool _disposed;

    public TSendQueue(int maxUser, ILoginGateSendQueueTransport transport)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUser = maxUser;
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public int CurrentQueueCount { get { lock (_poolLock) return _allocated.Count; } }

    /// <summary>Allocate a send-queue node, corresponding to GetSendQueue.</summary>
    public SendQueueNode? GetSendQueue(object? socket = null)
    {
        lock (_poolLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_allocated.Count >= _maxUser) return null;
            var node = new SendQueueNode(++_nextMemIndex, socket);
            _allocated.Add(node);
            return node;
        }
    }

    public bool FreeSendQueue(SendQueueNode queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        _transport.FreeSocket(queue.Socket);
        lock (_poolLock)
        {
            if (!_allocated.Remove(queue)) return false;
            lock (queue.Sync)
            {
                queue.IsFreed = true;
                queue.DynamicPackets.Clear();
                queue.InSend = false;
                queue.SendLen = 0;
                queue.BufLPos = queue.BufRPos = queue.LeftLen = queue.SendOffset = 0;
                queue.RightLen = SEND_BUFFER_LEN;
            }
            return true;
        }
    }

    /// <summary>Matches the source's socket-only close helper.</summary>
    public void FreeSocket(SendQueueNode queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        _transport.FreeSocket(queue.Socket);
    }

    public ReadOnlyMemory<byte>? GetDynPacket(SendQueueNode queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        lock (queue.Sync)
            return queue.DynamicPackets.Count == 0
                ? null
                : queue.DynamicPackets.Peek();
    }

    /// <summary>
    /// Queue a packet and submit a send if idle. The Delphi source silently drops
    /// zero-length and greater-than-8-KiB packets, and only reports an error if
    /// posting WSASend fails; those observable return semantics are preserved.
    /// </summary>
    public int AddBuffer(SendQueueNode queue, ReadOnlySpan<byte> input)
    {
        ArgumentNullException.ThrowIfNull(queue);
        if (input.Length <= 0 || input.Length > SEND_BUFFER_LEN)
            return ADD_BUFFER_TO_QUEUE_OK;

        ReadOnlyMemory<byte> submit = default;
        byte[]? dynamicSource = null;
        lock (queue.Sync)
        {
            if (queue.IsFreed) return ADD_BUFFER_TO_QUEUE_DEATH_USER;

            bool isDynamic = queue.DynamicPackets.Count != 0;
            if (isDynamic)
            {
                queue.DynamicPackets.Enqueue(input.ToArray());
                dynamicSource = queue.DynamicPackets.Peek();
            }

            ReadOnlySpan<byte> source = isDynamic ? dynamicSource! : input;
            bool added = TryAppend(queue, source);

            // The packet was already placed into the dynamic queue; remove it only
            // when that head has been copied into the fixed buffer.
            if (isDynamic && added)
                queue.DynamicPackets.Dequeue();
            else if (!isDynamic && !added)
                queue.DynamicPackets.Enqueue(input.ToArray());

            submit = PrepareNextSend(queue);
        }

        return submit.IsEmpty || PostPreparedSend(queue, submit)
            ? ADD_BUFFER_TO_QUEUE_OK
            : ADD_BUFFER_TO_QUEUE_SEND_ERROR;
    }

    /// <summary>
    /// Fixed-buffer-only variant used when moving a dynamic packet into an empty
    /// buffer. Like the Delphi method, it returns true for a packet that does not
    /// fit; callers invoke it only after the previous data has drained.
    /// </summary>
    public bool AddBuffer2(SendQueueNode queue, ReadOnlySpan<byte> input)
    {
        ArgumentNullException.ThrowIfNull(queue);
        if (input.Length <= 0 || input.Length > SEND_BUFFER_LEN) return true;

        ReadOnlyMemory<byte> submit = default;
        lock (queue.Sync)
        {
            if (queue.IsFreed) return false;
            TryAppend(queue, input);
            submit = PrepareNextSend(queue);
        }
        return submit.IsEmpty || PostPreparedSend(queue, submit);
    }

    /// <summary>
    /// Called after the currently posted chunk completes. Returns the transport
    /// posting result, or true when no additional send was necessary.
    /// </summary>
    public bool GetBuffer(SendQueueNode queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ReadOnlyMemory<byte> submit = default;
        byte[]? dynamicPacket = null;
        lock (queue.Sync)
        {
            if (queue.IsFreed) return true;
            // Delphi initializes Result=False and enters its completion state
            // machine only while InSend is true. A duplicate/idle completion
            // therefore reports false and leaves the queue untouched.
            if (!queue.InSend) return false;

            int remaining = queue.BufRPos - queue.LeftLen - queue.SendLen;
            if (remaining > 0)
            {
                queue.LeftLen += queue.SendLen;
                queue.SendOffset += queue.SendLen;
                int nextLen = Math.Min(remaining, SEND_BLOCK_LEN);
                queue.SendLen = nextLen;
                submit = queue.Buffer.AsMemory(queue.SendOffset, nextLen);
            }
            else if (queue.BufLPos > 0)
            {
                queue.BufRPos = queue.BufLPos;
                queue.LeftLen = 0;
                queue.RightLen = SEND_BUFFER_LEN - queue.BufRPos;
                queue.SendLen = Math.Min(queue.BufRPos, SEND_BLOCK_LEN);
                queue.SendOffset = 0;
                queue.BufLPos = 0;
                submit = queue.Buffer.AsMemory(0, queue.SendLen);
            }
            else
            {
                queue.InSend = false;
                queue.SendLen = 0;
                queue.LeftLen = queue.BufRPos = queue.BufLPos = queue.SendOffset = 0;
                queue.RightLen = SEND_BUFFER_LEN;

                if (queue.DynamicPackets.Count != 0)
                    dynamicPacket = queue.DynamicPackets.Dequeue();
            }
        }

        if (!submit.IsEmpty)
            return PostPreparedSend(queue, submit);
        if (dynamicPacket is not null)
            return AddBuffer2(queue, dynamicPacket);
        return true;
    }

    private static bool TryAppend(SendQueueNode queue, ReadOnlySpan<byte> source)
    {
        int size = source.Length;
        if (queue.BufLPos == 0)
        {
            if (queue.RightLen >= size)
            {
                source.CopyTo(queue.Buffer.AsSpan(queue.BufRPos, size));
                queue.RightLen -= size;
                queue.BufRPos += size;
                return true;
            }
            if (queue.LeftLen >= size)
            {
                source.CopyTo(queue.Buffer.AsSpan(0, size));
                queue.SendOffset = size;
                queue.BufLPos = size;
                return true;
            }
            return false;
        }

        if (queue.LeftLen - queue.BufLPos >= size)
        {
            source.CopyTo(queue.Buffer.AsSpan(queue.BufLPos, size));
            queue.BufLPos += size;
            queue.SendOffset = queue.BufLPos;
            return true;
        }
        return false;
    }

    private static ReadOnlyMemory<byte> PrepareNextSend(SendQueueNode queue)
    {
        if (queue.InSend) return ReadOnlyMemory<byte>.Empty;

        int sendLen = queue.BufRPos - queue.LeftLen;
        if (sendLen > 0)
        {
            sendLen = Math.Min(sendLen, SEND_BLOCK_LEN);
            queue.SendOffset = queue.LeftLen;
            queue.SendLen = sendLen;
            queue.InSend = true;
            return queue.Buffer.AsMemory(queue.SendOffset, sendLen);
        }

        if (queue.BufLPos > 0)
        {
            queue.SendOffset = 0;
            queue.SendLen = Math.Min(queue.BufLPos, SEND_BLOCK_LEN);
            queue.BufRPos = queue.BufLPos;
            queue.LeftLen = 0;
            queue.BufLPos = 0;
            queue.RightLen = SEND_BUFFER_LEN - queue.BufRPos;
            queue.InSend = true;
            return queue.Buffer.AsMemory(queue.SendOffset, queue.SendLen);
        }

        return ReadOnlyMemory<byte>.Empty;
    }

    private bool PostPreparedSend(SendQueueNode queue, ReadOnlyMemory<byte> submit)
    {
        if (submit.IsEmpty) return true;
        try { return _transport.PostSend(queue, submit, out _); }
        catch { return false; }
    }

    public void Dispose()
    {
        SendQueueNode[] queues;
        lock (_poolLock)
        {
            if (_disposed) return;
            _disposed = true;
            queues = _allocated.ToArray();
        }
        foreach (var queue in queues) FreeSendQueue(queue);
    }
}
