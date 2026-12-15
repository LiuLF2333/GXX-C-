// First-party C# port of Delphi uPortListener.pas.
//
// This unit owns the TCP accept/read/write lifecycle and the 12-byte update-gateway
// heartbeat protocol. The resource formats and micro protocol file/cache helpers are
// injected through IMicroResourceProvider; the reconstructed Delphi unit uMicroProto
// remains their source of truth until it is ported and integrated. Delphi's raw object
// offsets are exposed as IMicroCounterSink instead of being written into arbitrary
// managed object memory. On Windows, client path bytes are decoded with the active
// ANSI code page just as the Delphi AnsiString conversion did.

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.MircroServer;

public delegate bool PortAcceptFilter(string ip, ushort port);
public delegate void PortLogProc(string message, int level, bool enabled);

/// <summary>The six legacy counters which Delphi wrote into TIocpCore by raw offsets.</summary>
public readonly record struct PortCounterSnapshot(
    int SendBlocks, long SendBytes, int ReceiveBlocks, long ReceiveBytes,
    long SendBytesPerSecond, long ReceiveBytesPerSecond);

/// <summary>Host adapter for Delphi's TIocpCore counters and address-keyed event slots.</summary>
public interface IMicroCounterSink
{
    void Publish(PortCounterSnapshot counters);
}

public readonly record struct MicroServeResult(bool Success, bool Compressed, byte[] Body, string? Error = null)
{
    public static MicroServeResult Stop(string? error = null) => new(false, false, Array.Empty<byte>(), error);
    public static MicroServeResult Data(byte[] body, bool compressed = false) => new(true, compressed, body, null);
}

/// <summary>
/// Adapter for uMicroProto's whole-file, PAK and WZL/cache helpers. Payloads for pak/wzl
/// index requests must stay raw; image requests may be compressed by the listener.
/// </summary>
public interface IMicroResourceProvider
{
    MicroServeResult ServeWholeFile(string fullPath);
    MicroServeResult PakIndex(string fullPath);
    MicroServeResult PakImage(string fullPath, int index);
    MicroServeResult WzlIndex(string fullPath);
    MicroServeResult WzlImage(string fullPath, int index);
}

public sealed class DelegateMicroResourceProvider : IMicroResourceProvider
{
    public Func<string, MicroServeResult> WholeFile { get; init; } = _ => MicroServeResult.Stop("uMicroProto not connected");
    public Func<string, MicroServeResult> PakIndexHandler { get; init; } = _ => MicroServeResult.Stop("uMicroProto not connected");
    public Func<string, int, MicroServeResult> PakImageHandler { get; init; } = (_, _) => MicroServeResult.Stop("uMicroProto not connected");
    public Func<string, MicroServeResult> WzlIndexHandler { get; init; } = _ => MicroServeResult.Stop("uMicroProto not connected");
    public Func<string, int, MicroServeResult> WzlImageHandler { get; init; } = (_, _) => MicroServeResult.Stop("uMicroProto not connected");
    public MicroServeResult ServeWholeFile(string fullPath) => WholeFile(fullPath);
    public MicroServeResult PakIndex(string fullPath) => PakIndexHandler(fullPath);
    public MicroServeResult PakImage(string fullPath, int index) => PakImageHandler(fullPath, index);
    public MicroServeResult WzlIndex(string fullPath) => WzlIndexHandler(fullPath);
    public MicroServeResult WzlImage(string fullPath, int index) => WzlImageHandler(fullPath, index);
}

/// <summary>Wire values in uMicroProto.pas (enum size is explicitly one byte).</summary>
public enum MicroDataType : byte
{
    FileWav = 0, FileMap = 1, FileOther = 2, ImagePak = 3,
    ImageWzl = 4, IndexPak = 5, IndexWzl = 6
}

