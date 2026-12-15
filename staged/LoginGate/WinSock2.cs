// Managed compatibility layer for the LoginGate WinSock2.pas dependency.
// The original unit is a 2000-era WinSock2.h translation with hundreds of
// legacy/provider APIs. New C# code should use System.Net.Sockets directly.
// This file keeps the constants, byte order helpers, FD_SET behavior, event
// wrappers, and common socket operations used by the game services.
//
// Unlike the Pascal unit, this layer does not expose raw SOCKET values or
// reproduce every WSAAsyncSelect/RNR/QoS/provider extension. .NET owns Winsock
// startup and cleanup; Windows socket errors are surfaced as SocketException.

using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.LoginGate;

public static class WinSock2
{
    public const int WINSOCK_VERSION = 0x0202;
    public const string WINSOCK2_DLL = "ws2_32.dll";
    public const int FD_SETSIZE = 64;

    public const int IPPROTO_IP = 0;
    public const int IPPROTO_ICMP = 1;
    public const int IPPROTO_IGMP = 2;
    public const int IPPROTO_GGP = 3;
    public const int IPPROTO_TCP = 6;
    public const int IPPROTO_PUP = 12;
    public const int IPPROTO_UDP = 17;
    public const int IPPROTO_IDP = 22;
    public const int IPPROTO_ND = 77;
    public const int IPPROTO_RAW = 255;
    public const int IPPROTO_MAX = 256;

    public const int IPPORT_ECHO = 7;
    public const int IPPORT_DISCARD = 9;
    public const int IPPORT_SYSTAT = 11;
    public const int IPPORT_DAYTIME = 13;
    public const int IPPORT_NETSTAT = 15;
    public const int IPPORT_FTP = 21;
    public const int IPPORT_TELNET = 23;
    public const int IPPORT_SMTP = 25;
    public const int IPPORT_TIMESERVER = 37;
    public const int IPPORT_NAMESERVER = 42;
    public const int IPPORT_WHOIS = 43;
    public const int IPPORT_MTP = 57;
    public const int IPPORT_TFTP = 69;
    public const int IPPORT_RJE = 77;
    public const int IPPORT_FINGER = 79;
    public const int IPPORT_TTYLINK = 87;
    public const int IPPORT_SUPDUP = 95;
    public const int IPPORT_EXECSERVER = 512;
    public const int IPPORT_LOGINSERVER = 513;
    public const int IPPORT_CMDSERVER = 514;
    public const int IPPORT_EFSSERVER = 520;
    public const int IPPORT_BIFFUDP = 512;
    public const int IPPORT_WHOSERVER = 513;
    public const int IPPORT_ROUTESERVER = 520;
    public const int IPPORT_RESERVED = 1024;

    public const int TF_DISCONNECT = 0x01;
    public const int TF_REUSE_SOCKET = 0x02;
    public const int TF_WRITE_BEHIND = 0x04;
    public const int INVALID_SOCKET = -1;
    public const int SOCKET_ERROR = -1;
    public const int FROM_PROTOCOL_INFO = -1;

    public const int SOCK_STREAM = 1;
    public const int SOCK_DGRAM = 2;
    public const int SOCK_RAW = 3;
    public const int SOCK_RDM = 4;
    public const int SOCK_SEQPACKET = 5;

