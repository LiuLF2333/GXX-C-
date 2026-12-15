// Managed compatibility layer for the legacy Delphi WinSock2.pas unit.
// The original header was a WinSock 2.2 translation targeting 32-bit Delphi.
// Applications should prefer System.Net.Sockets directly; this file preserves
// the constants and common call shapes used by the old gateway code.
//
// Socket APIs are Windows APIs. The managed wrappers work on .NET-supported
// platforms, while numeric socket option/ioctl values and packed records below
// intentionally preserve the Windows/Delphi ABI and should only be marshalled
// to ws2_32 from a compatible Windows process. TSocket remains UInt32 to mirror
// this source unit's declaration; use SocketHandle for managed native handles.

using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.SelGate;

public static class WinSock2
{
    public const ushort WINSOCK_VERSION = 0x0202;
    public const string WINSOCK2_DLL = "ws2_32.dll";
    public const int FD_SETSIZE = 64;

    // Protocols, socket types, address families, and common ports.
    public const int IPPROTO_IP = 0, IPPROTO_ICMP = 1, IPPROTO_IGMP = 2, IPPROTO_GGP = 3;
    public const int IPPROTO_TCP = 6, IPPROTO_PUP = 12, IPPROTO_UDP = 17, IPPROTO_IDP = 22;
    public const int IPPROTO_ND = 77, IPPROTO_RAW = 255, IPPROTO_MAX = 256;
    public const int SOCK_STREAM = 1, SOCK_DGRAM = 2, SOCK_RAW = 3, SOCK_RDM = 4, SOCK_SEQPACKET = 5;
    public const int AF_UNSPEC = 0, AF_UNIX = 1, AF_INET = 2, AF_INET6 = 23, AF_MAX = 29;
    public const int PF_UNSPEC = AF_UNSPEC, PF_UNIX = AF_UNIX, PF_INET = AF_INET, PF_INET6 = AF_INET6, PF_MAX = AF_MAX;
    public const int IPPORT_ECHO = 7, IPPORT_DISCARD = 9, IPPORT_SYSTAT = 11, IPPORT_DAYTIME = 13;
    public const int IPPORT_NETSTAT = 15, IPPORT_FTP = 21, IPPORT_TELNET = 23, IPPORT_SMTP = 25;
    public const int IPPORT_TIMESERVER = 37, IPPORT_NAMESERVER = 42, IPPORT_WHOIS = 43, IPPORT_MTP = 57;
    public const int IPPORT_TFTP = 69, IPPORT_RJE = 77, IPPORT_FINGER = 79, IPPORT_TTYLINK = 87;
    public const int IPPORT_SUPDUP = 95, IPPORT_EXECSERVER = 512, IPPORT_LOGINSERVER = 513;
    public const int IPPORT_CMDSERVER = 514, IPPORT_EFSSERVER = 520, IPPORT_RESERVED = 1024;

    // BSD socket options and Winsock-specific options.
    public const int SO_DEBUG = 0x0001, SO_ACCEPTCONN = 0x0002, SO_REUSEADDR = 0x0004;
    public const int SO_KEEPALIVE = 0x0008, SO_DONTROUTE = 0x0010, SO_BROADCAST = 0x0020;
    public const int SO_USELOOPBACK = 0x0040, SO_LINGER = 0x0080, SO_OOBINLINE = 0x0100;
    public const int SO_SNDBUF = 0x1001, SO_RCVBUF = 0x1002, SO_SNDLOWAT = 0x1003, SO_RCVLOWAT = 0x1004;
    public const int SO_SNDTIMEO = 0x1005, SO_RCVTIMEO = 0x1006, SO_ERROR = 0x1007, SO_TYPE = 0x1008;
    public const int SO_DONTLINGER = unchecked((int)~SO_LINGER);
    public const int SO_EXCLUSIVEADDRUSE = unchecked((int)~SO_REUSEADDR);
    public const int SO_CONNDATA = 0x7000, SO_CONNOPT = 0x7001, SO_DISCDATA = 0x7002, SO_DISCOPT = 0x7003;
    public const int SO_CONNDATALEN = 0x7004, SO_CONNOPTLEN = 0x7005, SO_DISCDATALEN = 0x7006, SO_DISCOPTLEN = 0x7007;
    public const int SO_OPENTYPE = 0x7008, SO_MAXDG = 0x7009, SO_MAXPATHDG = 0x700A;
    public const int SO_UPDATE_ACCEPT_CONTEXT = 0x700B, SO_CONNECT_TIME = 0x700C;
    public const int TCP_NODELAY = 0x0001, SOL_SOCKET = 0xFFFF;
    public const int MSG_OOB = 0x1, MSG_PEEK = 0x2, MSG_DONTROUTE = 0x4, MSG_INTERRUPT = 0x10, MSG_PARTIAL = 0x8000;
    public const int TF_DISCONNECT = 0x01, TF_REUSE_SOCKET = 0x02, TF_WRITE_BEHIND = 0x04;

