using System.Runtime.InteropServices;

#pragma warning disable CS8981 // Legacy WinSock aliases (sockaddr/timeval/linger) intentionally match winsock2.h names.

// Compatibility declarations derived from the WinSock2 ABI documented by
// Microsoft's winsock2.h. The source Pascal unit credits Microsoft, Marcel van
// Brakel/JEDI, and Embarcadero, and carries MPL 1.1 / LGPL alternative terms;
// retain that source unit's license notice when distributing the full Delphi
// source alongside this managed compatibility layer.

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

/// <summary>
/// WinSock 2 declarations used by the Delphi IOCP runtime. Integer widths and
/// records follow winsock2.h; SOCKET and pointers are native-sized. The source
/// Delphi unit is the full SDK translation, so this staged unit concentrates on
/// the ABI types, flags, constants, macros, and imports used by the RunGate IOCP
/// modules rather than attempting to reproduce every namespace-service API.
/// </summary>
public static class IocpWinsock2
{
    public const string Dll = "ws2_32.dll";
    public const ushort WINSOCK_VERSION = 0x0202;
    public const int FD_SETSIZE = 64;
    public const int WSADESCRIPTION_LEN = 256;
    public const int WSASYS_STATUS_LEN = 128;
    // SOCKET is UINT_PTR in the Pascal unit, so INVALID_SOCKET must be all
    // bits set at the process pointer width (not merely the low 32 bits).
    public static readonly nuint INVALID_SOCKET = nuint.MaxValue;
    public const int SOCKET_ERROR = -1;
    public const int FROM_PROTOCOL_INFO = -1;
    public const int SOMAXCONN = 0x7fffffff;

    // Socket type, address family, protocol, and address constants.
    public const int SOCK_STREAM = 1, SOCK_DGRAM = 2, SOCK_RAW = 3, SOCK_RDM = 4, SOCK_SEQPACKET = 5;
    public const int AF_UNSPEC = 0, AF_UNIX = 1, AF_INET = 2, AF_IMPLINK = 3, AF_PUP = 4, AF_CHAOS = 5;
    public const int AF_NS = 6, AF_IPX = AF_NS, AF_ISO = 7, AF_OSI = AF_ISO, AF_ECMA = 8, AF_DATAKIT = 9;
    public const int AF_CCITT = 10, AF_SNA = 11, AF_DECnet = 12, AF_DLI = 13, AF_LAT = 14, AF_HYLINK = 15;
    public const int AF_APPLETALK = 16, AF_NETBIOS = 17, AF_VOICEVIEW = 18, AF_FIREFOX = 19;
    public const int AF_UNKNOWN1 = 20, AF_BAN = 21, AF_ATM = 22, AF_INET6 = 23, AF_CLUSTER = 24;
    public const int AF_12844 = 25, AF_IRDA = 26, AF_NETDES = 28, AF_TCNPROCESS = 29, AF_TCNMESSAGE = 30;
    public const int AF_ICLFXBM = 31, AF_BTH = 32, AF_LINK = 33, AF_MAX = 34;
    public const int PF_UNSPEC = AF_UNSPEC, PF_UNIX = AF_UNIX, PF_INET = AF_INET, PF_IMPLINK = AF_IMPLINK;
    public const int PF_PUP = AF_PUP, PF_CHAOS = AF_CHAOS, PF_NS = AF_NS, PF_IPX = AF_IPX;
    public const int PF_ISO = AF_ISO, PF_OSI = AF_OSI, PF_ECMA = AF_ECMA, PF_DATAKIT = AF_DATAKIT;
    public const int PF_CCITT = AF_CCITT, PF_SNA = AF_SNA, PF_DECnet = AF_DECnet, PF_DLI = AF_DLI;
    public const int PF_LAT = AF_LAT, PF_HYLINK = AF_HYLINK, PF_APPLETALK = AF_APPLETALK, PF_NETBIOS = AF_NETBIOS;
    public const int PF_VOICEVIEW = AF_VOICEVIEW, PF_FIREFOX = AF_FIREFOX, PF_UNKNOWN1 = AF_UNKNOWN1;
    public const int PF_BAN = AF_BAN, PF_ATM = AF_ATM, PF_INET6 = AF_INET6, PF_BTH = AF_BTH, PF_MAX = AF_MAX;
    public const int IPPROTO_IP = 0, IPPROTO_HOPOPTS = 0, IPPROTO_ICMP = 1, IPPROTO_IGMP = 2;
    public const int IPPROTO_GGP = 3, IPPROTO_IPV4 = 4, IPPROTO_ST = 5, IPPROTO_TCP = 6, IPPROTO_CBT = 7;
    public const int IPPROTO_EGP = 8, IPPROTO_IGP = 9, IPPROTO_PUP = 12, IPPROTO_UDP = 17, IPPROTO_IDP = 22;
    public const int IPPROTO_RDP = 27, IPPROTO_IPV6 = 41, IPPROTO_ROUTING = 43, IPPROTO_FRAGMENT = 44;
    public const int IPPROTO_ESP = 50, IPPROTO_AH = 51, IPPROTO_ICMPV6 = 58, IPPROTO_NONE = 59;
    public const int IPPROTO_DSTOPTS = 60, IPPROTO_ND = 77, IPPROTO_ICLFXBM = 78, IPPROTO_PIM = 103;
    public const int IPPROTO_PGM = 113, IPPROTO_L2TP = 115, IPPROTO_SCTP = 132, IPPROTO_RAW = 255;
    public const int IPPROTO_MAX = 256, IPPROTO_RESERVED_RAW = 257, IPPROTO_RESERVED_IPSEC = 258;
    public const int IPPROTO_RESERVED_IPSECOFFLOAD = 259, IPPROTO_RESERVED_MAX = 260;
    public const uint IN_CLASSA_NET = 0xff000000, IN_CLASSA_HOST = 0x00ffffff, IN_CLASSA_MAX = 128;
    public const int IN_CLASSA_NSHIFT = 24;
    public const uint IN_CLASSB_NET = 0xffff0000, IN_CLASSB_HOST = 0x0000ffff, IN_CLASSB_MAX = 65536;
    public const int IN_CLASSB_NSHIFT = 16;
    public const uint IN_CLASSC_NET = 0xffffff00, IN_CLASSC_HOST = 0x000000ff;
    public const int IN_CLASSC_NSHIFT = 8;
    public const uint IN_CLASSD_NET = 0xf0000000, IN_CLASSD_HOST = 0x0fffffff;
    public const int IN_CLASSD_NSHIFT = 28;
    public const uint INADDR_ANY = 0, INADDR_LOOPBACK = 0x7f000001, INADDR_BROADCAST = uint.MaxValue, INADDR_NONE = uint.MaxValue;
    public const uint ADDR_ANY = INADDR_ANY;