public readonly record struct MicroClientHeader(
    uint MsgFlag, uint RequestId, ushort Ident, MicroDataType DataType,
    byte Param, int Index, uint DataLength)
{
    public const int Size = 20;
    public const uint SocketFlag = 0xBBDDEE11;
    public static MicroClientHeader Read(ReadOnlySpan<byte> source)
    {
        if (source.Length < Size) throw new ArgumentException("Incomplete micro-client header.");
        return new(
            BinaryPrimitives.ReadUInt32LittleEndian(source),
            BinaryPrimitives.ReadUInt32LittleEndian(source[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[8..]),
            (MicroDataType)source[10], source[11],
            BinaryPrimitives.ReadInt32LittleEndian(source[12..]),
            BinaryPrimitives.ReadUInt32LittleEndian(source[16..]));
    }
}

public static class MicroProtocolIds
{
    public const ushort CmSocketConnect = 1000;
    public const ushort CmCheckCodeReceive = 1001;
    public const ushort CmUpdateBuffer = 1002;
    public const ushort CmHeartbeat = 1003;
    public const ushort CmClearMessage = 1004;
    public const ushort WmConnectReturn = 5000;
    public const ushort WmCheckCode = 5001;
    public const ushort WmUpdateStop = 5002;
    public const ushort WmData = 5003;
    public const ushort WmCompressedData = 5004;
}

/// <summary>Metrics and callbacks shared by update listeners in the Delphi unit.</summary>
public static class MicroPortRuntime
{
    private static int _updateConnections;
    private static int _gateConnections;
    public static PortAcceptFilter? AcceptFilter { get; set; }
    public static PortLogProc? Log { get; set; }
    public static Action<object?, object?>? ContextEvent { get; set; }
    public static string RootPath { get; set; } = string.Empty;
    public static string ServerPassword { get; set; } = string.Empty;
    public static ushort UpdateServerPort { get; set; } = 8008;
    public static string GateAddress { get; set; } = "0.0.0.0";
    public static int UpdateConnections => Volatile.Read(ref _updateConnections);
    public static int GateConnections => Volatile.Read(ref _gateConnections);
    internal static int AddUpdateConnection(int delta)
    {
        int result = Interlocked.Add(ref _updateConnections, delta);
        if (result < 0)
        {
            Interlocked.Exchange(ref _updateConnections, 0);
            return 0;
        }
        return result;
    }
    internal static int AddGateConnection(int delta)
    {
        int result = Interlocked.Add(ref _gateConnections, delta);
        if (result < 0)
        {
            Interlocked.Exchange(ref _gateConnections, 0);
            return 0;
        }
        return result;
    }
}

/// <summary>
/// IPv4 TCP listener. It mirrors the Delphi implementation's accept/filter/count,
/// 20-byte framing, password gate, resource dispatch and counter semantics.
/// </summary>
public sealed class PortListener : IAsyncDisposable, IDisposable
{
    private readonly object _sync = new();
    private readonly ConcurrentDictionary<long, Task> _clients = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _stop;
    private Task? _acceptTask;
    private long _clientId;
    private int _active;
    private int _sendBlocks, _receiveBlocks;
    private long _sendBytes, _receiveBytes, _rateSend, _rateReceive;
    private long _rateSendMark, _rateReceiveMark;
    private long _rateTimestamp = Stopwatch.GetTimestamp();
    private int _totalAccepted, _totalRefused;

    public PortListener(IMicroResourceProvider? resources = null)
    {
        Resources = resources ?? new DelegateMicroResourceProvider();
    }

    public string Address { get; set; } = "0.0.0.0";
    public ushort Port { get; set; }
    public bool Active => Volatile.Read(ref _active) != 0;
    public int TotalAccepted => Volatile.Read(ref _totalAccepted);
    public int TotalRefused => Volatile.Read(ref _totalRefused);
    public PortAcceptFilter? AcceptFilter { get; set; }
    public PortLogProc? Log { get; set; }
    public IMicroCounterSink? CounterSink { get; set; }
    public IMicroResourceProvider Resources { get; set; }
    public event Action<object?, object?>? ContextEvent;

    public PortCounterSnapshot Counters
    {
        get
        {
            lock (_sync)
                return new(_sendBlocks, _sendBytes, _receiveBlocks, _receiveBytes, _rateSend, _rateReceive);
        }
    }

    public bool StartListen()
    {
        if (Active) return true;
        StopListen();
        IPAddress address;
        if (string.IsNullOrWhiteSpace(Address) || Address == "0.0.0.0") address = IPAddress.Any;
        else if (!IPAddress.TryParse(Address, out address!) || address.AddressFamily != AddressFamily.InterNetwork)
            address = IPAddress.Any; // Delphi inet_addr failure falls back to INADDR_ANY.

        try
        {
            var listener = new TcpListener(address, Port);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Start(Socket.OSSupportsIPv6 ? 512 : 128);
            var cts = new CancellationTokenSource();
            lock (_sync)
            {
                _listener = listener;
                _stop = cts;
                Volatile.Write(ref _active, 1);
                _rateTimestamp = Stopwatch.GetTimestamp();
                _acceptTask = AcceptLoopAsync(listener, cts.Token);
            }
            return true;
        }
        catch (SocketException)
        {
            Volatile.Write(ref _active, 0);
            return false;
        }
        catch (ObjectDisposedException)
        {
            Volatile.Write(ref _active, 0);
            return false;
        }
    }

    public async Task StopListenAsync()
    {
        TcpListener? listener;
        CancellationTokenSource? stop;
        Task? acceptTask;
        Task[] clients;
        lock (_sync)
        {
            Volatile.Write(ref _active, 0);
            listener = _listener; _listener = null;
            stop = _stop; _stop = null;
            acceptTask = _acceptTask; _acceptTask = null;
            clients = _clients.Values.ToArray();
        }
        try { stop?.Cancel(); } catch (ObjectDisposedException) { }
        try { listener?.Stop(); } catch (SocketException) { }
        if (acceptTask is not null)
            try { await acceptTask.ConfigureAwait(false); } catch (OperationCanceledException) { } catch (SocketException) { }
        // Closing the accepted sockets interrupts blocked NetworkStream reads.
        foreach (var task in clients)
        {
            // Client tasks own and close their sockets when cancellation fires.
            _ = task;
        }
        if (clients.Length != 0)
            try { await Task.WhenAll(clients).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or IOException or SocketException) { }
        stop?.Dispose();
    }

    public void StopListen() => StopListenAsync().GetAwaiter().GetResult();

    public bool SetActive(bool value)
    {
        if (value) return StartListen();
        StopListen();
        return true;
    }

    public void Dispose() => StopListen();
    public async ValueTask DisposeAsync() => await StopListenAsync().ConfigureAwait(false);

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (token.IsCancellationRequested || !Active) { break; }
            catch (SocketException) { await Task.Delay(10, token).ConfigureAwait(false); continue; }

            var endpoint = (IPEndPoint?)client.Client.RemoteEndPoint;
            string ip = endpoint?.Address.ToString() ?? string.Empty;
            ushort remotePort = (ushort)(endpoint?.Port ?? 0);
            bool accept = true;
            try
            {
                var filter = AcceptFilter ?? MicroPortRuntime.AcceptFilter;
                if (filter is not null) accept = filter(ip, remotePort);
            }
            catch { accept = false; }
            if (!accept)
            {
                Interlocked.Increment(ref _totalRefused);
                client.Dispose();
                continue;
            }

            Interlocked.Increment(ref _totalAccepted);
            MicroPortRuntime.AddUpdateConnection(1);
            try { (ContextEvent ?? MicroPortRuntime.ContextEvent)?.Invoke(null, client); } catch { }
            long id = Interlocked.Increment(ref _clientId);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            var task = HandleClientAsync(client, cts, id);
            _clients[id] = task;
            _ = task.ContinueWith(completed =>
            {
                _clients.TryRemove(id, out var ignored);
                cts.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationTokenSource cts, long clientId)
    {
        bool passwordOk = false;
        var token = cts.Token;
        byte[] readBuffer = new byte[16 * 1024];
        byte[] pending = new byte[16 * 1024 + MicroClientHeader.Size];
        int pendingCount = 0;
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                while (!token.IsCancellationRequested)
                {
                    int read = await stream.ReadAsync(readBuffer, token).ConfigureAwait(false);
                    if (read <= 0) break;
                    CountReceive(read);
                    if ((long)pendingCount + read > MaxPendingBytes) break;
                    EnsureCapacity(ref pending, pendingCount + read);
                    Buffer.BlockCopy(readBuffer, 0, pending, pendingCount, read);
                    pendingCount += read;

                    bool badHeader = false;
                    while (pendingCount >= MicroClientHeader.Size)
                    {
                        var hdr = MicroClientHeader.Read(pending.AsSpan(0, MicroClientHeader.Size));
                        if (hdr.MsgFlag != MicroClientHeader.SocketFlag || hdr.DataLength > MaxBodyBytes)
                        { badHeader = true; break; }
                        int packetLength = MicroClientHeader.Size + checked((int)hdr.DataLength);
                        if (pendingCount < packetLength) break;
                        var body = pending.AsSpan(MicroClientHeader.Size, (int)hdr.DataLength).ToArray();
                        int remain = pendingCount - packetLength;
                        if (remain > 0) Buffer.BlockCopy(pending, packetLength, pending, 0, remain);
                        pendingCount = remain;
                        passwordOk = await HandlePacketAsync(stream, hdr, body, passwordOk, token).ConfigureAwait(false);
                    }
                    if (badHeader) break;
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException or ObjectDisposedException or ArgumentException or OverflowException) { }
        finally
        {
            try { (ContextEvent ?? MicroPortRuntime.ContextEvent)?.Invoke(null, null); } catch { }
            MicroPortRuntime.AddUpdateConnection(-1);
            client.Dispose();
            _ = clientId;
        }
    }

    private async Task<bool> HandlePacketAsync(NetworkStream stream, MicroClientHeader header, byte[] body,
        bool passwordOk, CancellationToken token)
    {
        switch (header.Ident)
        {
            case MicroProtocolIds.CmSocketConnect:
            {
                string pass = Encoding.ASCII.GetString(body);
                bool accepted = string.IsNullOrEmpty(MicroPortRuntime.ServerPassword) ||
                               string.Equals(pass, MicroPortRuntime.ServerPassword, StringComparison.Ordinal);
                if (accepted) passwordOk = true;
                await SendReplyAsync(stream, MicroProtocolIds.WmConnectReturn, header.RequestId,
                    accepted ? (ushort)1 : (ushort)0, Array.Empty<byte>(), token).ConfigureAwait(false);
                return passwordOk;
            }
            case MicroProtocolIds.CmHeartbeat:
            case MicroProtocolIds.CmClearMessage:
            case MicroProtocolIds.CmCheckCodeReceive:
                break;
            case MicroProtocolIds.CmUpdateBuffer:
                if (!passwordOk)
                {
                    await SendReplyAsync(stream, MicroProtocolIds.WmUpdateStop, header.RequestId, 0, Array.Empty<byte>(), token).ConfigureAwait(false);
                    break;
                }
                string relative = ActiveAnsiEncoding.Decode(body);
                if (!TryResolveResourcePath(MicroPortRuntime.RootPath, relative, out var fullPath))
                {
                    await SendReplyAsync(stream, MicroProtocolIds.WmUpdateStop, header.RequestId, 0, Array.Empty<byte>(), token).ConfigureAwait(false);
                    break;
                }
                // Delphi's case statement has no else branch: an unknown DataType is ignored
                // without a response. Keep path validation above this guard to preserve its order.
                if (header.DataType is not (MicroDataType.FileWav or MicroDataType.FileMap or MicroDataType.FileOther or
                    MicroDataType.ImagePak or MicroDataType.ImageWzl or MicroDataType.IndexPak or MicroDataType.IndexWzl))
                    break;
                MicroServeResult result;
                try
                {
                    result = header.DataType switch
                    {
                        MicroDataType.FileWav or MicroDataType.FileMap or MicroDataType.FileOther => Resources.ServeWholeFile(fullPath),
                        MicroDataType.IndexPak => Resources.PakIndex(fullPath),
                        MicroDataType.ImagePak => Resources.PakImage(fullPath, header.Index),
                        MicroDataType.IndexWzl => Resources.WzlIndex(fullPath),
                        MicroDataType.ImageWzl => Resources.WzlImage(fullPath, header.Index),
                        _ => MicroServeResult.Stop("Unsupported micro data type")
                    };
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
                { result = MicroServeResult.Stop(ex.Message); }

                if (!result.Success)
                    await SendReplyAsync(stream, MicroProtocolIds.WmUpdateStop, header.RequestId, 0, Array.Empty<byte>(), token).ConfigureAwait(false);
                else if (header.DataType is MicroDataType.IndexPak or MicroDataType.IndexWzl)
                    await SendReplyAsync(stream, MicroProtocolIds.WmData, header.RequestId, 0, result.Body, token).ConfigureAwait(false);
                else if (header.DataType is MicroDataType.ImagePak or MicroDataType.ImageWzl)
                    await SendBodyAsync(stream, header.RequestId, result.Body, token).ConfigureAwait(false);
                else
                    await SendReplyAsync(stream, result.Compressed ? MicroProtocolIds.WmCompressedData : MicroProtocolIds.WmData,
                        header.RequestId, 0, result.Body, token).ConfigureAwait(false);
                break;
        }
        return passwordOk;
    }

    private async Task SendBodyAsync(NetworkStream stream, uint requestId, byte[] body, CancellationToken token)
    {
        if (body.Length == 0)
        {
            await SendReplyAsync(stream, MicroProtocolIds.WmData, requestId, 0, body, token).ConfigureAwait(false);
            return;
        }
        byte[] compressed = CompressZlib(body);
        await SendReplyAsync(stream, compressed.Length > 0 ? MicroProtocolIds.WmCompressedData : MicroProtocolIds.WmData,
            requestId, 0, compressed.Length > 0 ? compressed : body, token).ConfigureAwait(false);
    }

    private async Task SendReplyAsync(NetworkStream stream, ushort ident, uint requestId, ushort param,
        byte[] body, CancellationToken token)
    {
        if (body.Length > MaxBodyBytes) throw new InvalidDataException("Micro-server response exceeds the frame limit.");
        byte[] frame = new byte[MicroClientHeader.Size + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(0), MicroClientHeader.SocketFlag);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), requestId);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(8), ident);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(10), param);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(12), Crc32(body));
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(16), body.Length);
        body.CopyTo(frame, MicroClientHeader.Size);
        await stream.WriteAsync(frame, token).ConfigureAwait(false);
        CountSend(frame.Length);
    }

    private static byte[] CompressZlib(byte[] body)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(body);
        return output.ToArray();
    }

    private void CountReceive(int bytes)
    {
        lock (_sync) { _receiveBlocks++; _receiveBytes += bytes; UpdateRates(); }
        PublishCounters();
    }
    private void CountSend(int bytes)
    {
        lock (_sync) { _sendBlocks++; _sendBytes += bytes; UpdateRates(); }
        PublishCounters();
    }
    private void UpdateRates()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = (now - _rateTimestamp) * 1000.0 / Stopwatch.Frequency;
        if (elapsed < 1000) return;
        _rateReceive = (long)((_receiveBytes - _rateReceiveMark) * 1000.0 / elapsed);
        _rateSend = (long)((_sendBytes - _rateSendMark) * 1000.0 / elapsed);
        _rateReceiveMark = _receiveBytes; _rateSendMark = _sendBytes; _rateTimestamp = now;
    }
    private void PublishCounters()
    {
        var sink = CounterSink;
        if (sink is null) return;
        try { sink.Publish(Counters); } catch { }
    }
    private void LogLine(string message, int level)
    {
        try { (Log ?? MicroPortRuntime.Log)?.Invoke(message, level, true); } catch { }
    }

    private const int MaxBodyBytes = 64 * 1024 * 1024;
    private const int MaxPendingBytes = MaxBodyBytes + MicroClientHeader.Size + 16 * 1024;
    private static void EnsureCapacity(ref byte[] buffer, int required)
    {
        if (buffer.Length >= required) return;
        int capacity = buffer.Length;
        while (capacity < required) capacity = checked(Math.Min(MaxPendingBytes, capacity * 2));
        Array.Resize(ref buffer, capacity);
    }

    private static bool TryResolveResourcePath(string root, string relative, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrEmpty(relative) || relative.Contains("..", StringComparison.Ordinal) ||
            relative.Contains(':') || relative[0] is '\\' or '/') return false;
        if (string.IsNullOrWhiteSpace(root)) return false;
        try
        {
            string basePath = Path.GetFullPath(root);
            fullPath = Path.GetFullPath(Path.Combine(basePath, relative));
            string prefix = Path.EndsInDirectorySeparator(basePath) ? basePath : basePath + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        { fullPath = string.Empty; return false; }
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return 0;
        uint crc = 0xDBC66688u ^ 0xFFFFFFFFu;
        foreach (byte b in data) crc = (crc >> 8) ^ CrcTable[(crc ^ b) & 0xff];
        return crc ^ 0xFFFFFFFFu;
    }
    private static readonly uint[] CrcTable = MakeCrcTable();
    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < table.Length; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
            table[n] = c;
        }
        return table;
    }
}

