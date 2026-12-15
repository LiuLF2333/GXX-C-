// Compatibility layer for the WinSock2.pas unit used by the legacy client.
// Raw WinSock entry points are Windows-only. New code should use System.Net.Sockets.
// The original Delphi unit packs many records with ALIGN OFF and assumes 32-bit
// SOCKET values. LegacyFdSet32 is provided only for that wire/ABI shape; it is not
// a valid native fd_set on 64-bit Windows.

using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

public static class WinSock2
{
    public const ushort WINSOCK_VERSION = 0x0202;
    public const string WINSOCK2_DLL = "ws2_32.dll";
    public const int FD_SETSIZE = 64;
    public const int INVALID_SOCKET = -1;
    public const int SOCKET_ERROR = -1;

    public const int SOCK_STREAM = 1, SOCK_DGRAM = 2, SOCK_RAW = 3, SOCK_RDM = 4, SOCK_SEQPACKET = 5;
    public const int IPPROTO_IP = 0, IPPROTO_ICMP = 1, IPPROTO_IGMP = 2, IPPROTO_GGP = 3;
    public const int IPPROTO_TCP = 6, IPPROTO_PUP = 12, IPPROTO_UDP = 17, IPPROTO_IDP = 22;
    public const int IPPROTO_ND = 77, IPPROTO_RAW = 255, IPPROTO_MAX = 256;
    public const int AF_UNSPEC = 0, AF_UNIX = 1, AF_INET = 2, AF_IPX = 6, AF_NS = AF_IPX, AF_ISO = 7;
    public const int AF_OSI = AF_ISO, AF_APPLETALK = 16, AF_NETBIOS = 17, AF_INET6 = 23, AF_MAX = 29;
    public const int PF_UNSPEC = AF_UNSPEC, PF_UNIX = AF_UNIX, PF_INET = AF_INET, PF_IPX = AF_IPX, PF_INET6 = AF_INET6;

    public const int IPPORT_ECHO = 7, IPPORT_DISCARD = 9, IPPORT_SYSTAT = 11, IPPORT_DAYTIME = 13;
    public const int IPPORT_NETSTAT = 15, IPPORT_FTP = 21, IPPORT_TELNET = 23, IPPORT_SMTP = 25;
    public const int IPPORT_TIMESERVER = 37, IPPORT_NAMESERVER = 42, IPPORT_WHOIS = 43, IPPORT_MTP = 57;
    public const int IPPORT_TFTP = 69, IPPORT_RJE = 77, IPPORT_FINGER = 79, IPPORT_TTYLINK = 87;
    public const int IPPORT_SUPDUP = 95, IPPORT_EXECSERVER = 512, IPPORT_LOGINSERVER = 513;
    public const int IPPORT_CMDSERVER = 514, IPPORT_EFSSERVER = 520, IPPORT_RESERVED = 1024;
    public const uint INADDR_ANY = 0, INADDR_LOOPBACK = 0x7F000001, INADDR_BROADCAST = 0xFFFFFFFF, INADDR_NONE = 0xFFFFFFFF;

    public const int SO_DEBUG = 0x0001, SO_ACCEPTCONN = 0x0002, SO_REUSEADDR = 0x0004, SO_KEEPALIVE = 0x0008;
    public const int SO_DONTROUTE = 0x0010, SO_BROADCAST = 0x0020, SO_USELOOPBACK = 0x0040;
    public const int SO_LINGER = 0x0080, SO_OOBINLINE = 0x0100;
    public const int SO_DONTLINGER = unchecked((int)0xFFFFFF7F), SO_EXCLUSIVEADDRUSE = unchecked((int)0xFFFFFFFB);
    public const int SO_SNDBUF = 0x1001, SO_RCVBUF = 0x1002, SO_SNDLOWAT = 0x1003, SO_RCVLOWAT = 0x1004;
    public const int SO_SNDTIMEO = 0x1005, SO_RCVTIMEO = 0x1006, SO_ERROR = 0x1007, SO_TYPE = 0x1008;
    public const int SO_UPDATE_ACCEPT_CONTEXT = 0x700B, SO_CONNECT_TIME = 0x700C, TCP_NODELAY = 1, SOL_SOCKET = 0xFFFF;
    public const int MSG_OOB = 1, MSG_PEEK = 2, MSG_DONTROUTE = 4, MSG_PARTIAL = 0x8000, MSG_INTERRUPT = 0x10, MSG_MAXIOVLEN = 16;
    public const int SD_RECEIVE = 0, SD_SEND = 1, SD_BOTH = 2;
    public const int SOCKADDR_IN_SIZE = 16;