    // Standard service ports retained from the Delphi winsock2.h translation.
    public const int IPPORT_TCPMUX = 1, IPPORT_ECHO = 7, IPPORT_DISCARD = 9, IPPORT_SYSTAT = 11;
    public const int IPPORT_DAYTIME = 13, IPPORT_NETSTAT = 15, IPPORT_QOTD = 17, IPPORT_MSP = 18;
    public const int IPPORT_CHARGEN = 19, IPPORT_FTP_DATA = 20, IPPORT_FTP = 21, IPPORT_TELNET = 23;
    public const int IPPORT_SMTP = 25, IPPORT_TIMESERVER = 37, IPPORT_NAMESERVER = 42, IPPORT_WHOIS = 43;
    public const int IPPORT_MTP = 57, IPPORT_TFTP = 69, IPPORT_RJE = 77, IPPORT_FINGER = 79;
    public const int IPPORT_TTYLINK = 87, IPPORT_SUPDUP = 95, IPPORT_POP3 = 110, IPPORT_NTP = 123;
    public const int IPPORT_EPMAP = 135, IPPORT_NETBIOS_NS = 137, IPPORT_NETBIOS_DGM = 138, IPPORT_NETBIOS_SSN = 139;
    public const int IPPORT_IMAP = 143, IPPORT_SNMP = 161, IPPORT_SNMP_TRAP = 162, IPPORT_IMAP3 = 220;
    public const int IPPORT_LDAP = 389, IPPORT_HTTPS = 443, IPPORT_MICROSOFT_DS = 445;
    public const int IPPORT_EXECSERVER = 512, IPPORT_LOGINSERVER = 513, IPPORT_CMDSERVER = 514;
    public const int IPPORT_EFSSERVER = 520, IPPORT_BIFFUDP = 512, IPPORT_WHOSERVER = 513, IPPORT_ROUTESERVER = 520;
    public const int IPPORT_RESERVED = 1024, IPPORT_REGISTERED_MIN = IPPORT_RESERVED, IPPORT_REGISTERED_MAX = 0xbfff;
    public const int IPPORT_DYNAMIC_MIN = 0xc000, IPPORT_DYNAMIC_MAX = 0xffff;
    public const int IMPLINK_IP = 155, IMPLINK_LOWEXPER = 156, IMPLINK_HIGHEXPER = 158;