/// <summary>Object-address registry equivalent to Delphi PortServerOf/Release.</summary>
public static class PortListenerRegistry
{
    private sealed class Entry(PortListener listener)
    {
        public PortListener Listener { get; } = listener;
        public object?[] EventSlots { get; } = new object?[2];
    }
    private static readonly ConcurrentDictionary<nint, Entry> Entries = new();

    public static PortListener? PortServerOf(nint objectAddress, IMicroResourceProvider? resources = null)
    {
        if (objectAddress == 0) return null;
        return Entries.GetOrAdd(objectAddress, _ => new Entry(new PortListener(resources))).Listener;
    }
    public static void PortServerRelease(nint objectAddress)
    {
        if (Entries.TryRemove(objectAddress, out var entry)) entry.Listener.Dispose();
    }
    public static void PortSetAddress(nint objectAddress, string value)
    { var listener = PortServerOf(objectAddress); if (listener is not null) listener.Address = value; }
    public static void PortSetPort(nint objectAddress, ushort port)
    { var listener = PortServerOf(objectAddress); if (listener is not null) listener.Port = port; }
    public static bool PortSetRunning(nint objectAddress, bool value)
    {
        var listener = PortServerOf(objectAddress);
        if (listener is null) return false;
        listener.AcceptFilter = MicroPortRuntime.AcceptFilter;
        listener.Log = MicroPortRuntime.Log;
        return listener.SetActive(value);
    }
    public static void PortSetEventHandler(nint objectAddress, object? handler, object? data, int slot)
    {
        if (slot is < 0 or > 1 || objectAddress == 0) return;
        var entry = Entries.GetOrAdd(objectAddress, _ => new Entry(new PortListener()));
        entry.EventSlots[slot] = (handler, data);
        // Event-slot signatures in the recovered Delphi units do not match the actual
        // socket callbacks. Deliberately retain the registration without unsafe invocation.
    }
}