    public const uint IOC_VOID = 0x20000000, IOC_OUT = 0x40000000, IOC_IN = 0x80000000, IOC_INOUT = IOC_IN | IOC_OUT;
    public const uint FIONREAD = IOC_OUT | (4u << 16) | ((uint)'f' << 8) | 127u;
    public const uint FIONBIO = IOC_IN | (4u << 16) | ((uint)'f' << 8) | 126u;
    public const uint FIOASYNC = IOC_IN | (4u << 16) | ((uint)'f' << 8) | 125u;
    public const uint IOC_UNIX = 0x00000000;
    public const uint IOC_WS2 = 0x08000000, IOC_PROTOCOL = 0x10000000, IOC_VENDOR = 0x18000000;
    public const uint SIO_ENABLE_CIRCULAR_QUEUEING = 2u | IOC_WS2;
    public const uint SIO_FIND_ROUTE = 3u | IOC_WS2 | IOC_OUT;
    public const uint SIO_FLUSH = 4u | IOC_WS2;
    public const uint SIO_GET_BROADCAST_ADDRESS = 5u | IOC_WS2 | IOC_OUT;
    public const uint SIO_GET_EXTENSION_FUNCTION_POINTER = 6u | IOC_WS2 | IOC_INOUT;
    public const uint SIO_ASSOCIATE_HANDLE = 1u | IOC_WS2 | IOC_IN;
    public const uint SIO_GET_QOS = 7u | IOC_WS2 | IOC_INOUT;
    public const uint SIO_ROUTING_INTERFACE_QUERY = 20u | IOC_WS2 | IOC_INOUT;
    public const uint SIO_ROUTING_INTERFACE_CHANGE = 21u | IOC_WS2 | IOC_IN;
    public const uint SIO_ADDRESS_LIST_QUERY = 22u | IOC_WS2 | IOC_OUT;
    public const uint SIO_ADDRESS_LIST_CHANGE = 23u | IOC_WS2;
    public const uint SIO_QUERY_TARGET_PNP_HANDLE = 24u | IOC_WS2 | IOC_OUT;

    public const int FD_READ_BIT = 0, FD_WRITE_BIT = 1, FD_OOB_BIT = 2, FD_ACCEPT_BIT = 3;
    public const int FD_CONNECT_BIT = 4, FD_CLOSE_BIT = 5, FD_QOS_BIT = 6, FD_GROUP_QOS_BIT = 7, FD_MAX_EVENTS = 8;
    public const int FD_READ = 1 << FD_READ_BIT, FD_WRITE = 1 << FD_WRITE_BIT, FD_OOB = 1 << FD_OOB_BIT;
    public const int FD_ACCEPT = 1 << FD_ACCEPT_BIT, FD_CONNECT = 1 << FD_CONNECT_BIT, FD_CLOSE = 1 << FD_CLOSE_BIT;
    public const int FD_QOS = 1 << FD_QOS_BIT, FD_GROUP_QOS = 1 << FD_GROUP_QOS_BIT, FD_ALL_EVENTS = 0xFF;
    public const int SG_UNCONSTRAINED_GROUP = 1, SG_CONSTRAINED_GROUP = 2;
    public const int MAX_PROTOCOL_CHAIN = 7, WSAPROTOCOL_LEN = 255;
    public const int PFL_MULTIPLE_PROTO_ENTRIES = 0x00000001;
    public const int PFL_RECOMMENDED_PROTO_ENTRY = 0x00000002;
    public const int PFL_HIDDEN = 0x00000004;
    public const int PFL_MATCHES_PROTOCOL_ZERO = 0x00000008;
    public const int WSA_FLAG_OVERLAPPED = 0x01;
    public const int WSA_FLAG_MULTIPOINT_C_ROOT = 0x02;
    public const int WSA_FLAG_MULTIPOINT_C_LEAF = 0x04;
    public const int WSA_FLAG_MULTIPOINT_D_ROOT = 0x08;
    public const int WSA_FLAG_MULTIPOINT_D_LEAF = 0x10;