    // Network event bits.
    public const int FD_READ_BIT = 0, FD_WRITE_BIT = 1, FD_OOB_BIT = 2, FD_ACCEPT_BIT = 3;
    public const int FD_CONNECT_BIT = 4, FD_CLOSE_BIT = 5, FD_QOS_BIT = 6, FD_GROUP_QOS_BIT = 7;
    public const int FD_MAX_EVENTS = 8;
    public const int FD_READ = 1 << FD_READ_BIT, FD_WRITE = 1 << FD_WRITE_BIT, FD_OOB = 1 << FD_OOB_BIT;
    public const int FD_ACCEPT = 1 << FD_ACCEPT_BIT, FD_CONNECT = 1 << FD_CONNECT_BIT, FD_CLOSE = 1 << FD_CLOSE_BIT;
    public const int FD_QOS = 1 << FD_QOS_BIT, FD_GROUP_QOS = 1 << FD_GROUP_QOS_BIT, FD_ALL_EVENTS = 0xFF;

    // WSA error values (the values are also SocketError enum values on Windows).
    public const int WSABASEERR = 10000;
    public const int WSAEINTR = 10004, WSAEBADF = 10009, WSAEACCES = 10013, WSAEFAULT = 10014;
    public const int WSAEINVAL = 10022, WSAEMFILE = 10024, WSAEWOULDBLOCK = 10035, WSAEINPROGRESS = 10036;
    public const int WSAEALREADY = 10037, WSAENOTSOCK = 10038, WSAEDESTADDRREQ = 10039, WSAEMSGSIZE = 10040;
    public const int WSAEPROTOTYPE = 10041, WSAENOPROTOOPT = 10042, WSAEPROTONOSUPPORT = 10043;
    public const int WSAESOCKTNOSUPPORT = 10044, WSAEOPNOTSUPP = 10045, WSAEPFNOSUPPORT = 10046;
    public const int WSAEAFNOSUPPORT = 10047, WSAEADDRINUSE = 10048, WSAEADDRNOTAVAIL = 10049;
    public const int WSAENETDOWN = 10050, WSAENETUNREACH = 10051, WSAENETRESET = 10052;
    public const int WSAECONNABORTED = 10053, WSAECONNRESET = 10054, WSAENOBUFS = 10055;
    public const int WSAEISCONN = 10056, WSAENOTCONN = 10057, WSAESHUTDOWN = 10058, WSAETOOMANYREFS = 10059;
    public const int WSAETIMEDOUT = 10060, WSAECONNREFUSED = 10061, WSAELOOP = 10062, WSAENAMETOOLONG = 10063;
    public const int WSAEHOSTDOWN = 10064, WSAEHOSTUNREACH = 10065, WSAENOTEMPTY = 10066;
    public const int WSASYSNOTREADY = 10091, WSAVERNOTSUPPORTED = 10092, WSANOTINITIALISED = 10093;
    public const int WSAHOST_NOT_FOUND = 11001, WSATRY_AGAIN = 11002, WSANO_RECOVERY = 11003, WSANO_DATA = 11004;

    public const uint INVALID_SOCKET = uint.MaxValue;
    public const int SOCKET_ERROR = -1;
    public const uint INADDR_ANY = 0x00000000, INADDR_LOOPBACK = 0x7F000001;
    public const uint INADDR_BROADCAST = uint.MaxValue, INADDR_NONE = uint.MaxValue, ADDR_ANY = INADDR_ANY;
    public const int SOMAXCONN = int.MaxValue;