    // Socket options, message flags, and extension flags.
    public const int SOL_SOCKET = 0xffff, SO_DEBUG = 0x0001, SO_ACCEPTCONN = 0x0002, SO_REUSEADDR = 0x0004;
    public const int SO_KEEPALIVE = 0x0008, SO_DONTROUTE = 0x0010, SO_BROADCAST = 0x0020;
    public const int SO_USELOOPBACK = 0x0040, SO_LINGER = 0x0080, SO_OOBINLINE = 0x0100;
    public const int SO_SNDBUF = 0x1001, SO_RCVBUF = 0x1002, SO_SNDLOWAT = 0x1003, SO_RCVLOWAT = 0x1004;
    public const int SO_SNDTIMEO = 0x1005, SO_RCVTIMEO = 0x1006, SO_ERROR = 0x1007, SO_TYPE = 0x1008;
    public const int SO_BSP_STATE = 0x1009, SO_GROUP_ID = 0x2001, SO_GROUP_PRIORITY = 0x2002, SO_MAX_MSG_SIZE = 0x2003;
    public const int SO_PROTOCOL_INFOA = 0x2004, SO_PROTOCOL_INFOW = 0x2005, PVD_CONFIG = 0x3001;
    public const int SO_CONDITIONAL_ACCEPT = 0x3002, SO_PAUSE_ACCEPT = 0x3003, SO_COMPARTMENT_ID = 0x3004;
    public const int SO_RANDOMIZE_PORT = 0x3005, SO_PORT_SCALABILITY = 0x3006;
    public const int SO_DONTLINGER = unchecked((int)~SO_LINGER), SO_EXCLUSIVEADDRUSE = unchecked((int)~SO_REUSEADDR);
    public const int TCP_NODELAY = 1, MSG_OOB = 1, MSG_PEEK = 2, MSG_DONTROUTE = 4, MSG_WAITALL = 8;
    public const int MSG_INTERRUPT = 0x10, MSG_PARTIAL = 0x8000, MSG_MAXIOVLEN = 16;
    public const int SD_RECEIVE = 0, SD_SEND = 1, SD_BOTH = 2;
    public const uint WSA_FLAG_OVERLAPPED = 0x01, WSA_FLAG_MULTIPOINT_C_LEAF = 0x04, WSA_FLAG_MULTIPOINT_C_ROOT = 0x02;
    public const uint WSA_FLAG_MULTIPOINT_D_LEAF = 0x10, WSA_FLAG_MULTIPOINT_D_ROOT = 0x08;
    public const int CF_ACCEPT = 0, CF_REJECT = 1, CF_DEFER = 2;
    public const int TF_DISCONNECT = 1, TF_REUSE_SOCKET = 2, TF_WRITE_BEHIND = 4;
    public const int PFL_MULTIPLE_PROTO_ENTRIES = 1, PFL_RECOMMENDED_PROTO_ENTRY = 2, PFL_HIDDEN = 4;
    public const int PFL_MATCHES_PROTOCOL_ZERO = 8, PFL_NETWORKDIRECT_PROVIDER = 0x10;
    public const uint XP1_CONNECTIONLESS = 1, XP1_GUARANTEED_DELIVERY = 2, XP1_GUARANTEED_ORDER = 4;
    public const uint XP1_MESSAGE_ORIENTED = 8, XP1_PSEUDO_STREAM = 0x10, XP1_GRACEFUL_CLOSE = 0x20;
    public const uint XP1_EXPEDITED_DATA = 0x40, XP1_CONNECT_DATA = 0x80, XP1_DISCONNECT_DATA = 0x100;
    public const uint XP1_SUPPORT_BROADCAST = 0x200, XP1_SUPPORT_MULTIPOINT = 0x400, XP1_MULTIPOINT_CONTROL_PLANE = 0x800;
    public const uint XP1_MULTIPOINT_DATA_PLANE = 0x1000, XP1_QOS_SUPPORTED = 0x2000, XP1_INTERRUPT = 0x4000;
    public const uint XP1_UNI_SEND = 0x8000, XP1_UNI_RECV = 0x10000, XP1_IFS_HANDLES = 0x20000;
    public const uint XP1_PARTIAL_MESSAGE = 0x40000, XP1_SAN_SUPPORT_SDP = 0x80000;
    public const int BIGENDIAN = 0, LITTLEENDIAN = 1, SECURITY_PROTOCOL_NONE = 0;
    public const int JL_SENDER_ONLY = 1, JL_RECEIVER_ONLY = 2, JL_BOTH = 4;

