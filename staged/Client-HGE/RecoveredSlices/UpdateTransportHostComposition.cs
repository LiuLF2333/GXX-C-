using System.Collections.Generic;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Small transport seam used by the managed update worker composition.</summary>
public interface IUpdateTransportSocket
{
    bool IsConnected { get; }
    int Send(ReadOnlySpan<byte> data);
}

/// <summary>Result of a server response that requires the host to persist or decode a payload.</summary>
public readonly record struct UpdateTransportCompletion(
    uint RequestId,
    UpdateEngineProtocol.UpdateDataType DataType,
    bool IsCompressed,
    byte[] Payload);

/// <summary>
/// Composes the source-backed request scheduler and wire protocol with an injected socket.
/// It deliberately leaves file/archive/audio side effects to the application host, just as
/// the Delphi update thread delegates those operations to GameImages/SoundUtil callbacks.
/// </summary>
public sealed class UpdateTransportHostComposition
{
    private readonly UpdateRequestScheduler _scheduler;
    private readonly IUpdateTransportSocket _socket;
    private readonly UpdatePartialSendBuffer _partial = new();
    private readonly Dictionary<uint, UpdateTransportRequest> _inflight = new();
    private readonly bool _mapPriority;
    private uint _lastSendTick;
    private bool _connected;
    private bool _passwordAccepted;

    public UpdateTransportHostComposition(
        UpdateRequestScheduler scheduler,
        IUpdateTransportSocket socket,
        bool mapPriority)
    {
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _socket = socket ?? throw new ArgumentNullException(nameof(socket));
        _mapPriority = mapPriority;
    }

    public bool Connected => _connected && _socket.IsConnected;
    public bool PasswordAccepted => _passwordAccepted;
    public int RemainingSendBytes => _partial.RemainingBytes;
    public int RequestedCount => _scheduler.RequestedCount;

    /// <summary>Matches ClientSocketConnect: reset state and send the password frame.</summary>
    public void OnConnected(uint now, string password, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(password);
        _connected = true;
        _passwordAccepted = false;
        _lastSendTick = now;
        _partial.Clear();
        SendFrame(UpdateEngineProtocol.BuildConnectFrame(password, ansiEncoding), now, force: true);
    }

    /// <summary>Matches ClientSocketDisconnect: requeue in-flight and timed-out requests.</summary>
    public void OnDisconnected()
    {
        _connected = false;
        _passwordAccepted = false;
        _partial.Clear();
        _inflight.Clear();
        _scheduler.RequeueOnDisconnect();
    }

    public void SetPasswordAccepted(bool accepted) => _passwordAccepted = accepted;

    /// <summary>
    /// Performs one update-thread iteration: timeout polling, short-send flushing,
    /// request dispatch, and the 30-second heartbeat.
    /// </summary>
    public IReadOnlyList<UpdateTransportRequest> Tick(uint now)
    {
        if (!Connected) return Array.Empty<UpdateTransportRequest>();

        if (_partial.RemainingBytes != 0)
        {
            _partial.TryFlush(now, _socket.Send);
            // Delphi skips a new request while a short send is pending, but it
            // still reaches the common heartbeat check at the end of the loop.
            // Do not return early: this preserves the 30-second liveness frame.
        }

        if (_partial.RemainingBytes == 0 && _passwordAccepted &&
            _scheduler.TryTakeNext(_mapPriority, now, out var request) && request is not null)
        {
            _inflight[request.RequestId] = request;
            byte[] frame = UpdateEngineProtocol.BuildUpdateRequestFrame(
                request.RequestId, request.DataType, request.ImageIndex, request.FileName);
            SendFrame(frame, now, force: true);
        }

        if (_partial.RemainingBytes == 0 && unchecked(now - _lastSendTick) >= 30_000)
            SendFrame(UpdateEngineProtocol.BuildControlFrame(UpdateEngineProtocol.CmHeartbeat), now, force: true);

        // Delphi scans the in-flight list at the end of the worker iteration,
        // after dispatching a new request and heartbeat. This prevents a request
        // stamped in this same tick from being timed out immediately.
        return _scheduler.PollTimeouts(now);
    }

    /// <summary>Processes control/data responses and returns payload work to the host.</summary>
    public UpdateTransportCompletion? HandleServerFrame(UpdateEngineProtocol.ServerFrame frame, uint now)
    {
        if (!Connected) return null;
        switch (frame.Header.Ident)
        {
            case UpdateEngineProtocol.WmConnectRet:
                _passwordAccepted = frame.Header.Param != 0;
                return null;
            case UpdateEngineProtocol.WmCheckCode:
                SendFrame(UpdateEngineProtocol.BuildCheckCodeResponse(frame.Header.RequestId, frame.Header.DataCrc), now, force: true);
                return null;
            case UpdateEngineProtocol.WmUpdateStop:
                if (!_scheduler.TryComplete(frame.Header.RequestId, out var stopped)) return null;
                _inflight.Remove(frame.Header.RequestId, out stopped);
                return new UpdateTransportCompletion(frame.Header.RequestId,
                    stopped?.DataType ?? UpdateEngineProtocol.UpdateDataType.FileOther, false, Array.Empty<byte>());
            case UpdateEngineProtocol.WmData:
            case UpdateEngineProtocol.WmCompData:
                if (!_scheduler.TryComplete(frame.Header.RequestId, out var completed)) return null;
                _inflight.Remove(frame.Header.RequestId, out completed);
                return new UpdateTransportCompletion(frame.Header.RequestId,
                    completed?.DataType ?? UpdateEngineProtocol.UpdateDataType.FileOther,
                    frame.Header.Ident == UpdateEngineProtocol.WmCompData,
                    frame.Payload);
            default:
                return null;
        }
    }

    private void SendFrame(byte[] frame, uint now, bool force)
    {
        if (frame.Length == 0) return;
        int sent = _socket.Send(frame);
        _lastSendTick = now;
        if (sent < 0 || sent > frame.Length)
            throw new IOException("Transport returned an invalid send length.");
        if (sent < frame.Length)
        {
            _partial.Begin(frame.AsSpan(sent), now);
            return;
        }
        _partial.Clear();
    }
}