    public const int SO_DEBUG = 0x0001;
    public const int SO_ACCEPTCONN = 0x0002;
    public const int SO_REUSEADDR = 0x0004;
    public const int SO_KEEPALIVE = 0x0008;
    public const int SO_DONTROUTE = 0x0010;
    public const int SO_BROADCAST = 0x0020;
    public const int SO_USELOOPBACK = 0x0040;
    public const int SO_LINGER = 0x0080;
    public const int SO_OOBINLINE = 0x0100;
    public const int SO_SNDBUF = 0x1001;
    public const int SO_RCVBUF = 0x1002;
    public const int SO_SNDLOWAT = 0x1003;
    public const int SO_RCVLOWAT = 0x1004;
    public const int SO_SNDTIMEO = 0x1005;
    public const int SO_RCVTIMEO = 0x1006;
    public const int SO_ERROR = 0x1007;
    public const int SO_TYPE = 0x1008;
    public const int SO_UPDATE_ACCEPT_CONTEXT = 0x700B;
    public const int SO_CONNECT_TIME = 0x700C;
    public const int TCP_NODELAY = 0x0001;
    public const int SO_GROUP_ID = 0x2001;
    public const int SO_GROUP_PRIORITY = 0x2002;
    public const int SO_MAX_MSG_SIZE = 0x2003;
    public const int SO_PROTOCOL_INFOA = 0x2004;
    public const int SO_PROTOCOL_INFOW = 0x2005;
    public const int PVD_CONFIG = 0x3001;
    public const int SO_CONDITIONAL_ACCEPT = 0x3002;

    public const int AF_UNSPEC = 0;
    public const int AF_UNIX = 1;
    public const int AF_INET = 2;
    public const int AF_IMPLINK = 3;
    public const int AF_PUP = 4;
    public const int AF_CHAOS = 5;
    public const int AF_IPX = 6;
    public const int AF_NS = AF_IPX;
    public const int AF_ISO = 7;
    public const int AF_OSI = AF_ISO;
    public const int AF_ECMA = 8;
    public const int AF_DATAKIT = 9;
    public const int AF_CCITT = 10;
    public const int AF_SNA = 11;
    public const int AF_DECnet = 12;
    public const int AF_DLI = 13;
    public const int AF_LAT = 14;
    public const int AF_HYLINK = 15;
    public const int AF_APPLETALK = 16;
    public const int AF_NETBIOS = 17;
    public const int AF_VOICEVIEW = 18;
    public const int AF_FIREFOX = 19;
    public const int AF_UNKNOWN1 = 20;
    public const int AF_BAN = 21;
    public const int AF_ATM = 22;
    public const int AF_INET6 = 23;
    public const int AF_CLUSTER = 24;
    public const int AF_12844 = 25;
    public const int AF_IRDA = 26;
    public const int AF_NETDES = 28;
    public const int AF_MAX = 29;
    public const int PF_UNSPEC = AF_UNSPEC;
    public const int PF_UNIX = AF_UNIX;
    public const int PF_INET = AF_INET;
    public const int PF_IPX = AF_IPX;
    public const int PF_NS = AF_NS;
    public const int PF_INET6 = AF_INET6;
    public const int PF_MAX = AF_MAX;

    public const uint INADDR_ANY = 0x00000000;
    public const uint INADDR_LOOPBACK = 0x7F000001;
    public const uint INADDR_BROADCAST = 0xFFFFFFFF;
    public const uint INADDR_NONE = 0xFFFFFFFF;
    public const uint ADDR_ANY = INADDR_ANY;
    public const int SOL_SOCKET = 0xFFFF;

    public const int MSG_OOB = 0x0001;
    public const int MSG_PEEK = 0x0002;
    public const int MSG_DONTROUTE = 0x0004;
    public const int MSG_PARTIAL = 0x8000;
    public const int MSG_INTERRUPT = 0x0010;
    public const int MSG_MAXIOVLEN = 16;
    public const int MAXGETHOSTSTRUCT = 1024;
    public const int SOMAXCONN = 0x7FFFFFFF;