    // select/ioctl values. The IOCTL size remains the WinSock DWORD width.
    public const uint IOCPARM_MASK = 0x7f, IOC_VOID = 0x20000000, IOC_OUT = 0x40000000;
    public const uint IOC_IN = 0x80000000, IOC_INOUT = IOC_IN | IOC_OUT;
    public const uint FIONREAD = 0x4004667f, FIONBIO = 0x8004667e, FIOASYNC = 0x8004667d;
    public const uint SIOCSHIWAT = 0x80047300, SIOCGHIWAT = 0x40047301, SIOCSLOWAT = 0x80047302;
    public const uint SIOCGLOWAT = 0x40047303, SIOCATMARK = 0x40047307;
    public const uint IOC_UNIX = 0x00000000, IOC_WS2 = 0x08000000, IOC_PROTOCOL = 0x10000000, IOC_VENDOR = 0x18000000;
    public const uint SIO_ASSOCIATE_HANDLE = 0xc8000001, SIO_ENABLE_CIRCULAR_QUEUEING = 0x28000002;
    public const uint SIO_FIND_ROUTE = 0x48000003, SIO_FLUSH = 0x28000004, SIO_GET_BROADCAST_ADDRESS = 0x48000005;
    public const uint SIO_GET_EXTENSION_FUNCTION_POINTER = 0xc8000006, SIO_GET_QOS = 0xc8000007;
    public const uint SIO_GET_GROUP_QOS = 0xc8000008, SIO_MULTIPOINT_LOOPBACK = 0x88000009;
    public const uint SIO_MULTICAST_SCOPE = 0x8800000a, SIO_SET_QOS = 0x8800000b, SIO_SET_GROUP_QOS = 0x8800000c;
    public const uint SIO_TRANSLATE_HANDLE = 0xc800000d, SIO_ROUTING_INTERFACE_QUERY = 0xc8000014;
    public const uint SIO_ROUTING_INTERFACE_CHANGE = 0x88000015, SIO_ADDRESS_LIST_QUERY = 0x48000016;
    public const uint SIO_ADDRESS_LIST_CHANGE = 0x28000017, SIO_QUERY_TARGET_PNP_HANDLE = 0x48000018;
    public const uint SIO_ADDRESS_LIST_SORT = 0xc8000019, SIO_NSP_NOTIFY_CHANGE = 0x88000019;
    public const uint SIO_WSK_BASE = 0x08000000, IOC_WSK = IOC_WS2 | 0x07000000;
    public const int MAX_PROTOCOL_CHAIN = 7, WSAPROTOCOL_LEN = 255;
    public const uint BASE_PROTOCOL = 1, LAYERED_PROTOCOL = 0;
    public const int POLLRDNORM = 0x0100, POLLRDBAND = 0x0200, POLLIN = POLLRDNORM | POLLRDBAND;
    public const int POLLPRI = 0x0400, POLLWRNORM = 0x0010, POLLOUT = POLLWRNORM, POLLWRBAND = 0x0020;
    public const int POLLERR = 1, POLLHUP = 2, POLLNVAL = 4;