    public const int WSABASEERR = 10000;
    public const int WSAEINTR = 10004, WSAEBADF = 10009, WSAEACCES = 10013, WSAEFAULT = 10014;
    public const int WSAEINVAL = 10022, WSAEMFILE = 10024, WSAEWOULDBLOCK = 10035, WSAEINPROGRESS = 10036;
    public const int WSAEALREADY = 10037, WSAENOTSOCK = 10038, WSAEDESTADDRREQ = 10039, WSAEMSGSIZE = 10040;
    public const int WSAEPROTOTYPE = 10041, WSAENOPROTOOPT = 10042, WSAEPROTONOSUPPORT = 10043;
    public const int WSAESOCKTNOSUPPORT = 10044, WSAEOPNOTSUPP = 10045, WSAEAFNOSUPPORT = 10047;
    public const int WSAEADDRINUSE = 10048, WSAEADDRNOTAVAIL = 10049, WSAENETDOWN = 10050;
    public const int WSAENETUNREACH = 10051, WSAENETRESET = 10052, WSAECONNABORTED = 10053;
    public const int WSAECONNRESET = 10054, WSAENOBUFS = 10055, WSAEISCONN = 10056, WSAENOTCONN = 10057;
    public const int WSAESHUTDOWN = 10058, WSAETOOMANYREFS = 10059, WSAETIMEDOUT = 10060, WSAECONNREFUSED = 10061;
    public const int WSAELOOP = 10062, WSAENAMETOOLONG = 10063, WSAEHOSTDOWN = 10064, WSAEHOSTUNREACH = 10065;
    public const int WSAENOTEMPTY = 10066, WSAEPROCLIM = 10067, WSAEUSERS = 10068, WSAEDQUOT = 10069;
    public const int WSAESTALE = 10070, WSAEREMOTE = 10071;
    public const int WSASYSNOTREADY = 10091, WSAVERNOTSUPPORTED = 10092, WSANOTINITIALISED = 10093;
    public const int WSAEDISCON = 10101, WSAENOMORE = 10102, WSAECANCELLED = 10103;
    public const int WSAEINVALIDPROCTABLE = 10104, WSAEINVALIDPROVIDER = 10105, WSASERVICE_NOT_FOUND = 10108;
    public const int WSATYPE_NOT_FOUND = 10109, WSA_E_NO_MORE = 10110, WSA_E_CANCELLED = 10111, WSAEREFUSED = 10112;
    public const int WSAHOST_NOT_FOUND = 11001, WSATRY_AGAIN = 11002, WSANO_RECOVERY = 11003, WSANO_DATA = 11004;
    public const int WSA_QOS_RECEIVERS = 11005, WSA_QOS_SENDERS = 11006, WSA_QOS_NO_SENDERS = 11007, WSA_QOS_NO_RECEIVERS = 11008;
    public const int WSA_QOS_REQUEST_CONFIRMED = 11009, WSA_QOS_ADMISSION_FAILURE = 11010, WSA_QOS_POLICY_FAILURE = 11011;
    public const int WSA_QOS_BAD_STYLE = 11012, WSA_QOS_BAD_OBJECT = 11013, WSA_QOS_TRAFFIC_CTRL_ERROR = 11014;
    public const int WSA_QOS_GENERIC_ERROR = 11015, WSA_QOS_ESERVICETYPE = 11016, WSA_QOS_EFLOWSPEC = 11017;
    public const int WSA_QOS_EPROVSPECBUF = 11018, WSA_QOS_EFILTERSTYLE = 11019, WSA_QOS_EFILTERTYPE = 11020;
    public const int WSA_QOS_EFILTERCOUNT = 11021, WSA_QOS_EOBJLENGTH = 11022, WSA_QOS_EFLOWCOUNT = 11023;
    public const int WSA_QOS_EUNKOWNPSOBJ = 11024, WSA_QOS_EPOLICYOBJ = 11025, WSA_QOS_EFLOWDESC = 11026;
    public const int WSA_QOS_EPSFLOWSPEC = 11027, WSA_QOS_EPSFILTERSPEC = 11028, WSA_QOS_ESDMODEOBJ = 11029;
    public const int WSA_QOS_ESHAPERATEOBJ = 11030, WSA_QOS_RESERVED_PETYPE = 11031;
    public const int WSA_IO_PENDING = 997, WSA_IO_INCOMPLETE = 996, WSA_INVALID_HANDLE = 6;
    public const int WSA_INVALID_PARAMETER = 87, WSA_NOT_ENOUGH_MEMORY = 8, WSA_OPERATION_ABORTED = 995;
    public const int WSA_MAXIMUM_WAIT_EVENTS = 64, WSA_WAIT_EVENT_0 = 0, WSA_WAIT_IO_COMPLETION = 192, WSA_WAIT_TIMEOUT = 258;
    public const uint WSA_WAIT_FAILED = 0xFFFFFFFF, WSA_INFINITE = 0xFFFFFFFF;
    public static readonly IntPtr WSA_INVALID_EVENT = IntPtr.Zero;
    public const int EWOULDBLOCK = WSAEWOULDBLOCK, EINPROGRESS = WSAEINPROGRESS, EALREADY = WSAEALREADY;
    public const int ENOTSOCK = WSAENOTSOCK, EDESTADDRREQ = WSAEDESTADDRREQ, EMSGSIZE = WSAEMSGSIZE;
    public const int EPROTOTYPE = WSAEPROTOTYPE, ENOPROTOOPT = WSAENOPROTOOPT, EPROTONOSUPPORT = WSAEPROTONOSUPPORT;
    public const int ESOCKTNOSUPPORT = WSAESOCKTNOSUPPORT, EOPNOTSUPP = WSAEOPNOTSUPP, EPFNOSUPPORT = 10046;
    public const int EAFNOSUPPORT = WSAEAFNOSUPPORT, EADDRINUSE = WSAEADDRINUSE, EADDRNOTAVAIL = WSAEADDRNOTAVAIL;
    public const int ENETDOWN = WSAENETDOWN, ENETUNREACH = WSAENETUNREACH, ENETRESET = WSAENETRESET;
    public const int ECONNABORTED = WSAECONNABORTED, ECONNRESET = WSAECONNRESET, ENOBUFS = WSAENOBUFS;
    public const int EISCONN = WSAEISCONN, ENOTCONN = WSAENOTCONN, ESHUTDOWN = WSAESHUTDOWN;
    public const int ETOOMANYREFS = WSAETOOMANYREFS, ETIMEDOUT = WSAETIMEDOUT, ECONNREFUSED = WSAECONNREFUSED;
    public const int ELOOP = WSAELOOP, ENAMETOOLONG = WSAENAMETOOLONG, EHOSTDOWN = WSAEHOSTDOWN, EHOSTUNREACH = WSAEHOSTUNREACH;
    public const int ENOTEMPTY = WSAENOTEMPTY, EPROCLIM = WSAEPROCLIM, EUSERS = WSAEUSERS, EDQUOT = WSAEDQUOT;
    public const int ESTALE = WSAESTALE, EREMOTE = WSAEREMOTE;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TimeVal
    {
        public int Seconds;
        public int Microseconds;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct LegacyFdSet32
    {
        public uint Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = FD_SETSIZE)]
        public uint[] Sockets;