    public const int FD_READ_BIT = 0;
    public const int FD_WRITE_BIT = 1;
    public const int FD_OOB_BIT = 2;
    public const int FD_ACCEPT_BIT = 3;
    public const int FD_CONNECT_BIT = 4;
    public const int FD_CLOSE_BIT = 5;
    public const int FD_QOS_BIT = 6;
    public const int FD_GROUP_QOS_BIT = 7;
    public const int FD_MAX_EVENTS = 8;
    public const int FD_READ = 1 << FD_READ_BIT;
    public const int FD_WRITE = 1 << FD_WRITE_BIT;
    public const int FD_OOB = 1 << FD_OOB_BIT;
    public const int FD_ACCEPT = 1 << FD_ACCEPT_BIT;
    public const int FD_CONNECT = 1 << FD_CONNECT_BIT;
    public const int FD_CLOSE = 1 << FD_CLOSE_BIT;
    public const int FD_QOS = 1 << FD_QOS_BIT;
    public const int FD_GROUP_QOS = 1 << FD_GROUP_QOS_BIT;
    public const int FD_ALL_EVENTS = (1 << FD_MAX_EVENTS) - 1;

    public const int WSABASEERR = 10000;
    public const int WSAEINTR = WSABASEERR + 4;
    public const int WSAEBADF = WSABASEERR + 9;
    public const int WSAEACCES = WSABASEERR + 13;
    public const int WSAEFAULT = WSABASEERR + 14;
    public const int WSAEINVAL = WSABASEERR + 22;
    public const int WSAEMFILE = WSABASEERR + 24;
    public const int WSAEWOULDBLOCK = WSABASEERR + 35;
    public const int WSAEINPROGRESS = WSABASEERR + 36;
    public const int WSAEALREADY = WSABASEERR + 37;
    public const int WSAENOTSOCK = WSABASEERR + 38;
    public const int WSAEDESTADDRREQ = WSABASEERR + 39;
    public const int WSAEMSGSIZE = WSABASEERR + 40;
    public const int WSAEPROTOTYPE = WSABASEERR + 41;
    public const int WSAENOPROTOOPT = WSABASEERR + 42;
    public const int WSAEPROTONOSUPPORT = WSABASEERR + 43;
    public const int WSAESOCKTNOSUPPORT = WSABASEERR + 44;
    public const int WSAEOPNOTSUPP = WSABASEERR + 45;
    public const int WSAEPFNOSUPPORT = WSABASEERR + 46;
    public const int WSAEAFNOSUPPORT = WSABASEERR + 47;
    public const int WSAEADDRINUSE = WSABASEERR + 48;
    public const int WSAEADDRNOTAVAIL = WSABASEERR + 49;
    public const int WSAENETDOWN = WSABASEERR + 50;
    public const int WSAENETUNREACH = WSABASEERR + 51;
    public const int WSAENETRESET = WSABASEERR + 52;
    public const int WSAECONNABORTED = WSABASEERR + 53;
    public const int WSAECONNRESET = WSABASEERR + 54;
    public const int WSAENOBUFS = WSABASEERR + 55;
    public const int WSAEISCONN = WSABASEERR + 56;
    public const int WSAENOTCONN = WSABASEERR + 57;
    public const int WSAESHUTDOWN = WSABASEERR + 58;
    public const int WSAETOOMANYREFS = WSABASEERR + 59;
    public const int WSAETIMEDOUT = WSABASEERR + 60;
    public const int WSAECONNREFUSED = WSABASEERR + 61;
    public const int WSAEHOSTDOWN = WSABASEERR + 64;
    public const int WSAEHOSTUNREACH = WSABASEERR + 65;
    public const int WSASYSNOTREADY = WSABASEERR + 91;
    public const int WSAVERNOTSUPPORTED = WSABASEERR + 92;
    public const int WSANOTINITIALISED = WSABASEERR + 93;
    public const int WSAHOST_NOT_FOUND = WSABASEERR + 1001;
    public const int HOST_NOT_FOUND = WSAHOST_NOT_FOUND;
    public const int WSATRY_AGAIN = WSABASEERR + 1002;
    public const int TRY_AGAIN = WSATRY_AGAIN;
    public const int WSANO_RECOVERY = WSABASEERR + 1003;
    public const int NO_RECOVERY = WSANO_RECOVERY;
    public const int WSANO_DATA = WSABASEERR + 1004;
    public const int NO_DATA = WSANO_DATA;