    // Network event bit masks and WSA error values used by IOCP callers.
    public const int FD_READ_BIT = 0, FD_WRITE_BIT = 1, FD_OOB_BIT = 2, FD_ACCEPT_BIT = 3;
    public const int FD_CONNECT_BIT = 4, FD_CLOSE_BIT = 5, FD_QOS_BIT = 6, FD_GROUP_QOS_BIT = 7;
    public const int FD_ROUTING_INTERFACE_CHANGE_BIT = 8, FD_ADDRESS_LIST_CHANGE_BIT = 9, FD_MAX_EVENTS = 10;
    public const int FD_READ = 1, FD_WRITE = 2, FD_OOB = 4, FD_ACCEPT = 8, FD_CONNECT = 16, FD_CLOSE = 32;
    public const int FD_QOS = 64, FD_GROUP_QOS = 128, FD_ROUTING_INTERFACE_CHANGE = 256, FD_ADDRESS_LIST_CHANGE = 512;
    public const int FD_ALL_EVENTS = 1023;
    public const int WSABASEERR = 10000, WSAEINTR = 10004, WSAEBADF = 10009, WSAEACCES = 10013, WSAEFAULT = 10014;
    public const int WSAEINVAL = 10022, WSAEMFILE = 10024, WSAEWOULDBLOCK = 10035, WSAEINPROGRESS = 10036;
    public const int WSAEALREADY = 10037, WSAENOTSOCK = 10038, WSAEDESTADDRREQ = 10039, WSAEMSGSIZE = 10040;
    public const int WSAEPROTOTYPE = 10041, WSAENOPROTOOPT = 10042, WSAEPROTONOSUPPORT = 10043;
    public const int WSAESOCKTNOSUPPORT = 10044, WSAEOPNOTSUPP = 10045, WSAEPFNOSUPPORT = 10046;
    public const int WSAEAFNOSUPPORT = 10047, WSAEADDRINUSE = 10048, WSAEADDRNOTAVAIL = 10049;
    public const int WSAENETDOWN = 10050, WSAENETUNREACH = 10051, WSAENETRESET = 10052, WSAECONNABORTED = 10053;
    public const int WSAECONNRESET = 10054, WSAENOBUFS = 10055, WSAEISCONN = 10056, WSAENOTCONN = 10057;
    public const int WSAESHUTDOWN = 10058, WSAETOOMANYREFS = 10059, WSAETIMEDOUT = 10060, WSAECONNREFUSED = 10061;
    public const int WSAELOOP = 10062, WSAENAMETOOLONG = 10063, WSAEHOSTDOWN = 10064, WSAEHOSTUNREACH = 10065;
    public const int WSANOTEMPTY = 10066, WSAEPROCLIM = 10067, WSAEUSERS = 10068, WSAEDQUOT = 10069;
    public const int WSAESTALE = 10070, WSAEREMOTE = 10071, WSASYSNOTREADY = 10091, WSAVERNOTSUPPORTED = 10092;
    public const int WSANOTINITIALISED = 10093, WSAHOST_NOT_FOUND = 11001, WSATRY_AGAIN = 11002;
    public const int WSANO_RECOVERY = 11003, WSANO_DATA = 11004;
    public const int WSAEDISCON = 10101, WSAENOMORE = 10102, WSAECANCELLED = 10103, WSAEINVALIDPROCTABLE = 10104;
    public const int WSAEINVALIDPROVIDER = 10105, WSAEPROVIDERFAILEDINIT = 10106, WSASYSCALLFAILURE = 10107;
    public const int WSASERVICE_NOT_FOUND = 10108, WSATYPE_NOT_FOUND = 10109, WSA_E_NO_MORE = 10110;
    public const int WSA_E_CANCELLED = 10111, WSAEREFUSED = 10112;
    public const int WSA_QOS_RECEIVERS = 11005, WSA_QOS_SENDERS = 11006, WSA_QOS_NO_SENDERS = 11007;
    public const int WSA_QOS_NO_RECEIVERS = 11008, WSA_QOS_REQUEST_CONFIRMED = 11009, WSA_QOS_ADMISSION_FAILURE = 11010;
    public const int WSA_QOS_POLICY_FAILURE = 11011, WSA_QOS_BAD_STYLE = 11012, WSA_QOS_BAD_OBJECT = 11013;
    public const int WSA_QOS_TRAFFIC_CTRL_ERROR = 11014, WSA_QOS_GENERIC_ERROR = 11015, WSA_QOS_ESERVICETYPE = 11016;
    public const int WSA_QOS_EFLOWSPEC = 11017, WSA_QOS_EPROVSPECBUF = 11018, WSA_QOS_EFILTERSTYLE = 11019;
    public const int WSA_QOS_EFILTERTYPE = 11020, WSA_QOS_EFILTERCOUNT = 11021, WSA_QOS_EOBJLENGTH = 11022;
    public const int WSA_QOS_EFLOWCOUNT = 11023, WSA_QOS_EUNKOWNPSOBJ = 11024, WSA_QOS_EPOLICYOBJ = 11025;
    public const int WSA_QOS_EFLOWDESC = 11026, WSA_QOS_EPSFLOWSPEC = 11027, WSA_QOS_EPSFILTERSPEC = 11028;
    public const int WSA_QOS_ESDMODEOBJ = 11029, WSA_QOS_ESHAPERATEOBJ = 11030, WSA_QOS_RESERVED_PETYPE = 11031;
    public const int HOST_NOT_FOUND = WSAHOST_NOT_FOUND, TRY_AGAIN = WSATRY_AGAIN, NO_RECOVERY = WSANO_RECOVERY;
    public const int NO_DATA = WSANO_DATA, WSANO_ADDRESS = WSANO_DATA, NO_ADDRESS = WSANO_ADDRESS;
    public const int EWOULDBLOCK = WSAEWOULDBLOCK, EINPROGRESS = WSAEINPROGRESS, EALREADY = WSAEALREADY;
    public const int ENOTSOCK = WSAENOTSOCK, EDESTADDRREQ = WSAEDESTADDRREQ, EMSGSIZE = WSAEMSGSIZE;
    public const int EPROTOTYPE = WSAEPROTOTYPE, ENOPROTOOPT = WSAENOPROTOOPT, EPROTONOSUPPORT = WSAEPROTONOSUPPORT;
    public const int ESOCKTNOSUPPORT = WSAESOCKTNOSUPPORT, EOPNOTSUPP = WSAEOPNOTSUPP, EPFNOSUPPORT = WSAEPFNOSUPPORT;
    public const int EAFNOSUPPORT = WSAEAFNOSUPPORT, EADDRINUSE = WSAEADDRINUSE, EADDRNOTAVAIL = WSAEADDRNOTAVAIL;
    public const int ENETDOWN = WSAENETDOWN, ENETUNREACH = WSAENETUNREACH, ENETRESET = WSAENETRESET;
    public const int ECONNABORTED = WSAECONNABORTED, ECONNRESET = WSAECONNRESET, ENOBUFS = WSAENOBUFS;
    public const int EISCONN = WSAEISCONN, ENOTCONN = WSAENOTCONN, ESHUTDOWN = WSAESHUTDOWN;
    public const int ETOOMANYREFS = WSAETOOMANYREFS, ETIMEDOUT = WSAETIMEDOUT, ECONNREFUSED = WSAECONNREFUSED;
    public const int ELOOP = WSAELOOP, ENAMETOOLONG = WSAENAMETOOLONG, EHOSTDOWN = WSAEHOSTDOWN;
    public const int EHOSTUNREACH = WSAEHOSTUNREACH, ENOTEMPTY = WSANOTEMPTY;
    public const int EPROCLIM = WSAEPROCLIM, EUSERS = WSAEUSERS, ESTALE = WSAESTALE, EREMOTE = WSAEREMOTE;
    public const int WSA_IO_PENDING = 997, WSA_IO_INCOMPLETE = 996, WSA_OPERATION_ABORTED = 995;
    public const int WSA_WAIT_FAILED = unchecked((int)0xffffffff), WSA_WAIT_EVENT_0 = 0, WSA_WAIT_TIMEOUT = 258;
    public const int WSA_WAIT_IO_COMPLETION = 0xc0, WSA_MAXIMUM_WAIT_EVENTS = 64, WSA_INFINITE = unchecked((int)0xffffffff);