        public static LegacyFdSet32 Create() => new() { Count = 0, Sockets = new uint[FD_SETSIZE] };
    }

    // Modern WinSock SOCKET is pointer-sized. Keep this separate from the 32-bit Delphi fd_set.
    [StructLayout(LayoutKind.Sequential)]
    public struct NativeFdSet
    {
        public uint Count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = FD_SETSIZE)]
        public UIntPtr[] Sockets;

        public static NativeFdSet Create() => new() { Count = 0, Sockets = new UIntPtr[FD_SETSIZE] };
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct WsaBuf
    {
        public uint Length;
        public IntPtr Buffer;
    }

    // Delphi WinSock2.pas declares FLOWSPEC and QOS as packed records while
    // {$ALIGN OFF} is active. Keep the explicit Pack=1 layout here rather than
    // relying on the host ABI's natural pointer alignment.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct FlowSpec
    {
        public int TokenRate;
        public int TokenBucketSize;
        public int PeakBandwidth;
        public int Latency;
        public int DelayVariation;
        public int ServiceType;
        public int MaxSduSize;
        public int MinimumPolicedSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Qos
    {
        public FlowSpec SendingFlowspec;
        public FlowSpec ReceivingFlowspec;
        public WsaBuf ProviderSpecific;
    }

    public const int SERVICETYPE_NOTRAFFIC = 0;
    public const int SERVICETYPE_BESTEFFORT = 1;
    public const int SERVICETYPE_CONTROLLEDLOAD = 2;
    public const int SERVICETYPE_GUARANTEED = 3;
    public const int SERVICETYPE_NETWORK_UNAVAILABLE = 4;
    public const int SERVICETYPE_GENERAL_INFORMATION = 5;
    public const int SERVICETYPE_NOCHANGE = 6;
    public const uint SERVICE_IMMEDIATE_TRAFFIC_CONTROL = 0x80000000;

    /// <summary>Native layout returned by WSAEnumNetworkEvents.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct WsaNetworkEvents
    {
        public int NetworkEvents;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = FD_MAX_EVENTS)]
        public int[] ErrorCode;

        public static WsaNetworkEvents Create() => new() { NetworkEvents = 0, ErrorCode = new int[FD_MAX_EVENTS] };
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct SockAddrIn32
    {
        public ushort Family;
        public ushort PortNetworkOrder;
        public uint AddressNetworkOrder;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] Zero;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct WsaData
    {
        public ushort Version;
        public ushort HighVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)] public string Description;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)] public string SystemStatus;
        public ushort MaxSockets;
        public ushort MaxUdpDg;
        public IntPtr VendorInfo;
    }

    public static void FD_ZERO(ref LegacyFdSet32 set) => set = LegacyFdSet32.Create();

    // Match Delphi FD_SET: appends duplicates and silently ignores entries after 64.
    public static void FD_SET(uint socket, ref LegacyFdSet32 set)
    {
        EnsureLegacySet(ref set);
        if (set.Count >= FD_SETSIZE) return;
        set.Sockets[set.Count++] = socket;
    }

    public static bool FD_ISSET(uint socket, in LegacyFdSet32 set)
    {
        if (set.Sockets is null) return false;
        uint n = Math.Min(set.Count, FD_SETSIZE);
        for (uint i = 0; i < n; i++) if (set.Sockets[i] == socket) return true;
        return false;
    }

    public static void FD_CLR(uint socket, ref LegacyFdSet32 set)
    {
        EnsureLegacySet(ref set);
        uint n = Math.Min(set.Count, FD_SETSIZE);
        for (uint i = 0; i < n; i++)
        {
            if (set.Sockets[i] != socket) continue;
            for (uint j = i; j + 1 < n; j++) set.Sockets[j] = set.Sockets[j + 1];
            set.Count = n - 1;
            return;
        }
    }

    public static int WSAMakeSyncReply(ushort bufferLength, ushort error) => unchecked((int)((uint)bufferLength | ((uint)error << 16)));
    public static int WSAMakeSelectReply(ushort events, ushort error) => unchecked((int)((uint)events | ((uint)error << 16)));
    public static ushort WSAGetAsyncBuflen(int parameter) => unchecked((ushort)parameter);
    public static ushort WSAGetAsyncError(int parameter) => unchecked((ushort)((uint)parameter >> 16));
    public static ushort WSAGetSelectEvent(int parameter) => unchecked((ushort)parameter);
    public static ushort WSAGetSelectError(int parameter) => unchecked((ushort)((uint)parameter >> 16));

    public static SockAddrIn32 CreateSockAddr(IPAddress address, ushort port)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) throw new ArgumentException("Only IPv4 sockaddr_in is supported by this legacy structure.", nameof(address));
        byte[] bytes = address.GetAddressBytes();
        return new SockAddrIn32
        {
            Family = AF_INET,
            PortNetworkOrder = HostToNetwork(port),
            AddressNetworkOrder = BitConverter.ToUInt32(bytes),
            Zero = new byte[8]
        };
    }

    /// <summary>Builds the packed IPv4 sockaddr used by the Delphi WinSock2 unit.</summary>
    public static SockAddrIn32 CreateSockAddr(string address, ushort port)
    {
        if (!IPAddress.TryParse(address, out var parsed))
            throw new ArgumentException("The address must be a dotted IPv4 literal.", nameof(address));
        return CreateSockAddr(parsed, port);
    }

    /// <summary>Attempts to project a packed IPv4 sockaddr back to an endpoint.</summary>
    public static bool TryGetEndpoint(in SockAddrIn32 address, out IPEndPoint endpoint)
    {
        endpoint = null!;
        if (address.Family != AF_INET || address.Zero is null || address.Zero.Length != 8)
            return false;

        // AddressNetworkOrder is stored as the DWORD value produced by
        // BitConverter.ToUInt32 in CreateSockAddr. On little-endian Windows
        // its in-memory bytes already are the network-order IPv4 octets.
        byte[] raw = BitConverter.GetBytes(address.AddressNetworkOrder);
        try
        {
            endpoint = new IPEndPoint(new IPAddress(raw), NetworkToHost(address.PortNetworkOrder));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static ushort HostToNetwork(ushort value) => BitConverter.IsLittleEndian ? System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(value) : value;
    public static uint HostToNetwork(uint value) => BitConverter.IsLittleEndian ? System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(value) : value;
    public static ushort NetworkToHost(ushort value) => HostToNetwork(value);
    public static uint NetworkToHost(uint value) => HostToNetwork(value);

    private static void EnsureLegacySet(ref LegacyFdSet32 set)
    {
        if (set.Sockets is null || set.Sockets.Length != FD_SETSIZE)
            set.Sockets = new uint[FD_SETSIZE];
        if (set.Count > FD_SETSIZE) set.Count = FD_SETSIZE;
    }

    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAStartup(ushort version, out WsaData data);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSACleanup();
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr socket(int addressFamily, int socketType, int protocol);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr accept(IntPtr socket, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int bind(IntPtr socket, IntPtr address, int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int closesocket(IntPtr socket);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int connect(IntPtr socket, IntPtr address, int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int getpeername(IntPtr socket, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int getsockname(IntPtr socket, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int getsockopt(IntPtr socket, int level, int optionName, IntPtr optionValue, ref int optionLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int setsockopt(IntPtr socket, int level, int optionName, IntPtr optionValue, int optionLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int listen(IntPtr socket, int backlog);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int select(int nfds, IntPtr readSet, IntPtr writeSet, IntPtr exceptSet, IntPtr timeout);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int shutdown(IntPtr socket, int how);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int ioctlsocket(IntPtr socket, int command, ref uint argument);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int send(IntPtr socket, byte[] buffer, int length, int flags);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int recv(IntPtr socket, [Out] byte[] buffer, int length, int flags);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int recvfrom(IntPtr socket, [Out] byte[] buffer, int length, int flags, IntPtr from, ref int fromLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int sendto(IntPtr socket, byte[] buffer, int length, int flags, IntPtr to, int toLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern uint inet_addr([MarshalAs(UnmanagedType.LPStr)] string address);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr inet_ntoa(uint addressNetworkOrder);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr gethostbyname([MarshalAs(UnmanagedType.LPStr)] string name);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int gethostname([Out] byte[] name, int nameLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr gethostbyaddr(IntPtr address, int addressLength, int addressType);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int __WSAFDIsSet(IntPtr socket, ref LegacyFdSet32 set);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAAsyncSelect(IntPtr socket, IntPtr window, uint message, int eventMask);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSACreateEvent();
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSACloseEvent(IntPtr eventHandle);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSASetEvent(IntPtr eventHandle);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSAResetEvent(IntPtr eventHandle);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAEventSelect(IntPtr socket, IntPtr eventHandle, int networkEvents);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAEnumNetworkEvents(IntPtr socket, IntPtr eventHandle, IntPtr networkEvents);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern uint WSAWaitForMultipleEvents(uint count, IntPtr events, int waitAll, uint timeout, int alertable);
    // Overlapped and ioctl entry points from the Delphi WinSock2 unit.  The
    // native records and completion routine are intentionally represented by
    // IntPtr so callers can marshal the ABI they actually use (32/64 bit).
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSAGetOverlappedResult(
        IntPtr socket, IntPtr overlapped, IntPtr bytesTransferred,
        [MarshalAs(UnmanagedType.Bool)] bool wait, IntPtr flags);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAIoctl(
        IntPtr socket, uint controlCode, IntPtr inBuffer, uint inBufferLength,
        IntPtr outBuffer, uint outBufferLength, IntPtr bytesReturned,
        IntPtr overlapped, IntPtr completionRoutine);
    // Winsock 2 data-path entry points.  The Delphi declarations use pointer
    // aliases (LPWSABUF/LPQOS/LPWSAOVERLAPPED) whose concrete record layouts
    // vary with the host ABI; IntPtr keeps this compatibility layer ABI-safe
    // and lets a caller marshal the exact records it owns.
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAccept(IntPtr socket, IntPtr address, IntPtr addressLength,
        IntPtr conditionCallback, uint callbackData);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAConnect(IntPtr socket, IntPtr name, int nameLength,
        IntPtr callerData, IntPtr calleeData, IntPtr socketQos, IntPtr groupQos);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSARecv(IntPtr socket, IntPtr buffers, uint bufferCount,
        IntPtr bytesReceived, IntPtr flags, IntPtr overlapped, IntPtr completionRoutine);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSASend(IntPtr socket, IntPtr buffers, uint bufferCount,
        IntPtr bytesSent, uint flags, IntPtr overlapped, IntPtr completionRoutine);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSARecvFrom(IntPtr socket, IntPtr buffers, uint bufferCount,
        IntPtr bytesReceived, IntPtr flags, IntPtr from, IntPtr fromLength,
        IntPtr overlapped, IntPtr completionRoutine);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSASendTo(IntPtr socket, IntPtr buffers, uint bufferCount,
        IntPtr bytesSent, uint flags, IntPtr to, int toLength,
        IntPtr overlapped, IntPtr completionRoutine);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSARecvDisconnect(IntPtr socket, IntPtr inboundDisconnectData);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSASendDisconnect(IntPtr socket, IntPtr outboundDisconnectData);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAJoinLeaf(IntPtr socket, IntPtr name, int nameLength,
        IntPtr callerData, IntPtr calleeData, IntPtr socketQos, IntPtr groupQos, uint flags);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSAGetQosByName(IntPtr socket, IntPtr qosName, IntPtr qos);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAhtonl(IntPtr socket, uint hostLong, IntPtr networkLong);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAhtons(IntPtr socket, ushort hostShort, IntPtr networkShort);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSANtohl(IntPtr socket, uint networkLong, IntPtr hostLong);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSANtohs(IntPtr socket, ushort networkShort, IntPtr hostShort);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSADuplicateSocketW(IntPtr socket, uint processId, IntPtr protocolInfo);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSADuplicateSocketA(IntPtr socket, uint processId, IntPtr protocolInfo);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, EntryPoint = "WSADuplicateSocketW")]
    public static extern int WSADuplicateSocket(IntPtr socket, uint processId, IntPtr protocolInfo);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAEnumProtocolsW(IntPtr protocols, IntPtr protocolBuffer, IntPtr bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAEnumProtocolsA(IntPtr protocols, IntPtr protocolBuffer, IntPtr bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, EntryPoint = "WSAEnumProtocolsW")]
    public static extern int WSAEnumProtocols(IntPtr protocols, IntPtr protocolBuffer, IntPtr bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSASocketW(int addressFamily, int socketType, int protocol,
        IntPtr protocolInfo, uint group, uint flags);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    public static extern int WSAAddressToStringW(IntPtr address, uint addressLength, IntPtr protocolInfo,
        [Out] StringBuilder addressString, ref uint addressStringLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    public static extern int WSAStringToAddressW([MarshalAs(UnmanagedType.LPWStr)] string addressString,
        int addressFamily, IntPtr protocolInfo, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, CharSet = CharSet.Ansi)]
    public static extern int WSAAddressToStringA(IntPtr address, uint addressLength, IntPtr protocolInfo,
        IntPtr addressString, ref uint addressStringLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, CharSet = CharSet.Ansi)]
    public static extern int WSAStringToAddressA([MarshalAs(UnmanagedType.LPStr)] string addressString,
        int addressFamily, IntPtr protocolInfo, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, EntryPoint = "WSAAddressToStringW", CharSet = CharSet.Unicode)]
    public static extern int WSAAddressToString(IntPtr address, uint addressLength, IntPtr protocolInfo,
        [Out] StringBuilder addressString, ref uint addressStringLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false, EntryPoint = "WSAStringToAddressW", CharSet = CharSet.Unicode)]
    public static extern int WSAStringToAddress([MarshalAs(UnmanagedType.LPWStr)] string addressString,
        int addressFamily, IntPtr protocolInfo, IntPtr address, ref int addressLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern uint htonl(uint hostLong);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern ushort htons(ushort hostShort);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern uint ntohl(uint networkLong);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern ushort ntohs(ushort networkShort);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAGetLastError();
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern void WSASetLastError(int error);

    // Legacy Winsock 1.x blocking/async helpers are still declared by the
    // Delphi WinSock2 unit.  Keep these imports source-compatible even though
    // new code should prefer Task-based sockets.  PChar buffers are represented
    // as IntPtr so callers can provide the exact native buffer and length.
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WSAIsBlocking();
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSAUnhookBlockingHook();
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSASetBlockingHook(IntPtr blockFunction);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSACancelBlockingCall();

    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetServByName(
        IntPtr window, uint message,
        [MarshalAs(UnmanagedType.LPStr)] string name,
        [MarshalAs(UnmanagedType.LPStr)] string protocol,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetServByPort(
        IntPtr window, uint message, uint port,
        [MarshalAs(UnmanagedType.LPStr)] string protocol,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetProtoByName(
        IntPtr window, uint message,
        [MarshalAs(UnmanagedType.LPStr)] string name,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetProtoByNumber(
        IntPtr window, uint message, int number,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetHostByName(
        IntPtr window, uint message,
        [MarshalAs(UnmanagedType.LPStr)] string name,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern IntPtr WSAAsyncGetHostByAddr(
        IntPtr window, uint message, IntPtr address,
        int addressLength, int addressType,
        IntPtr buffer, int bufferLength);
    [DllImport(WINSOCK2_DLL, ExactSpelling = true, SetLastError = false)]
    public static extern int WSACancelAsyncRequest(IntPtr asyncTaskHandle);
}