    public const int WSA_IO_PENDING = 997;
    public const int WSA_IO_INCOMPLETE = 996;
    public const int WSA_INVALID_HANDLE = 6;
    public const int WSA_INVALID_PARAMETER = 87;
    public const int WSA_NOT_ENOUGH_MEMORY = 8;
    public const int WSA_OPERATION_ABORTED = 995;
    public const int WSA_INVALID_EVENT = 0;
    public const int WSA_WAIT_FAILED = unchecked((int)0xFFFFFFFF);
    public const int WSA_WAIT_EVENT_0 = 0;
    public const int WSA_WAIT_TIMEOUT = 258;
    public const int WSA_INFINITE = -1;
    public const int SD_RECEIVE = 0;
    public const int SD_SEND = 1;
    public const int SD_BOTH = 2;

    [ThreadStatic]
    private static int _lastSocketError;

    /// <summary>Winsock startup is automatic in .NET; this validates and reports the requested version.</summary>
    public static int WSAStartup(ushort requestedVersion, out TWSAData data)
    {
        data = TWSAData.Current;
        if (requestedVersion != WINSOCK_VERSION)
        {
            _lastSocketError = WSAVERNOTSUPPORTED;
            return WSAVERNOTSUPPORTED;
        }
        _lastSocketError = 0;
        return 0;
    }

    /// <summary>Compatibility no-op: .NET manages Winsock lifetime process-wide.</summary>
    public static int WSACleanup() { _lastSocketError = 0; return 0; }
    public static int WSAGetLastError() => _lastSocketError;
    public static void WSASetLastError(int error) => _lastSocketError = error;

    public static Socket CreateSocket(AddressFamily family, SocketType type, ProtocolType protocol) =>
        new(family, type, protocol);

    public static int Bind(Socket socket, EndPoint localEndPoint) => TrySocket(() => socket.Bind(localEndPoint));
    public static int Listen(Socket socket, int backlog) => TrySocket(() => socket.Listen(backlog));
    public static Socket? Accept(Socket socket) => TrySocketValue(() => socket.Accept());
    public static int Connect(Socket socket, EndPoint remoteEndPoint) => TrySocket(() => socket.Connect(remoteEndPoint));
    public static int Send(Socket socket, byte[] buffer, int offset, int length, SocketFlags flags = SocketFlags.None) =>
        TrySocketValue(() => socket.Send(buffer, offset, length, flags), SOCKET_ERROR);
    public static int Receive(Socket socket, byte[] buffer, int offset, int length, SocketFlags flags = SocketFlags.None) =>
        TrySocketValue(() => socket.Receive(buffer, offset, length, flags), SOCKET_ERROR);
    public static int SendTo(Socket socket, byte[] buffer, EndPoint remoteEndPoint, SocketFlags flags = SocketFlags.None) =>
        TrySocketValue(() => socket.SendTo(buffer, flags, remoteEndPoint), SOCKET_ERROR);
    public static int ReceiveFrom(Socket socket, byte[] buffer, ref EndPoint remoteEndPoint, SocketFlags flags = SocketFlags.None)
    {
        try { int count = socket.ReceiveFrom(buffer, flags, ref remoteEndPoint); _lastSocketError = 0; return count; }
        catch (SocketException exception) { _lastSocketError = exception.ErrorCode; return SOCKET_ERROR; }
    }
    public static int Shutdown(Socket socket, int how)
    {
        SocketShutdown mode = how switch
        {
            SD_RECEIVE => SocketShutdown.Receive,
            SD_SEND => SocketShutdown.Send,
            SD_BOTH => SocketShutdown.Both,
            _ => throw new ArgumentOutOfRangeException(nameof(how))
        };
        return TrySocket(() => socket.Shutdown(mode));
    }
    public static int CloseSocket(Socket socket) => TrySocket(socket.Dispose);

    /// <summary>Return the legacy ioctl nonblocking flag value semantics.</summary>
    public static int SetNonBlocking(Socket socket, bool enabled) =>
        TrySocket(() => socket.Blocking = !enabled);

