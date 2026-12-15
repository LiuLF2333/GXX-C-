using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.SelGate;

public static class SHSocketConstants
{
    public const int RCVALL_OFF = 0;
    public const int RCVALL_ON = 1;
    public const int RCVALL_SOCKETLEVELONLY = 2;
    public const int BUFFER_FULL_COUNT = 128;
    public const int WRITE_BUF_LOCK_TIMEOUT = 20;
    public const int SLEEP_WAIT_FACTIVE = 5000;
    public const int LISTEN_MAX_USER_COUNT = 200;
    public const int IPTOS_THROUGHPUT = 0x0008;
    public const int SO_CONNDATA = 0x7000, SO_CONNOPT = 0x7001, SO_DISCDATA = 0x7002, SO_DISCOPT = 0x7003;
    public const int SO_CONNDATALEN = 0x7004, SO_CONNOPTLEN = 0x7005, SO_DISCDATALEN = 0x7006, SO_DISCOPTLEN = 0x7007;
    public const int SO_OPENTYPE = 0x7008, SO_MAXDG = 0x7009, SO_MAXPATHDG = 0x700A;
    public const int SO_UPDATE_ACCEPT_CONTEXT = 0x700B, SO_CONNECT_TIME = 0x700C, SO_UPDATE_CONNECT_CONTEXT = 0x7010;
    public const int TCP_BSDURGENT = 0x7000;
    public const uint SIO_KEEPALIVE_VALS = 0x98000004;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TCP_KEEPALIVE
{
    public uint OnOff;
    public uint KeepAliveTime;
    public uint KeepAliveInterval;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TRANSMIT_FILE_BUFFERS
{
    public nint Head;
    public uint HeadLength;
    public nint Tail;
    public uint TailLength;
}

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.Bool)]
public delegate bool LPFN_ACCEPTEX(nint listenSocket, nint acceptSocket, nint outputBuffer,
    uint receiveDataLength, uint localAddressLength, uint remoteAddressLength,
    out uint bytesReceived, nint overlapped);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void LPFN_GETACCEPTEXSOCKADDRS(nint outputBuffer, uint receiveDataLength,
    uint localAddressLength, uint remoteAddressLength, out nint localSockaddr,
    out int localSockaddrLength, out nint remoteSockaddr, out int remoteSockaddrLength);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.Bool)]
public delegate bool LPFN_TRANSMITFILE(nint socket, nint file, uint bytesToWrite,
    uint bytesPerSend, nint overlapped, nint transmitBuffers, uint reserved);

/// <summary>Native WinSock extension exports declared by the Delphi unit.</summary>
public static class WinSockExtensions
{
    public static readonly Guid WSAID_TRANSMITFILE = new("B5367DF0-CBAC-11CF-95CA-00805F48A192");
    public static readonly Guid WSAID_ACCEPTEX = new("B5367DF1-CBAC-11CF-95CA-00805F48A192");
    public static readonly Guid WSAID_GETACCEPTEXSOCKADDRS = new("B5367DF2-CBAC-11CF-95CA-00805F48A192");

    [DllImport("mswsock.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TransmitFile(nint socket, nint file, uint bytesToWrite,
        uint bytesPerSend, nint overlapped, nint transmitBuffers, uint reserved);

    [DllImport("mswsock.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AcceptEx(nint listenSocket, nint acceptSocket, nint outputBuffer,
        uint receiveDataLength, uint localAddressLength, uint remoteAddressLength,
        out uint bytesReceived, nint overlapped);

    [DllImport("mswsock.dll", ExactSpelling = true)]
    public static extern void GetAcceptExSockaddrs(nint outputBuffer, uint receiveDataLength,
        uint localAddressLength, uint remoteAddressLength, out nint localSockaddr,
        out int localSockaddrLength, out nint remoteSockaddr, out int remoteSockaddrLength);
}

/// <summary>System boundary for the legacy socket helpers; fake implementations support deterministic compatibility tests.</summary>
public interface IShSocketRuntime
{
    Socket CreateSocket(AddressFamily family, SocketType type, ProtocolType protocol);
    bool Bind(Socket socket, IPEndPoint endpoint);
    bool Listen(Socket socket, int backlog);
    bool SetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name, object value);
    int GetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name);
    bool SetKeepAliveValues(Socket socket, TCP_KEEPALIVE values);
    void Close(Socket socket);
    int Send(Socket socket, byte[] buffer, int offset, int count);
    int LastError { get; }
    IPAddress[] Resolve(string hostName);
    void Sleep(int milliseconds);
    uint TickCount { get; }
    bool HasPendingMessage { get; }
}