    public static uint MakeAsyncReply(ushort bufferLength, ushort error) => (uint)(bufferLength | (error << 16));
    public static uint MakeSelectReply(ushort networkEvent, ushort error) => (uint)(networkEvent | (error << 16));
    public static ushort GetAsyncBufferLength(uint value) => (ushort)(value & 0xffff);
    public static ushort GetAsyncError(uint value) => (ushort)(value >> 16);
    public static ushort GetSelectEvent(uint value) => (ushort)(value & 0xffff);
    public static ushort GetSelectError(uint value) => (ushort)(value >> 16);

    public static uint IoctlVoid(uint x, uint y) => IOC_VOID | (x << 8) | y;
    public static uint IoctlRead(uint x, uint y, uint size) => IOC_OUT | ((size & IOCPARM_MASK) << 16) | (x << 8) | y;
    public static uint IoctlWrite(uint x, uint y, uint size) => IOC_IN | ((size & IOCPARM_MASK) << 16) | (x << 8) | y;
    public static uint WsaIo(uint x, uint y) => IOC_VOID | (x << 8) | y;
    public static uint WsaIoRead(uint x, uint y) => IOC_OUT | (x << 8) | y;
    public static uint WsaIoWrite(uint x, uint y) => IOC_IN | (x << 8) | y;
    public static uint WsaIoReadWrite(uint x, uint y) => IOC_INOUT | (x << 8) | y;
    public static bool InClassA(uint address) => (address & 0x80000000) == 0;
    public static bool InClassB(uint address) => (address & 0xc0000000) == 0x80000000;
    public static bool InClassC(uint address) => (address & 0xe0000000) == 0xc0000000;
    public static bool InClassD(uint address) => (address & 0xf0000000) == 0xe0000000;
    public static bool InMulticast(uint address) => InClassD(address);
    public static bool TimerIsSet(in timeval value) => value.tv_sec != 0 || value.tv_usec != 0;
    public static void TimerClear(ref timeval value) { value.tv_sec = 0; value.tv_usec = 0; }
    public static void FD_ZERO(ref fd_set value) => value.fd_count = 0;
    public static void FD_SET(nuint socket, ref fd_set value) => value.Add(socket);
    public static void FD_CLR(nuint socket, ref fd_set value) => value.Remove(socket);
    public static bool FD_ISSET(nuint socket, in fd_set value) => value.Contains(socket);
}

/// <summary>Native SOCKET integer: uintptr_t, unsigned on both target widths.</summary>
public readonly record struct TSocket(nuint Value)
{
    public static TSocket Invalid => new(nuint.MaxValue);
    public bool IsInvalid => Value == nuint.MaxValue;
}

[StructLayout(LayoutKind.Sequential)]
public struct fd_set
{
    public uint fd_count;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = IocpWinsock2.FD_SETSIZE)]
    public nuint[] fd_array;

    public static fd_set Create() => new() { fd_array = new nuint[IocpWinsock2.FD_SETSIZE] };
    public void Add(nuint socket)
    {
        fd_array ??= new nuint[IocpWinsock2.FD_SETSIZE];
        if (fd_count > IocpWinsock2.FD_SETSIZE) throw new InvalidOperationException("fd_set count exceeds FD_SETSIZE.");
        for (var i = 0; i < fd_count; i++) if (fd_array[i] == socket) return;
        if (fd_count == IocpWinsock2.FD_SETSIZE) return;
        fd_array[fd_count++] = socket;
    }
    public void Remove(nuint socket)
    {
        if (fd_array is null) return;
        for (var i = 0; i < Math.Min(fd_count, IocpWinsock2.FD_SETSIZE); i++)
        {
            if (fd_array[i] != socket) continue;
            for (var j = i; j + 1 < fd_count; j++) fd_array[j] = fd_array[j + 1];
            fd_count--;
            return;
        }
    }
    public bool Contains(nuint socket)
    {
        if (fd_array is null) return false;
        for (var i = 0; i < Math.Min(fd_count, IocpWinsock2.FD_SETSIZE); i++) if (fd_array[i] == socket) return true;
        return false;
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct timeval { public int tv_sec; public int tv_usec; }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SunB { public byte s_b1, s_b2, s_b3, s_b4; }
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SunW { public ushort s_w1, s_w2; }

[StructLayout(LayoutKind.Explicit, Size = 4)]
public struct in_addr
{
    [FieldOffset(0)] public SunB S_un_b;
    [FieldOffset(0)] public SunW S_un_w;
    [FieldOffset(0)] public uint S_addr;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct sockaddr_in
{
    public short sin_family;
    public ushort sin_port;
    public in_addr sin_addr;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] sin_zero;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct sockaddr { public ushort sa_family; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 14)] public byte[] sa_data; }

[StructLayout(LayoutKind.Explicit, Size = 128)]
public struct sockaddr_storage
{
    [FieldOffset(0)] public ushort ss_family;
    [FieldOffset(8)] public long ss_align;
}