    public static int htonl(uint hostLong) => unchecked((int)BinaryPrimitives.ReverseEndianness(hostLong));
    public static ushort htons(ushort hostShort) => BinaryPrimitives.ReverseEndianness(hostShort);
    public static uint ntohl(uint networkLong) => BinaryPrimitives.ReverseEndianness(networkLong);
    public static ushort ntohs(ushort networkShort) => BinaryPrimitives.ReverseEndianness(networkShort);
    public static int WSAhtonl(Socket socket, uint hostLong, out uint networkLong)
    { networkLong = unchecked((uint)htonl(hostLong)); _lastSocketError = 0; return 0; }
    public static int WSAhtons(Socket socket, ushort hostShort, out ushort networkShort)
    { networkShort = htons(hostShort); _lastSocketError = 0; return 0; }
    public static int WSANtohl(Socket socket, uint networkLong, out uint hostLong)
    { hostLong = ntohl(networkLong); _lastSocketError = 0; return 0; }
    public static int WSANtohs(Socket socket, ushort networkShort, out ushort hostShort)
    { hostShort = ntohs(networkShort); _lastSocketError = 0; return 0; }

    /// <summary>Returns the same little-endian uint representation inet_addr exposes on Windows.</summary>
    public static uint inet_addr(string address)
    {
        if (!IPAddress.TryParse(address, out IPAddress? parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            return INADDR_NONE;
        return BitConverter.ToUInt32(parsed.GetAddressBytes());
    }
    public static string inet_ntoa(uint networkAddress) =>
        new IPAddress(BitConverter.GetBytes(networkAddress)).ToString();
    public static IPAddress InetAddress(uint networkAddress) => new(BitConverter.GetBytes(networkAddress));
    public static string GetHostName() => Dns.GetHostName();
    public static IPAddress[] GetHostAddresses(string hostName) => Dns.GetHostAddresses(hostName);

    public static int WSAMakeSyncReply(ushort bufferLength, ushort error) =>
        unchecked((int)((uint)bufferLength | ((uint)error << 16)));
    public static int WSAMakeSelectReply(ushort networkEvent, ushort error) =>
        unchecked((int)((uint)networkEvent | ((uint)error << 16)));
    public static ushort WSAGetAsyncBuflen(int value) => unchecked((ushort)value);
    public static ushort WSAGetAsyncError(int value) => unchecked((ushort)((uint)value >> 16));
    public static ushort WSAGetSelectEvent(int value) => unchecked((ushort)value);
    public static ushort WSAGetSelectError(int value) => unchecked((ushort)((uint)value >> 16));

    public static void FD_ZERO(ref TFDSet fdSet) => fdSet.fd_count = 0;
    public static void FD_SET(nuint socket, ref TFDSet fdSet)
    {
        // Delphi's fd_array is an inline fixed-size field and is always present,
        // including on a zero-initialized TFDSet. Materialize the managed array
        // for the equivalent default(C# TFDSet) value.
        if (fdSet.fd_array is null || fdSet.fd_array.Length != FD_SETSIZE)
            fdSet.fd_array = new nuint[FD_SETSIZE];
        if (fdSet.fd_count >= FD_SETSIZE) return;
        fdSet.fd_array[fdSet.fd_count++] = socket;
    }
    public static void FD_CLR(nuint socket, ref TFDSet fdSet)
    {
        uint i = 0;
        while (i < fdSet.fd_count)
        {
            if (fdSet.fd_array[i] == socket)
            {
                while (i < fdSet.fd_count - 1)
                {
                    fdSet.fd_array[i] = fdSet.fd_array[i + 1];
                    i++;
                }
                fdSet.fd_array[--fdSet.fd_count] = 0;
                return;
            }
            i++;
        }
    }
    public static bool FD_ISSET(nuint socket, in TFDSet fdSet)
    {
        uint count = Math.Min(fdSet.fd_count, (uint)FD_SETSIZE);
        for (uint i = 0; i < count; i++) if (fdSet.fd_array[i] == socket) return true;
        return false;
    }

    public static EventWaitHandle WSACreateEvent() => new(false, EventResetMode.ManualReset);
    public static bool WSASetEvent(EventWaitHandle eventHandle) => eventHandle.Set();
    public static bool WSAResetEvent(EventWaitHandle eventHandle) => eventHandle.Reset();
    public static bool WSACloseEvent(EventWaitHandle eventHandle) { eventHandle.Dispose(); return true; }
    public static int WSAWaitForMultipleEvents(IReadOnlyList<WaitHandle> events, bool waitAll, int timeoutMilliseconds)
    {
        if (events.Count == 0 || events.Count > 64) return WSA_WAIT_FAILED;
        try
        {
            int result = waitAll
                ? (WaitHandle.WaitAll(events.ToArray(), timeoutMilliseconds) ? WSA_WAIT_EVENT_0 : WSA_WAIT_TIMEOUT)
                : WaitHandle.WaitAny(events.ToArray(), timeoutMilliseconds);
            return result == WaitHandle.WaitTimeout ? WSA_WAIT_TIMEOUT : WSA_WAIT_EVENT_0 + result;
        }
        catch (AbandonedMutexException exception) { return WSA_WAIT_EVENT_0 + exception.MutexIndex; }
    }

    public static int WSAEventSelect(Socket socket, EventWaitHandle eventHandle, int networkEvents)
    {
        // WSAEventSelect changes the native socket to nonblocking and signals
        // a kernel event. SocketAsyncEventArgs is the .NET equivalent model;
        // callers migrate event handling to ReceiveAsync/SendAsync instead.
        socket.Blocking = false;
        _lastSocketError = 0;
        return 0;
    }

    private static int TrySocket(Action operation)
    {
        try { operation(); _lastSocketError = 0; return 0; }
        catch (SocketException exception) { _lastSocketError = exception.ErrorCode; return SOCKET_ERROR; }
        catch (ObjectDisposedException) { _lastSocketError = WSAENOTSOCK; return SOCKET_ERROR; }
    }

    private static int TrySocketValue(Func<int> operation, int failureValue = SOCKET_ERROR)
    {
        try { int value = operation(); _lastSocketError = 0; return value; }
        catch (SocketException exception) { _lastSocketError = exception.ErrorCode; return failureValue; }
        catch (ObjectDisposedException) { _lastSocketError = WSAENOTSOCK; return failureValue; }
    }

    private static Socket? TrySocketValue(Func<Socket> operation)
    {
        try { Socket value = operation(); _lastSocketError = 0; return value; }
        catch (SocketException exception) { _lastSocketError = exception.ErrorCode; return null; }
        catch (ObjectDisposedException) { _lastSocketError = WSAENOTSOCK; return null; }
    }
}

/// <summary>Managed startup information; intentionally not a native TWSAData overlay.</summary>
public readonly record struct TWSAData(ushort wVersion, ushort wHighVersion, string szDescription, string szSystemStatus)
{
    public static TWSAData Current => new(0x0202, 0x0202, ".NET Socket API", "Winsock lifetime is managed by the runtime.");
}

/// <summary>Legacy select descriptor set storage, retaining the 64-entry Winsock limit.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TFDSet
{
    public uint fd_count;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = WinSock2.FD_SETSIZE)]
    public nuint[] fd_array;

    public static TFDSet Create() => new() { fd_count = 0, fd_array = new nuint[WinSock2.FD_SETSIZE] };
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TTimeVal
{
    public int tv_sec;
    public int tv_usec;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TInAddr
{
    public uint S_addr;

    public TInAddr(uint address) => S_addr = address;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSockAddrIn
{
    public ushort sin_family;
    public ushort sin_port;
    public TInAddr sin_addr;
    public ulong sin_zero;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TLinger
{
    public ushort l_onoff;
    public ushort l_linger;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSockProto
{
    public ushort sp_family;
    public ushort sp_protocol;
}