/// <summary>Managed implementation. Winsock startup/cleanup is owned by System.Net.Sockets.</summary>
public sealed class ManagedShSocketRuntime : IShSocketRuntime
{
    private int _lastError;
    public int LastError => Volatile.Read(ref _lastError);
    public uint TickCount => unchecked((uint)Environment.TickCount64);
    public bool HasPendingMessage
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            return PeekMessageW(out _, 0, 0, 0, 0x0000); // PM_NOREMOVE
        }
    }
    public Socket CreateSocket(AddressFamily family, SocketType type, ProtocolType protocol) => Guard(() => new Socket(family, type, protocol));
    public bool Bind(Socket socket, IPEndPoint endpoint) => Try(() => socket.Bind(endpoint));
    public bool Listen(Socket socket, int backlog) => Try(() => socket.Listen(backlog));
    public bool SetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name, object value) => Try(() => socket.SetSocketOption(level, name, value));
    public int GetSocketOption(Socket socket, SocketOptionLevel level, SocketOptionName name)
    {
        try { return (int)socket.GetSocketOption(level, name)!; }
        catch (SocketException ex) { SetError(ex); return -1; }
        catch (ObjectDisposedException) { Volatile.Write(ref _lastError, (int)SocketError.NotSocket); return -1; }
    }
    public bool SetKeepAliveValues(Socket socket, TCP_KEEPALIVE values)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref values, 1)).ToArray();
        return Try(() => socket.IOControl((IOControlCode)SHSocketConstants.SIO_KEEPALIVE_VALS, bytes, null));
    }
    public void Close(Socket socket)
    {
        try { socket.Dispose(); }
        catch (SocketException ex) { SetError(ex); }
    }
    public int Send(Socket socket, byte[] buffer, int offset, int count)
    {
        try { return socket.Send(buffer, offset, count, SocketFlags.None); }
        catch (SocketException ex) { SetError(ex); return -1; }
        catch (ObjectDisposedException) { Volatile.Write(ref _lastError, (int)SocketError.NotSocket); return -1; }
    }
    public IPAddress[] Resolve(string hostName)
    {
        try { return Dns.GetHostAddresses(hostName); }
        catch (SocketException ex) { SetError(ex); return []; }
        catch (ArgumentException) { Volatile.Write(ref _lastError, (int)SocketError.HostNotFound); return []; }
    }
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
    private static T Guard<T>(Func<T> action)
    {
        try { return action(); }
        catch (SocketException ex) { throw new SocketOperationException(ex.SocketErrorCode); }
    }
    private bool Try(Action action)
    {
        try { action(); return true; }
        catch (SocketException ex) { SetError(ex); return false; }
        catch (ObjectDisposedException) { Volatile.Write(ref _lastError, (int)SocketError.NotSocket); return false; }
        catch (ArgumentException) { Volatile.Write(ref _lastError, (int)SocketError.InvalidArgument); return false; }
    }
    private void SetError(SocketException ex) => Volatile.Write(ref _lastError, (int)ex.SocketErrorCode);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public nint HWnd;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public NativePoint Point;
        public uint Private;
    }

    [DllImport("user32.dll", EntryPoint = "PeekMessageW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessageW(out NativeMessage message, nint hWnd, uint min, uint max, uint remove);
}

public sealed class SocketOperationException(SocketError error) : Exception(error.ToString())
{
    public SocketError Error { get; } = error;
}

/// <summary>
/// Managed port of SelGate/SHSocket.pas. Socket instances replace raw Delphi
/// TSocket values; null represents INVALID_SOCKET. All native operations pass
/// through IShSocketRuntime.
/// </summary>
public sealed class SHSocket
{
    private readonly IShSocketRuntime _runtime;
    public SHSocket(IShSocketRuntime? runtime = null) => _runtime = runtime ?? new ManagedShSocketRuntime();

    public Socket? InitUDPSocket(int port = 0)
    {
        var socket = Create(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        if (socket is null || port == 0) return socket;
        if (!_runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true)) return socket; // source exits without closing here
        if (!_runtime.Bind(socket, Any(port))) { FreeSocket(ref socket); return null; }
        return socket;
    }

    public Socket? InitTCPClient(int port = 0)
    {
        var socket = Create(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        if (socket is not null && port != 0 && !_runtime.Bind(socket, Any(port))) FreeSocket(ref socket);
        return socket;
    }

    public Socket? InitTCPServer(int port, bool isReBind = false, bool isWin2kup = true)
    {
        var socket = Create(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        if (socket is null) return null;
        if (isReBind)
        {
            if (!_runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true)) { FreeSocket(ref socket); return null; }
        }
        else if (isWin2kup && !_runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, true))
        {
            FreeSocket(ref socket); return null;
        }
        if (!_runtime.Bind(socket, Any(port)) || !_runtime.Listen(socket, SHSocketConstants.LISTEN_MAX_USER_COUNT))
        {
            FreeSocket(ref socket); return null;
        }
        return socket;
    }

    public void FreeSocket(ref Socket? socket)
    {
        var owned = Interlocked.Exchange(ref socket, null);
        if (owned is null) return;
        SetNoDelay(owned); // historical name; the Delphi helper sets abortive SO_LINGER
        _runtime.Close(owned);
    }

    public bool SetRecvBufSize(Socket socket, int bufSize) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer, bufSize);
    public bool SetSendBufSize(Socket socket, int bufSize) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.SendBuffer, bufSize);
    public int GetSendBufSize(Socket socket) => _runtime.GetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.SendBuffer);
    public int GetRecvBufSize(Socket socket) => _runtime.GetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer);
    public bool SetSendTimeOut(Socket socket, int timeout) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.SendTimeout, timeout);
    public bool SetRecvTimeOut(Socket socket, int timeout) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, timeout);
    public bool SetNoDelay(Socket socket) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.Linger, new LingerOption(true, 0));
    public bool SetNoNagle(Socket socket, bool isDisable = true) => _runtime.SetSocketOption(socket, SocketOptionLevel.Tcp, SocketOptionName.NoDelay, isDisable);
    public bool SetBroadCast(Socket socket, bool isBroadcast) => _runtime.SetSocketOption(socket, SocketOptionLevel.Socket, SocketOptionName.Broadcast, isBroadcast);
    public bool SetKeepALive(Socket socket, uint timeout, uint timePos)
    {
        // Source writes OnOff=1 only; its timeout parameters are unused and the
        // other two local record fields are not initialized by Delphi.
        return _runtime.SetKeepAliveValues(socket, new TCP_KEEPALIVE { OnOff = SHSocketConstants.RCVALL_ON });
    }

    public string GetIPFromName(string hostName)
    {
        var address = _runtime.Resolve(hostName).FirstOrDefault(static value => value.AddressFamily == AddressFamily.InterNetwork);
        return address?.ToString() ?? string.Empty;
    }

    public bool SafeSend(Socket socket, byte[] buffer, int bufferSize)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (bufferSize < 0 || bufferSize > buffer.Length) throw new ArgumentOutOfRangeException(nameof(bufferSize));
        var sent = 0;
        for (var attempt = 0; attempt < SHSocketConstants.BUFFER_FULL_COUNT; attempt++)
        {
            var remaining = bufferSize - sent;
            var count = _runtime.Send(socket, buffer, sent, remaining);
            if (count == remaining) return true;
            if (count > 0 && count < remaining) { sent += count; continue; }
            if (_runtime.LastError == (int)SocketError.WouldBlock)
            {
                _runtime.Sleep(SHSocketConstants.WRITE_BUF_LOCK_TIMEOUT);
                continue;
            }
            return false;
        }
        return false;
    }

    public void SafeSleep(uint timeSleep)
    {
        var start = _runtime.TickCount;
        while (unchecked(_runtime.TickCount - timeSleep) < start)
        {
            // Source's PeekMessage(PM_NOREMOVE) branch immediately exits when
            // the queue is empty, and spins while any message is pending.
            if (!_runtime.HasPendingMessage) return;
        }
    }

    public static ushort CheckSum(ReadOnlySpan<byte> buffer)
    {
        uint sum = 0;
        var i = 0;
        for (; i + 1 < buffer.Length; i += 2)
            sum += (uint)(buffer[i] | (buffer[i + 1] << 8));
        if (i < buffer.Length) sum += buffer[i];
        sum = (sum >> 16) + (sum & 0xFFFF);
        sum = (sum >> 16) + sum;
        return unchecked((ushort)~sum);
    }

    private Socket? Create(AddressFamily family, SocketType type, ProtocolType protocol)
    {
        try { return _runtime.CreateSocket(family, type, protocol); }
        catch (SocketOperationException) { return null; }
        catch (SocketException) { return null; }
    }
    private static IPEndPoint Any(int port) => new(IPAddress.Any, port);
}