// Delphi spellings kept as source-parity aliases for the IOCP classes.
[StructLayout(LayoutKind.Explicit, Size = 4)] public struct TInAddr
{
    [FieldOffset(0)] public SunB S_un_b;
    [FieldOffset(0)] public SunW S_un_w;
    [FieldOffset(0)] public uint S_addr;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct TSockAddrIn
{
    public short sin_family; public ushort sin_port; public TInAddr sin_addr;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] sin_zero;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct TSockAddr
{
    public ushort sa_family;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 14)] public byte[] sa_data;
}
[StructLayout(LayoutKind.Explicit, Size = 128)] public struct TSockAddrStorage
{
    [FieldOffset(0)] public ushort ss_family;
    [FieldOffset(8)] public long ss_align;
}
public struct TFdSet
{
    public uint fd_count;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = IocpWinsock2.FD_SETSIZE)] public nuint[] fd_array;
}
public struct TTimeVal { public int tv_sec; public int tv_usec; }
public struct TWSABuf { public uint len; public nint buf; }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct linger { public ushort l_onoff; public ushort l_linger; }

[StructLayout(LayoutKind.Sequential)]
public struct fd_set32 { public uint fd_count; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)] public uint[] fd_array; }
[StructLayout(LayoutKind.Sequential)]
public struct fd_set64 { public uint fd_count; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)] public ulong[] fd_array; }

// WSAData has distinct field order in the original Delphi source under WIN64.
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WSAData32
{
    public ushort wVersion; public ushort wHighVersion;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 257)] public byte[] szDescription;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 129)] public byte[] szSystemStatus;
    public ushort iMaxSockets; public ushort iMaxUdpDg; public uint lpVendorInfo;
}
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct WSAData64
{
    public ushort wVersion; public ushort wHighVersion;
    public ushort iMaxSockets; public ushort iMaxUdpDg; public ulong lpVendorInfo;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 257)] public byte[] szDescription;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 129)] public byte[] szSystemStatus;
}

[StructLayout(LayoutKind.Sequential)] public struct WSABUF { public uint len; public nint buf; }
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSABUF32 { public uint len; public uint buf; }
[StructLayout(LayoutKind.Explicit, Size = 16)] public struct WSABUF64
{
    [FieldOffset(0)] public uint len;
    [FieldOffset(8)] public ulong buf;
}
[StructLayout(LayoutKind.Sequential)] public struct QOS { public QosFlowSpec SendingFlowspec, ReceivingFlowspec; public WSABUF ProviderSpecific; }
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct QOS32 { public QosFlowSpec SendingFlowspec, ReceivingFlowspec; public WSABUF32 ProviderSpecific; }
[StructLayout(LayoutKind.Sequential, Pack = 8)] public struct QOS64 { public QosFlowSpec SendingFlowspec, ReceivingFlowspec; public WSABUF64 ProviderSpecific; }
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSANETWORKEVENTS
{
    public int lNetworkEvents;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = IocpWinsock2.FD_MAX_EVENTS)] public int[] iErrorCode;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSAPROTOCOLCHAIN
{
    public int ChainLen;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 7)] public uint[] ChainEntries;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSAPROTOCOL_INFOA
{
    public uint dwServiceFlags1, dwServiceFlags2, dwServiceFlags3, dwServiceFlags4, dwProviderFlags;
    public Guid ProviderId;
    public uint dwCatalogEntryId;
    public WSAPROTOCOLCHAIN ProtocolChain;
    public int iVersion, iAddressFamily, iMaxSockAddr, iMinSockAddr, iSocketType, iProtocol, iProtocolMaxOffset, iNetworkByteOrder, iSecurityScheme;
    public uint dwMessageSize, dwProviderReserved;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] szProtocol;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSAPROTOCOL_INFOW
{
    public uint dwServiceFlags1, dwServiceFlags2, dwServiceFlags3, dwServiceFlags4, dwProviderFlags;
    public Guid ProviderId;
    public uint dwCatalogEntryId;
    public WSAPROTOCOLCHAIN ProtocolChain;
    public int iVersion, iAddressFamily, iMaxSockAddr, iMinSockAddr, iSocketType, iProtocol, iProtocolMaxOffset, iNetworkByteOrder, iSecurityScheme;
    public uint dwMessageSize, dwProviderReserved;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] szProtocol;
}