/// <summary>Fixed 12-byte gateway status request/reply record.</summary>
public readonly record struct GateRecord(uint Magic, ushort Ident, ushort Count, ushort Port, ushort Reserved)
{
    public const uint ExpectedMagic = 0xAD62C1C3;
    public const ushort RequestIdent = 100, ReplyIdent = 500;
    public const int Size = 12;
    public static GateRecord Read(ReadOnlySpan<byte> bytes) => new(
        BinaryPrimitives.ReadUInt32LittleEndian(bytes), BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]),
        BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]), BinaryPrimitives.ReadUInt16LittleEndian(bytes[8..]),
        BinaryPrimitives.ReadUInt16LittleEndian(bytes[10..]));
    public void Write(Span<byte> bytes)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[4..], Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[6..], Count);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[8..], Port);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[10..], Reserved);
    }
}

public interface IMicroGateServer
{
    string Address { get; set; }
    ushort Port { get; set; }
    bool Active { get; }
    bool SetActive(bool active);
    void SetEventHandler(int index, object? handler, object? data);
}

/// <summary>12-byte status exchange handler for a gate client's partial TCP reads.</summary>
public sealed class GateProtocolSession : IDisposable
{
    private readonly List<byte> _pending = new();
    private readonly Action<string, int, bool>? _log;
    private readonly Action<GateRecord>? _send;
    private bool _closed;
    public GateProtocolSession(Action<GateRecord> send, Action<string, int, bool>? log = null)
    { _send = send; _log = log; }
    public bool IsClosed => _closed;
    public void Receive(ReadOnlySpan<byte> data)
    {
        if (_closed) return;
        if (_pending.Count + data.Length >= 60)
        { Drop("微端网关发送数据超长，断开连接"); return; }
        foreach (byte value in data) _pending.Add(value);
        while (_pending.Count >= GateRecord.Size)
        {
            byte[] recordBytes = new byte[GateRecord.Size];
            for (int i = 0; i < recordBytes.Length; i++) recordBytes[i] = _pending[i];
            _pending.RemoveRange(0, GateRecord.Size);
            var record = GateRecord.Read(recordBytes);
            if (record.Magic != GateRecord.ExpectedMagic)
            { Drop("微端网关数据包非法，断开连接"); return; }
            if (record.Ident == GateRecord.RequestIdent)
                _send?.Invoke(record with { Ident = GateRecord.ReplyIdent,
                    Count = unchecked((ushort)MicroPortRuntime.UpdateConnections),
                    Port = MicroPortRuntime.UpdateServerPort, Reserved = 0 });
        }
    }
    private void Drop(string message)
    {
        _closed = true;
        try { _log?.Invoke(message, 10, true); } catch { }
    }
    public void Dispose() { _closed = true; _pending.Clear(); }
}