    // ioctl values from winsock2.h. Keep these unsigned because IOC_IN is high-bit set.
    public const uint IOCPARM_MASK = 0x7F, IOC_VOID = 0x20000000, IOC_OUT = 0x40000000, IOC_IN = 0x80000000;
    public const uint IOC_INOUT = IOC_IN | IOC_OUT;
    public const uint FIONREAD = 0x4004667F, FIONBIO = 0x8004667E, FIOASYNC = 0x8004667D;
    public const uint IOC_UNIX = 0x00000000, IOC_WS2 = 0x08000000, IOC_PROTOCOL = 0x10000000, IOC_VENDOR = 0x18000000;
    public const uint SIO_ASSOCIATE_HANDLE = 0x88000001, SIO_ENABLE_CIRCULAR_QUEUEING = 0x28000002;
    public const uint SIO_FIND_ROUTE = 0x48000003, SIO_FLUSH = 0x28000004, SIO_GET_BROADCAST_ADDRESS = 0x48000005;
    public const uint SIO_GET_EXTENSION_FUNCTION_POINTER = 0xC8000006, SIO_GET_QOS = 0xC8000007;
    public const uint SIO_GET_GROUP_QOS = 0xC8000008, SIO_MULTIPOINT_LOOPBACK = 0x88000009;
    public const uint SIO_MULTICAST_SCOPE = 0x8800000A, SIO_SET_QOS = 0x8800000B, SIO_SET_GROUP_QOS = 0x8800000C;
    public const uint SIO_TRANSLATE_HANDLE = 0xC800000D, SIO_ROUTING_INTERFACE_QUERY = 0xC8000014;
    public const uint SIO_ROUTING_INTERFACE_CHANGE = 0x88000015, SIO_ADDRESS_LIST_QUERY = 0x48000016;
    public const uint SIO_ADDRESS_LIST_CHANGE = 0x28000017, SIO_QUERY_TARGET_PNP_HANDLE = 0x48000018;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TTimeVal
    {
        public int tv_sec;
        public int tv_usec;
    }

