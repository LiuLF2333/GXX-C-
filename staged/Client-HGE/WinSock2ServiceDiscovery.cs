using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// WinSock service-discovery declarations from the Delphi WinSock2 unit.
/// The declarations are intentionally pointer based: callers own the pointed-to
/// buffers and can marshal the packed Delphi records without executing a query.
/// </summary>
public static class WinSock2ServiceDiscovery
{
    public const uint LUP_DEEP = 0x0001, LUP_CONTAINERS = 0x0002, LUP_NOCONTAINERS = 0x0004;
    public const uint LUP_NEAREST = 0x0008, LUP_RETURN_NAME = 0x0010, LUP_RETURN_TYPE = 0x0020;
    public const uint LUP_RETURN_VERSION = 0x0040, LUP_RETURN_COMMENT = 0x0080, LUP_RETURN_ADDR = 0x0100;
    public const uint LUP_RETURN_BLOB = 0x0200, LUP_RETURN_ALIASES = 0x0400, LUP_RETURN_QUERY_STRING = 0x0800;
    public const uint LUP_RETURN_ALL = 0x0FF0, LUP_RES_SERVICE = 0x8000;
    public const uint LUP_FLUSHCACHE = 0x1000, LUP_FLUSHPREVIOUS = 0x2000;
    public const uint RESULT_IS_ALIAS = 0x0001;
    public const int RNRSERVICE_REGISTER = 0, RNRSERVICE_DEREGISTER = 1, RNRSERVICE_DELETE = 2;
    public const int COMP_EQUAL = 0, COMP_NOTLESS = 1;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct WsaVersion
    {
        public uint Version;
        public int Comparator;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    public struct WsaQuerySetW
    {
        public uint Size;
        public IntPtr ServiceInstanceName;
        public IntPtr ServiceClassId;
        public IntPtr Version;
        public IntPtr Comment;
        public uint NameSpace;
        public IntPtr NamespaceProviderId;
        public IntPtr Context;
        public uint NumberOfProtocols;
        public IntPtr AddressFamilyProtocols;
        public IntPtr QueryString;
        public uint NumberOfCsAddrs;
        public IntPtr CsAddrBuffer;
        public uint OutputFlags;
        public IntPtr Blob;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    public struct WsaNsClassInfoW
    {
        public IntPtr Name;
        public uint NameSpace;
        public uint ValueType;
        public uint ValueSize;
        public IntPtr Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    public struct WsaServiceClassInfoW
    {
        public IntPtr ServiceClassId;
        public IntPtr ServiceClassName;
        public uint Count;
        public IntPtr ClassInfos;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    public struct WsaNamespaceInfoW
    {
        public Guid NamespaceProviderId;
        public uint NameSpace;
        public uint Active;
        public uint Version;
        public IntPtr Identifier;
    }

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSALookupServiceBeginW(ref WsaQuerySetW restrictions, uint controlFlags, out IntPtr lookupHandle);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSALookupServiceNextW(IntPtr lookupHandle, uint controlFlags, ref uint bufferLength, IntPtr results);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true)]
    public static extern int WSALookupServiceEnd(IntPtr lookupHandle);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSAInstallServiceClassW(ref WsaServiceClassInfoW serviceClassInfo);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true)]
    public static extern int WSARemoveServiceClass(ref Guid serviceClassId);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSAGetServiceClassInfoW(ref Guid providerId, ref Guid serviceClassId, ref uint bufferLength, IntPtr serviceClassInfo);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSAEnumNameSpaceProvidersW(ref uint bufferLength, IntPtr namespaceInfo);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSAGetServiceClassNameByClassIdW(ref Guid serviceClassId, ref uint bufferLength, IntPtr serviceClassName);

    [DllImport(WinSock2.WINSOCK2_DLL, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int WSASetServiceW(ref WsaQuerySetW querySet, int operation, uint controlFlags);
}