/// <summary>Managed counterpart to the recovered JSocket gate setter functions.</summary>
public static class GatePortAdapter
{
    public static bool PortGateActive(object? value, bool active)
    {
        if (value is not IMicroGateServer server) return false;
        if (server.Address.Length == 0) server.Address = MicroPortRuntime.GateAddress;
        try { return server.SetActive(active) && server.Active == active; }
        catch (SocketException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
    public static void PortGateSetPort(object? value, ushort port)
    { if (value is IMicroGateServer server) server.Port = port; }
    public static void PortGateSetEventHandler(object? value, int index, object? handler, object? data)
    { if (value is IMicroGateServer server) server.SetEventHandler(index, handler, data); }
}

internal static class ActiveAnsiEncoding
{
    private const uint CpAcp = 0;
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return string.Empty;
        if (OperatingSystem.IsWindows())
        {
            byte[] buffer = bytes.ToArray();
            int length = MultiByteToWideChar(CpAcp, 0, buffer, buffer.Length, null, 0);
            if (length > 0)
            {
                var chars = new char[length];
                if (MultiByteToWideChar(CpAcp, 0, buffer, buffer.Length, chars, length) == length)
                    return new string(chars);
            }
        }
        return Encoding.Latin1.GetString(bytes);
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MultiByteToWideChar(uint codePage, uint flags, byte[] source, int sourceLength, [Out] char[]? destination, int destinationLength);
}