    // This reproduces the legacy Delphi 32-bit fd_set only. It is not suitable
    // for direct x64 ws2_32 marshalling where SOCKET is pointer-sized.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TFDSet
    {
        public uint fd_count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = FD_SETSIZE)]
        public uint[] fd_array;

        public static TFDSet Create() => new() { fd_count = 0, fd_array = new uint[FD_SETSIZE] };

        public void Add(uint socket)
        {
            fd_array ??= new uint[FD_SETSIZE];
            // Delphi FD_SET appends every occurrence and silently ignores values
            // after its fixed 64-entry array fills.
            if (fd_count >= FD_SETSIZE) return;
            fd_array[fd_count++] = socket;
        }

        public bool Contains(uint socket)
        {
            if (fd_array is null) return false;
            for (var i = 0; i < Math.Min(fd_count, FD_SETSIZE); i++) if (fd_array[i] == socket) return true;
            return false;
        }

        /// <summary>Removes the first matching socket and compacts the remaining entries.</summary>
        public void Remove(uint socket)
        {
            if (fd_array is null) return;
            uint count = Math.Min(fd_count, FD_SETSIZE);
            for (uint i = 0; i < count; i++)
            {
                if (fd_array[i] != socket) continue;
                for (uint j = i; j + 1 < count; j++)
                    fd_array[j] = fd_array[j + 1];
                fd_count--;
                return;
            }
        }

        /// <summary>Matches the Delphi macro: only the logical count is reset.</summary>
        public void Clear() => fd_count = 0;
    }

    // Source-compatible forms of the Delphi FD_* macros for callers that use
    // the WinSock2 unit-level API rather than the TFDSet convenience methods.
    public static void FD_SET(uint socket, ref TFDSet fdSet) => fdSet.Add(socket);
    public static bool FD_ISSET(uint socket, ref TFDSet fdSet) => fdSet.Contains(socket);
    public static void FD_CLR(uint socket, ref TFDSet fdSet) => fdSet.Remove(socket);
    public static void FD_ZERO(ref TFDSet fdSet) => fdSet.Clear();

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TSockAddrIn
    {
        public short sin_family;
        public ushort sin_port; // network byte order
        public uint sin_addr;   // network byte order, stored as native little-endian DWORD
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] sin_zero;

        public static TSockAddrIn From(IPEndPoint endpoint)
        {
            if (endpoint.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("This legacy sockaddr_in represents IPv4 only.", nameof(endpoint));
            return new TSockAddrIn
            {
                sin_family = (short)AF_INET,
                sin_port = HostToNetworkOrder((ushort)endpoint.Port),
                sin_addr = BitConverter.ToUInt32(endpoint.Address.GetAddressBytes()),
                sin_zero = new byte[8]
            };
        }
    }

    public readonly record struct SocketHandle(nint Value);

    [ThreadStatic] private static int _lastError;
    public static int WSAGetLastError() => _lastError;
    public static void WSASetLastError(int error) => _lastError = error;

    // .NET initializes Winsock internally. These calls retain source call-site shape.
    public static int WSAStartup(ushort requestedVersion, out ushort negotiatedVersion)
    {
        negotiatedVersion = WINSOCK_VERSION;
        return requestedVersion == WINSOCK_VERSION ? 0 : WSAVERNOTSUPPORTED;
    }
    public static int WSACleanup() => 0;

    public static Socket CreateSocket(AddressFamily addressFamily, SocketType type, ProtocolType protocol)
        => Guard(() => new Socket(addressFamily, type, protocol));

    public static Socket Accept(Socket listener) => Guard(listener.Accept);
    public static void Bind(Socket socket, EndPoint localEndPoint) => Guard(() => socket.Bind(localEndPoint));
    public static void Connect(Socket socket, EndPoint remoteEndPoint) => Guard(() => socket.Connect(remoteEndPoint));
    public static void Listen(Socket socket, int backlog = SOMAXCONN) => Guard(() => socket.Listen(backlog));
    public static int Send(Socket socket, byte[] buffer, SocketFlags flags = SocketFlags.None)
        => Guard(() => socket.Send(buffer, flags));
    public static int Receive(Socket socket, byte[] buffer, SocketFlags flags = SocketFlags.None)
        => Guard(() => socket.Receive(buffer, flags));
    public static void Shutdown(Socket socket, SocketShutdown how) => Guard(() => socket.Shutdown(how));
    public static void CloseSocket(Socket socket) => Guard(socket.Dispose);
    public static bool Poll(Socket socket, TimeSpan timeout, SelectMode mode)
        => Guard(() => socket.Poll(ToMicroseconds(timeout), mode));

    public static void Select(IList? read, IList? write, IList? error, TimeSpan timeout)
        => Guard(() => Socket.Select(read, write, error, ToMicroseconds(timeout)));

    public static void SetNonBlocking(Socket socket, bool enabled) => Guard(() => socket.Blocking = !enabled);
    public static void SetReuseAddress(Socket socket, bool enabled)
        => Guard(() => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, enabled));
    public static void SetKeepAlive(Socket socket, bool enabled)
        => Guard(() => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, enabled));
    public static void SetNoDelay(Socket socket, bool enabled)
    {
        if (socket.SocketType != SocketType.Stream) throw new ArgumentException("TCP_NODELAY only applies to stream sockets.", nameof(socket));
        Guard(() => socket.NoDelay = enabled);
    }

    public static ushort HostToNetworkOrder(ushort value)
        => BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;
    public static uint HostToNetworkOrder(uint value)
        => BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;
    public static ushort NetworkToHostOrder(ushort value) => HostToNetworkOrder(value);
    public static uint NetworkToHostOrder(uint value) => HostToNetworkOrder(value);

    // Legacy inet_addr returns an IPv4 address in network-byte memory order.
    public static uint InetAddr(string address)
    {
        if (!IPAddress.TryParse(address, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            return INADDR_NONE;
        return BitConverter.ToUInt32(parsed.GetAddressBytes());
    }

    public static string? InetNtoa(uint networkOrderAddress)
        => new IPAddress(BitConverter.GetBytes(networkOrderAddress)).ToString();

    private static int ToMicroseconds(TimeSpan timeout)
    {
        if (timeout == Timeout.InfiniteTimeSpan) return -1;
        var micros = timeout.TotalMilliseconds * 1000.0;
        return micros >= int.MaxValue ? int.MaxValue : Math.Max(0, (int)micros);
    }

    private static T Guard<T>(Func<T> operation)
    {
        try { var value = operation(); _lastError = 0; return value; }
        catch (SocketException ex) { _lastError = (int)ex.SocketErrorCode; throw; }
    }

    private static void Guard(Action operation)
    {
        try { operation(); _lastError = 0; }
        catch (SocketException ex) { _lastError = (int)ex.SocketErrorCode; throw; }
    }
}