[StructLayout(LayoutKind.Sequential)] public struct WSAOVERLAPPED
{
    public nuint Internal, InternalHigh;
    public uint Offset, OffsetHigh;
    public nint hEvent;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSAOVERLAPPED32
{
    public uint Internal, InternalHigh, Offset, OffsetHigh, hEvent;
}
[StructLayout(LayoutKind.Sequential, Pack = 8)] public struct WSAOVERLAPPED64
{
    public ulong Internal, InternalHigh;
    public uint Offset, OffsetHigh;
    public ulong hEvent;
}
[StructLayout(LayoutKind.Sequential)] public struct WSAMSG
{
    public nint name;
    public int namelen;
    public nint lpBuffers;
    public uint dwBufferCount;
    public WSABUF Control;
    public uint dwFlags;
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] public struct WSAMSG32
{
    public uint name; public int namelen; public uint lpBuffers; public uint dwBufferCount; public WSABUF32 Control; public uint dwFlags;
}
[StructLayout(LayoutKind.Sequential, Pack = 8)] public struct WSAMSG64
{
    public ulong name; public int namelen; public ulong lpBuffers; public uint dwBufferCount; public WSABUF64 Control; public uint dwFlags;
}
[StructLayout(LayoutKind.Sequential)] public struct WSACMSGHDR { public nuint cmsg_len; public int cmsg_level; public int cmsg_type; }
[StructLayout(LayoutKind.Sequential)] public struct WSAPOLLFD { public nuint fd; public short events, revents; }
[StructLayout(LayoutKind.Sequential)] public struct SOCKET_ADDRESS { public nint lpSockaddr; public int iSockaddrLength; }
[StructLayout(LayoutKind.Sequential)] public struct CSADDR_INFO { public SOCKET_ADDRESS LocalAddr, RemoteAddr; public int iSocketType, iProtocol; }

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void LPWSAOVERLAPPED_COMPLETION_ROUTINE(uint dwError, uint cbTransferred, nint lpOverlapped, uint dwFlags);

/// <summary>Native Winsock entry points needed by RunGate's IOCP modules.</summary>
public static class IocpWinsockNative
{
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall, EntryPoint = "WSAStartup")]
    public static extern int WSAStartup(ushort wVersionRequired, nint lpWSAData);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSACleanup();
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAGetLastError();
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern void WSASetLastError(int iError);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern nuint socket(int af, int type, int protocol);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall, EntryPoint = "WSASocketW")]
    public static extern nuint WSASocketW(int af, int type, int protocol, nint lpProtocolInfo, uint group, uint dwFlags);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int bind(nuint s, nint name, int namelen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int listen(nuint s, int backlog);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern nuint accept(nuint s, nint addr, nint addrlen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int connect(nuint s, nint name, int namelen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int send(nuint s, nint buffer, int length, int flags);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int recv(nuint s, nint buffer, int length, int flags);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int sendto(nuint s, nint buffer, int length, int flags, nint to, int toLength);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int recvfrom(nuint s, nint buffer, int length, int flags, nint from, nint fromLength);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int closesocket(nuint s);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int shutdown(nuint s, int how);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int ioctlsocket(nuint s, int cmd, ref uint argp);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int setsockopt(nuint s, int level, int optname, nint optval, int optlen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int getsockopt(nuint s, int level, int optname, nint optval, ref int optlen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int getsockname(nuint s, nint name, ref int namelen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int getpeername(nuint s, nint name, ref int namelen);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAIoctl(nuint s, uint code, nint input, uint inputLength, nint output, uint outputLength, out uint bytesReturned, nint overlapped, nint completionRoutine);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSARecv(nuint s, nint buffers, uint bufferCount, out uint bytesReceived, ref uint flags, nint overlapped, nint completionRoutine);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSASend(nuint s, nint buffers, uint bufferCount, out uint bytesSent, uint flags, nint overlapped, nint completionRoutine);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern uint htonl(uint hostlong);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern ushort htons(ushort hostshort);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern uint ntohl(uint netlong);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern ushort ntohs(ushort netshort);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern uint inet_addr([MarshalAs(UnmanagedType.LPStr)] string cp);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern nint inet_ntoa(in in_addr address);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int __WSAFDIsSet(nuint s, nint fdSet);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int select(int nfds, nint readfds, nint writefds, nint exceptfds, nint timeout);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAGetOverlappedResult(nuint s, nint overlapped, out uint transferred, [MarshalAs(UnmanagedType.Bool)] bool wait, ref uint flags);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern nint WSACreateEvent();
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool WSASetEvent(nint eventHandle);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool WSAResetEvent(nint eventHandle);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool WSACloseEvent(nint eventHandle);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern nuint WSASocketA(int af, int type, int protocol, nint protocolInfo, uint group, uint flags);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAEventSelect(nuint s, nint eventHandle, int networkEvents);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAEnumNetworkEvents(nuint s, nint eventHandle, nint networkEvents);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAHtons(nuint s, ushort hostShort, out ushort networkShort);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSAHtonl(nuint s, uint hostLong, out uint networkLong);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSANtohs(nuint s, ushort networkShort, out ushort hostShort);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSANtohl(nuint s, uint networkLong, out uint hostLong);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSARecvFrom(nuint s, nint buffers, uint bufferCount, out uint bytesReceived, ref uint flags, nint from, nint fromLength, nint overlapped, nint completionRoutine);
    [DllImport(IocpWinsock2.Dll, CallingConvention = CallingConvention.StdCall)] public static extern int WSASendTo(nuint s, nint buffers, uint bufferCount, out uint bytesSent, uint flags, nint to, int toLength, nint overlapped, nint completionRoutine);
}
