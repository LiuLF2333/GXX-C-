using System.Collections.ObjectModel;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Logical update request tracked by the Delphi update worker.</summary>
public sealed class UpdateTransportRequest
{
    public required uint RequestId { get; init; }
    public required string FileName { get; init; }
    public required UpdateEngineProtocol.UpdateDataType DataType { get; init; }
    public int ImageIndex { get; init; }
    public bool IsMapData { get; init; }
    public int TimeoutCount { get; internal set; }
    public uint SendTick { get; internal set; }

    internal bool IsFile => DataType is UpdateEngineProtocol.UpdateDataType.FileWav
        or UpdateEngineProtocol.UpdateDataType.FileMap
        or UpdateEngineProtocol.UpdateDataType.FileOther;
}

/// <summary>
/// Queue and retry policy extracted from TUpdateThread. It is transport agnostic so a
/// WinSock, Stream, or test host can provide the actual socket lifecycle.
/// </summary>
public sealed class UpdateRequestScheduler
{
    private readonly object _gate = new();
    private readonly List<UpdateTransportRequest> _map = new();
    private readonly List<UpdateTransportRequest> _files = new();
    private readonly List<UpdateTransportRequest> _images = new();
    private readonly List<UpdateTransportRequest> _requested = new();
    private readonly List<UpdateTransportRequest> _timeouts = new();
    private readonly int _maxRequested;

    public UpdateRequestScheduler(int maxRequested = 16)
    {
        if (maxRequested <= 0) throw new ArgumentOutOfRangeException(nameof(maxRequested));
        _maxRequested = maxRequested;
    }

    public int RequestedCount { get { lock (_gate) return _requested.Count; } }
    public int QueuedCount { get { lock (_gate) return _map.Count + _files.Count + _images.Count + _timeouts.Count; } }

    public void Enqueue(UpdateTransportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_gate) Route(request);
    }

    /// <summary>Moves one request to the in-flight list and stamps its send tick.</summary>
    public bool TryTakeNext(bool mapPriority, uint now, out UpdateTransportRequest? request)
    {
        lock (_gate)
        {
            request = null;
            if (_requested.Count >= _maxRequested) return false;
            if (_timeouts.Count > 0) request = RemoveFirst(_timeouts);
            if (request is null && mapPriority) request = RemoveFirst(_map) ?? RemoveFirst(_images);
            if (request is null && !mapPriority) request = RemoveFirst(_images) ?? RemoveFirst(_map);
            request ??= RemoveFirst(_files);
            if (request is null) return false;
            request.SendTick = now;
            _requested.Add(request);
            return true;
        }
    }

    /// <summary>Marks a response as received and removes it from the in-flight list.</summary>
    public bool Complete(uint requestId)
    {
        return TryComplete(requestId, out _);
    }

    /// <summary>
    /// Removes a response from either the in-flight list or Delphi's timeout list.
    /// The legacy worker checks both lists when a late server response arrives; a
    /// response racing a timeout must therefore still be delivered to the host.
    /// </summary>
    public bool TryComplete(uint requestId, out UpdateTransportRequest? request)
    {
        lock (_gate)
        {
            int index = _requested.FindIndex(r => r.RequestId == requestId);
            if (index >= 0)
            {
                request = _requested[index];
                _requested.RemoveAt(index);
                return true;
            }

            index = _timeouts.FindIndex(r => r.RequestId == requestId);
            if (index >= 0)
            {
                request = _timeouts[index];
                _timeouts.RemoveAt(index);
                return true;
            }

            request = null;
            return false;
        }
    }

    /// <summary>
    /// Applies Delphi's type-specific timeout thresholds and returns requests to the
    /// timeout queue. The list is copied so callers may inspect it without holding the lock.
    /// </summary>
    public IReadOnlyList<UpdateTransportRequest> PollTimeouts(uint now)
    {
        lock (_gate)
        {
            var expired = new List<UpdateTransportRequest>();
            for (int i = _requested.Count - 1; i >= 0; i--)
            {
                var request = _requested[i];
                uint elapsed = unchecked(now - request.SendTick);
                // Delphi uses the current timeout counter before incrementing it;
                // the warning transition then advances 9→11 (files) or 4→6
                // (images/indexes), rather than clamping every retry.
                uint threshold = request.IsFile
                    ? unchecked(30_000u + (uint)request.TimeoutCount * 5_000u)
                    : unchecked(15_000u + (uint)request.TimeoutCount * 1_000u);
                if (elapsed < threshold) continue;
                if (request.IsFile)
                {
                    if (request.TimeoutCount < 10) request.TimeoutCount++;
                    if (request.TimeoutCount == 10) request.TimeoutCount++;
                }
                else
                {
                    if (request.TimeoutCount < 5) request.TimeoutCount++;
                    if (request.TimeoutCount == 5) request.TimeoutCount++;
                }
                _requested.RemoveAt(i);
                _timeouts.Add(request);
                expired.Add(request);
            }
            expired.Reverse();
            return new ReadOnlyCollection<UpdateTransportRequest>(expired);
        }
    }

    /// <summary>Restores in-flight and timed-out requests after a disconnect.</summary>
    public void RequeueOnDisconnect()
    {
        lock (_gate)
        {
            foreach (var request in _requested) Route(request);
            foreach (var request in _timeouts) Route(request);
            _requested.Clear();
            _timeouts.Clear();
        }
    }

    public IReadOnlyList<UpdateTransportRequest> SnapshotRequested()
    {
        lock (_gate) return _requested.ToArray();
    }

    private void Route(UpdateTransportRequest request)
    {
        if (request.IsMapData || request.DataType == UpdateEngineProtocol.UpdateDataType.FileMap) _map.Add(request);
        else if (request.IsFile) _files.Add(request);
        else _images.Add(request);
    }

    private static UpdateTransportRequest? RemoveFirst(List<UpdateTransportRequest> list)
    {
        if (list.Count == 0) return null;
        var request = list[0];
        list.RemoveAt(0);
        return request;
    }
}

public delegate int UpdateSendDelegate(ReadOnlySpan<byte> data);

/// <summary>Retains bytes after a short socket send, matching sRemainingSendData.</summary>
public sealed class UpdatePartialSendBuffer
{
    private byte[] _remaining = Array.Empty<byte>();
    private uint _lastAttemptTick;
    public int RemainingBytes => _remaining.Length;

    public void Begin(ReadOnlySpan<byte> data)
    {
        if (_remaining.Length != 0) throw new InvalidOperationException("A send is already pending.");
        _remaining = data.ToArray();
    }

    /// <summary>Starts a short send and records the Delphi retry timestamp.</summary>
    public void Begin(ReadOnlySpan<byte> data, uint now)
    {
        Begin(data);
        _lastAttemptTick = now;
    }

    public bool TryFlush(uint now, UpdateSendDelegate send, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(send);
        if (_remaining.Length == 0) return true;
        if (!force && unchecked(now - _lastAttemptTick) < 1_000) return false;
        int sent = send(_remaining);
        if (sent < 0 || sent > _remaining.Length) throw new IOException("Transport returned an invalid send length.");
        _lastAttemptTick = now;
        if (sent == 0) return false;
        if (sent == _remaining.Length) { _remaining = Array.Empty<byte>(); return true; }
        _remaining = _remaining[sent..];
        return false;
    }

    public void Clear() => _remaining = Array.Empty<byte>();
}
