using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var pointerSize = IntPtr.Size;
Check(IocpWinsock2.WINSOCK_VERSION == 0x0202, "Winsock version");
Check(IocpWinsock2.FD_SETSIZE == 64, "fd set count");
Check(IocpWinsock2.AF_INET == 2 && IocpWinsock2.SOCK_STREAM == 1 && IocpWinsock2.IPPROTO_TCP == 6, "network constants");
Check(IocpWinsock2.WSA_FLAG_OVERLAPPED == 1, "overlapped flag");
Check(IocpWinsock2.FD_ALL_EVENTS == 1023, "event mask");
Check(IocpWinsock2.InClassA(0x0a000001) && IocpWinsock2.InClassB(0x80000001) && IocpWinsock2.InClassC(0xc0000001), "class A/B/C predicates");
Check(IocpWinsock2.InClassD(0xe0000001) && IocpWinsock2.InMulticast(0xe0000001), "class D/multicast predicates");
Check(IocpWinsock2.MakeAsyncReply(0x1234, 0x5678) == 0x56781234, "async reply");
Check(IocpWinsock2.GetAsyncBufferLength(0x56781234) == 0x1234 && IocpWinsock2.GetAsyncError(0x56781234) == 0x5678, "async extract");

Check(Marshal.SizeOf<in_addr>() == 4, "in_addr size");
Check(Marshal.SizeOf<sockaddr>() == 16, "sockaddr size");
Check(Marshal.SizeOf<sockaddr_in>() == 16, "sockaddr_in size");
Check(Marshal.SizeOf<sockaddr_storage>() == 128, "sockaddr_storage size");
Check(Marshal.SizeOf<timeval>() == 8, "timeval size");
Check(Marshal.SizeOf<WSABUF>() == (pointerSize == 4 ? 8 : 16), "WSABUF size");
Check(Marshal.SizeOf<WSABUF32>() == 8 && Marshal.SizeOf<WSABUF64>() == 16, "WSABUF explicit sizes");
Check(Marshal.OffsetOf<WSABUF64>(nameof(WSABUF64.buf)).ToInt32() == 8, "WSABUF64 pointer offset");
Check(Marshal.SizeOf<QOS>() == (pointerSize == 4 ? 72 : 80), "QOS size");
Check(Marshal.SizeOf<QOS32>() == 72 && Marshal.SizeOf<QOS64>() == 80, "QOS explicit sizes");
Check(Marshal.OffsetOf<QOS64>(nameof(QOS64.ProviderSpecific)).ToInt32() == 64, "QOS64 provider buffer offset");
Check(Marshal.SizeOf<WSAOVERLAPPED32>() == 20 && Marshal.SizeOf<WSAOVERLAPPED64>() == 32, "overlapped sizes");
Check(Marshal.SizeOf<WSAMSG32>() == 28 && Marshal.SizeOf<WSAMSG64>() == 56, "WSAMSG sizes");
Check(Marshal.SizeOf<WSANETWORKEVENTS>() == 44, "network events size");
Check(Marshal.SizeOf<WSAPROTOCOLCHAIN>() == 32, "protocol chain size");
Check(Marshal.SizeOf<WSAPROTOCOL_INFOA>() == 372, $"protocol info A size {Marshal.SizeOf<WSAPROTOCOL_INFOA>()}");
Check(Marshal.SizeOf<WSAPROTOCOL_INFOW>() == 628, $"protocol info W size {Marshal.SizeOf<WSAPROTOCOL_INFOW>()}");
Check(Marshal.OffsetOf<WSAPROTOCOL_INFOA>(nameof(WSAPROTOCOL_INFOA.ProtocolChain)).ToInt32() == 40, "protocol info chain offset");
Check(Marshal.OffsetOf<WSAPROTOCOL_INFOA>(nameof(WSAPROTOCOL_INFOA.szProtocol)).ToInt32() == 116, "protocol info string offset");
Check(Marshal.SizeOf<WSAData32>() == 400 && Marshal.SizeOf<WSAData64>() == 408, "WSAData sizes");
Check(Marshal.OffsetOf<WSAData32>(nameof(WSAData32.szDescription)).ToInt32() == 4, "WSAData32 description offset");
Check(Marshal.OffsetOf<WSAData64>(nameof(WSAData64.szDescription)).ToInt32() == 16, "WSAData64 description offset");
Check(Marshal.OffsetOf<WSAData32>(nameof(WSAData32.lpVendorInfo)).ToInt32() == 396, "WSAData32 vendor offset");
Check(Marshal.OffsetOf<WSAData64>(nameof(WSAData64.szSystemStatus)).ToInt32() == 273, "WSAData64 status offset");
Check(Marshal.OffsetOf<fd_set>(nameof(fd_set.fd_array)).ToInt32() == (pointerSize == 4 ? 4 : 8), "fd_set array offset");
Check(Marshal.SizeOf<fd_set>() == (pointerSize == 4 ? 260 : 520), "native fd_set size");
Check(Marshal.OffsetOf<WSAMSG64>(nameof(WSAMSG64.Control)).ToInt32() == 32, "WSAMSG64 control offset");
Check(Marshal.SizeOf<SOCKET_ADDRESS>() == (pointerSize == 4 ? 8 : 16), "socket address size");
Check(Marshal.SizeOf<CSADDR_INFO>() == (pointerSize == 4 ? 24 : 40), "CSADDR_INFO size");

var set = fd_set.Create();
set.Add(10); set.Add(20); set.Add(10);
Check(set.fd_count == 2 && set.Contains(20), "fd_set add/dedup");
set.Remove(10);
Check(set.fd_count == 1 && !set.Contains(10) && set.Contains(20), "fd_set remove");
for (nuint i = 0; i < 63; i++) set.Add(i + 100);
Check(set.fd_count == 64, "fd_set capacity");
set.Add(1000);
Check(set.fd_count == 64, "full fd_set silently ignores additional sockets");

Console.WriteLine($"IocpWinsock2 ABI checks passed ({pointerSize * 8}-bit).");
