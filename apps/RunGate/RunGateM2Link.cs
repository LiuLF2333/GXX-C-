using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

namespace GameOfGeeM2.CSharp.RunGate.App;

/// <summary>
/// Concrete M2 control-channel portion of RunGateUtils.pas. This owns a real
/// managed IOCP socket; it deliberately does not accept game clients until the
/// MirClientContext protocol and manager have been migrated.
/// </summary>
public sealed class RunGateM2Link : IDisposable
{
    private readonly object _gate = new();
    private readonly TIocpTcpClient _client = new();
    private readonly TIocpRemoteContext _context;
    private readonly Func<uint> _clock;
    private readonly RunGateFrameDecoder _decoder = new();
    private readonly uint _timeoutMilliseconds;
    private readonly uint _heartbeatMilliseconds;
    private bool _started, _disposed, _protocolFailed;
    private bool _ready;
    private uint _lastAttempt, _lastHeartbeat, _lastServerCheck;
    private long _sentBytes, _receivedBytes, _packets;

    public const int SourceVersion = 20230701; // GateShare.pas: g_sUpdateTime.
    public const uint ReconnectMilliseconds = 8000;

    public RunGateM2Link(string address, ushort port, int timeoutSeconds = 300,
        Func<uint>? clock = null)
    {
        if (!System.Net.IPAddress.TryParse(address, out var ip) ||
            ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException("M2 address must be an IPv4 address.", nameof(address));
        if (port == 0) throw new ArgumentOutOfRangeException(nameof(port));
        if (timeoutSeconds is < 60 or > 600) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        _clock = clock ?? (() => unchecked((uint)Environment.TickCount));
        _timeoutMilliseconds = checked((uint)timeoutSeconds * 1000);
        _heartbeatMilliseconds = Math.Max(checked((uint)(timeoutSeconds / 4) * 1000), 45000U);
        Address = address;
        Port = port;
        _context = _client.Add();
        _context.Address = address;
        _context.Port = port;
        _client.OnContextConnect = (_, _) => Connected();
        _client.OnContextDisconnect = (_, _, _) => Disconnected();
        _client.OnRecvDataBuffer = (_, _, buffer, length, _) => Receive(buffer.AsSpan(0, checked((int)length)));
        _client.OnSendDataBuffer = (_, _, _, length, _) => Interlocked.Add(ref _sentBytes, length);
        _client.OnError = (_, message, _, code) => Log?.Invoke($"{message} ({code})");
    }

    public string Address { get; }
    public ushort Port { get; }
    public event Action<string>? Log;
    public bool IsStarted { get { lock (_gate) return _started; } }
    public bool IsConnected => _context.Active;
    public bool IsConnecting => _context.IsConnecting;
    public bool ProtocolFailed { get { lock (_gate) return _protocolFailed; } }
    public long SentBytes => Interlocked.Read(ref _sentBytes);
    public long ReceivedBytes => Interlocked.Read(ref _receivedBytes);
    public long ReceivedPackets => Interlocked.Read(ref _packets);

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_started) return;
            _started = true;
            _protocolFailed = false;
            _ready = false;
            _lastAttempt = _clock();
            _decoder.Reset();
        }
        Log?.Invoke($"连接 M2 {Address}:{Port}；游戏客户端监听尚未实现。此窗口仅测试 M2 控制连接。");
        _context.Active = true;
    }

    public void Stop()
    {
        lock (_gate) { _started = false; _ready = false; }
        _context.Close(); // Unlike Active=false, Close also cancels a pending connection.
    }

    /// <summary>Called by the application timer; preserves the source's unsigned DWORD elapsed arithmetic.</summary>
    public void Poll()
    {
        bool retry = false, heartbeat = false, timedOut = false;
        uint now = _clock();
        lock (_gate)
        {
            if (!_started || _disposed || _protocolFailed) return;
            // TIocpRemoteContext flips Active before invoking OnConnect.  Gate
            // timeout/heartbeat polling on the post-connect initialization so a
            // timer tick cannot interpret the zero timestamp as an expired M2.
            if (_context.Active && _ready)
            {
                timedOut = unchecked(now - _lastServerCheck) > _timeoutMilliseconds;
                if (!timedOut && unchecked(now - _lastHeartbeat) >= _heartbeatMilliseconds)
                {
                    _lastHeartbeat = now;
                    heartbeat = true;
                }
            }
            else if (!_context.IsConnecting && unchecked(now - _lastAttempt) >= ReconnectMilliseconds)
            {
                _lastAttempt = now;
                retry = true;
            }
        }
        if (timedOut)
        {
            Log?.Invoke("M2 心跳检测超时，断开连接。");
            _context.Close();
        }
        else if (heartbeat) SendHeader(4); // GM_CHECKCLIENT.
        else if (retry)
        {
            Log?.Invoke($"重连 M2 {Address}:{Port}。");
            _context.Active = true;
        }
    }

    private void Connected()
    {
        bool reject;
        lock (_gate)
        {
            reject = !_started || _disposed;
            _lastHeartbeat = _lastServerCheck = _clock();
            _ready = true;
            _decoder.Reset();
        }
        if (reject) { _context.Close(); return; }
        Log?.Invoke("M2 TCP 已连接；发送源码版本握手（2023-07-01，类型 5）。");
        // TMirRemoteContext.DoConnect in RunGateUtils.pas.
        SendHeader(15, SourceVersion, 5);
        SendHeader(16); // GM_RUN_GATE_MAGICS, requested immediately after startup.
    }

    private void Disconnected()
    {
        lock (_gate) { _ready = false; _decoder.Reset(); }
        Log?.Invoke("M2 TCP 已断开。");
    }

    private void Receive(ReadOnlySpan<byte> bytes)
    {
        Interlocked.Add(ref _receivedBytes, bytes.Length);
        IReadOnlyList<RunGateInboundFrame> packets;
        lock (_gate)
        {
            if (!_started || _disposed || _protocolFailed) return;
            packets = _decoder.Feed(bytes);
        }
        foreach (var packet in packets)
        {
            Interlocked.Increment(ref _packets);
            switch (packet.Header.Identifier)
            {
                case 3: // GM_CHECKSERVER is the source's heartbeat timeout reset.
                    lock (_gate) _lastServerCheck = _clock();
                    Log?.Invoke("收到 M2 心跳。");
                    break;
                case 7: // GM_RECEIVE_OK requires an acknowledgement in the other direction.
                    SendHeader(7);
                    break;
                case 16: // GM_RUN_GATE_MAGICS: M2 acknowledges the magic-list request.
                    // RunGateUtils.pas has no receive case for GM_RUN_GATE_MAGICS. Delphi
                    // still consumes the complete frame and silently ignores it; in
                    // particular, it does not reject a future body/list extension.
                    break;
                case 15:
                    // RunGateUtils.pas only writes this warning five times. It leaves the
                    // socket active so an older gate can continue its normal handshake.
                    string warning = $"M2 要求更新网关版本至 {packet.Header.Socket} 或以上。";
                    for (int i = 0; i < 5; i++) Log?.Invoke(warning);
                    break;
                default:
                    FailProtocol($"收到尚未接入的 M2 业务包 {packet.Header.Identifier}（{packet.Body.Length} 字节）。游戏转发、缓存、压缩及客户端上下文未完成，停止此连接测试。");
                    return;
            }
        }
    }

    private void FailProtocol(string message)
    {
        lock (_gate) _protocolFailed = true;
        Log?.Invoke(message);
        _context.Close();
    }

    private void SendHeader(ushort identifier, int socket = 0, ushort index = 0)
    {
        // Control messages have nLength=0 and no trailing NUL, exactly as
        // SendServerMsg's Buffer=nil branch. Gameplay bodies have other rules.
        var header = new RunGateMessageHeader(RunGateWireProtocol.RunGateCode, socket, index, identifier, 0, 0);
        byte[] bytes = header.Encode();
        _context.PostSendBuffer(bytes, bytes.Length);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _started = false;
        }
        _client.Dispose();
    }
}
