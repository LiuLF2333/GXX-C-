using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Win32 OVERLAPPED layout used by WSARecv/WSASend. Pointer-sized members keep
/// the Windows ABI correct on both x86 and x64.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct WSAOVERLAPPED
{
    public UIntPtr Internal;
    public UIntPtr InternalHigh;
    public uint Offset;
    public uint OffsetHigh;
    public IntPtr hEvent;
}

/// <summary>Native Windows WSABUF (DWORD length followed by an aligned pointer).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct WSABUF
{
    public uint Len;
    public IntPtr Buf;
}

/// <summary>
/// Socket I/O context corresponding to Delphi's _tagIOCPCommObj. The legacy
/// SelGate Delphi project targets Win32; this managed record follows natural
/// Windows record alignment and retains the source's UInt32 TSocket field.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TIOCPCommObj
{
    public WSAOVERLAPPED PTRIOKey;
    public uint Socket;
    public uint WorkType;
    public uint PostTime;
    public WSABUF WBuf;
    public IntPtr AddObject;
    public uint MemIndex;
    public IntPtr ABuffer;
    public IntPtr BBuffer;
}

/// <summary>Native overlapped socket operations used by IOCP worker records.</summary>
public static class IOCPTypeDef
{
    private const int SocketError = -1;
    private const int WsaIoPending = 997;

    /// <summary>Posts one overlapped receive; false means an immediate non-pending error.</summary>
    public static bool PostIOCPRecv(ref TIOCPCommObj data)
    {
        ResetOverlapped(ref data.PTRIOKey);
        uint flags = 0;
        var result = WSARecv(new UIntPtr(data.Socket), ref data.WBuf, 1, out _, ref flags,
            ref data.PTRIOKey, IntPtr.Zero);
        return result != SocketError || WSAGetLastError() == WsaIoPending;
    }

    /// <summary>Posts one overlapped send; false means an immediate non-pending error.</summary>
    public static bool PostIOCPSend(ref TIOCPCommObj data)
    {
        ResetOverlapped(ref data.PTRIOKey);
        uint flags = 0;
        var result = WSASend(new UIntPtr(data.Socket), ref data.WBuf, 1, out _, flags,
            ref data.PTRIOKey, IntPtr.Zero);
        return result != SocketError || WSAGetLastError() == WsaIoPending;
    }

    private static void ResetOverlapped(ref WSAOVERLAPPED overlapped)
    {
        overlapped.Internal = UIntPtr.Zero;
        overlapped.InternalHigh = UIntPtr.Zero;
        overlapped.Offset = 0;
        overlapped.OffsetHigh = 0;
        overlapped.hEvent = IntPtr.Zero;
    }

    [DllImport("ws2_32.dll", ExactSpelling = true)]
    private static extern int WSARecv(UIntPtr socket, ref WSABUF buffers, uint bufferCount,
        out uint bytesReceived, ref uint flags, ref WSAOVERLAPPED overlapped,
        IntPtr completionRoutine);

    [DllImport("ws2_32.dll", ExactSpelling = true)]
    private static extern int WSASend(UIntPtr socket, ref WSABUF buffers, uint bufferCount,
        out uint bytesSent, uint flags, ref WSAOVERLAPPED overlapped,
        IntPtr completionRoutine);

    [DllImport("ws2_32.dll", ExactSpelling = true)]
    private static extern int WSAGetLastError();
}
