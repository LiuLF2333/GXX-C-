// C# declaration port of GameOfGeeM2/SelGate/Protocol.pas.
// The original Delphi unit uses -$Z1 (one-byte enums). Protocol packet records
// explicitly use packed layout; pointer fields/delegates are represented with
// nint and managed delegates because native Delphi object pointers are not ABI
// compatible with managed references.
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.SelGate;

public static class Protocol
{
    public const string _STR_GRID_INDEX = "网关";
    public const string _STR_GRID_IP = "网关地址";
    public const string _STR_GRID_PORT = "端口";
    public const string _STR_GRID_CONNECT_STATUS = "连接状态";
    public const string _STR_GRID_ONLINE_USER = "通讯";

    public const string _STR_NOW_START = "正在启动角色网关...";
    public const string _STR_STARTED = "角色网关启动完成...";
    public const string _STR_NOW_STOP = "在线";

    public const string _STR_CONFIG_FILE = @".\Config.ini";
    public const string _STR_BLOCK_FILE = @".\BlockIPList.txt";
    public const string _STR_BLOCK_AREA_FILE = @".\BlockIPAreaList.txt";
    public const string _STR_USER_NAME_FILTER_FILE = @".\NewChrNameFilter.txt";

    // Win32 WM_USER is 0x0400. Keep the Delphi message offsets verbatim.
    public const int WM_USER = 0x0400;
    public const int _IDM_SERVERSOCK_MSG = WM_USER + 1000;
    public const int _IDM_TIMER_STARTSERVICE = _IDM_SERVERSOCK_MSG + 1;
    public const int _IDM_TIMER_STOPSERVICE = _IDM_SERVERSOCK_MSG + 2;
    public const int _IDM_TIMER_KEEP_ALIVE = _IDM_SERVERSOCK_MSG + 3;
    public const int _IDM_TIMER_THREAD_INFO = _IDM_SERVERSOCK_MSG + 4;

    public const int FIRST_PAKCET_MAX_LEN = 80;
    public const int MAX_FUNC_COUNT = 1024;
    public const int MAX_SERVER_FUNC_SIZE = 16 * 1024;
    public const int MAX_CLIENT_FUNC_SIZE = 16 * 1024;
}

/// <summary>Equivalent to stdcall LPDYNCODE(pszBuffer: PByte; Len: DWORD): BOOL.</summary>
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate int LPDYNCODE(nint buffer, uint length);

/// <summary>Returns a native callback address; native code owns its lifetime.</summary>
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate nint LPGETDYNCODE(int id);

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 16)]
public struct TCmdPack
{
    public long Recog;
    public ushort Ident;
    public ushort Param;
    public ushort Tag;
    public ushort Series;
}

/// <summary>Pascal alias of TCmdPack, represented as a same-layout value type.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 16)]
public struct TDefaultMessage
{
    public long Recog;
    public ushort Ident;
    public ushort Param;
    public ushort Tag;
    public ushort Series;

    public static TDefaultMessage From(TCmdPack value) => new()
    {
        Recog = value.Recog, Ident = value.Ident, Param = value.Param,
        Tag = value.Tag, Series = value.Series
    };

    public readonly TCmdPack ToCmdPack() => new()
    {
        Recog = Recog, Ident = Ident, Param = Param, Tag = Tag, Series = Series
    };
}

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 20)]
public struct TSvrCmdPack
{
    public uint Flag;
    public uint SockID;
    public ushort Seq;
    public ushort Cmd;
    public int GGSock;
    public int DataLen;
}

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 12)]
public struct TCmdHeader
{
    public uint Header;
    public ushort Cmd;
    public ushort Cmd1;
    public uint Tail;
}

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 12)]
public struct TEnDeInfo
{
    public uint Head;
    public ushort Cmd;
    public ushort Cmd1;
    public uint Tail;
}

/// <summary>Delphi enum values under -$Z1; storage width is one byte.</summary>
public enum TBlockIPMethod : byte { mDisconnect = 0, mBlock = 1, mBlockList = 2 }
public enum TSockThreadStutas : byte { stConnecting = 0, stConnected = 1, stTimeOut = 2 }

// The three following Delphi records are not packed, but all fields are 32-bit
// and the source target compiler's normal alignment yields these fixed sizes.
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct TPerIPAddr
{
    public int IPaddr;
    public int Count;
}

[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 12)]
public struct TNewIDAddr
{
    public int IPaddr;
    public int Count;
    public uint dwIDCountTick;
}

[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct TIPArea
{
    public uint Low;
    public uint High;
}

/// <summary>
/// Managed projection of the unit globals. HWND values remain native-sized;
/// server/UI ownership and synchronization belong to the host application.
/// </summary>
public static class ProtocolGlobals
{
    public static nint g_hMainWnd;
    public static nint g_hGameCenterHandle;
    public static bool g_boNetComGate;
    public static bool g_fCanClose;
    public static bool g_fServiceStarted;
}

/// <summary>Runtime layout assertions for the wire-facing Delphi structures.</summary>
public static class ProtocolLayout
{
    public static void Validate()
    {
        AssertSize<TCmdPack>(16);
        AssertSize<TDefaultMessage>(16);
        AssertSize<TSvrCmdPack>(20);
        AssertSize<TCmdHeader>(12);
        AssertSize<TEnDeInfo>(12);
        AssertSize<TPerIPAddr>(8);
        AssertSize<TNewIDAddr>(12);
        AssertSize<TIPArea>(8);
        AssertOffset<TSvrCmdPack>(nameof(TSvrCmdPack.GGSock), 12);
        AssertOffset<TCmdHeader>(nameof(TCmdHeader.Tail), 8);
    }

    private static void AssertSize<T>(int expected) where T : struct
    {
        int actual = Marshal.SizeOf<T>();
        if (actual != expected) throw new TypeLoadException($"{typeof(T).Name} size {actual}; expected {expected}.");
    }

    private static void AssertOffset<T>(string field, int expected) where T : struct
    {
        int actual = checked((int)Marshal.OffsetOf<T>(field));
        if (actual != expected) throw new TypeLoadException($"{typeof(T).Name}.{field} offset {actual}; expected {expected}.");
    }
}
