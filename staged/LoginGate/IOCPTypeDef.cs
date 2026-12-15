using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Win32 OVERLAPPED structure used for overlapped Winsock calls.</summary>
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
/// Socket I/O context corresponding to LoginGate's Delphi _tagIOCPCommObj.
/// TSocket is a 32-bit u_int in the Delphi WinSock2 unit; the remaining native
/// pointers retain their process width.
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

/// <summary>Native overlapped socket operations used by LoginGate IOCP records.</summary>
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

    /// <summary>
    /// Posts one overlapped send. ErrCode remains zero on immediate success and
    /// receives WSAGetLastError after any SOCKET_ERROR, including WSA_IO_PENDING,
    /// matching the LoginGate Delphi unit.
    /// </summary>
    public static bool PostIOCPSend(ref TIOCPCommObj data, out int errCode)
    {
        errCode = 0;
        ResetOverlapped(ref data.PTRIOKey);
        uint flags = 0;
        var result = WSASend(new UIntPtr(data.Socket), ref data.WBuf, 1, out _, flags,
            ref data.PTRIOKey, IntPtr.Zero);
        if (result != SocketError)
            return true;

        errCode = WSAGetLastError();
        return errCode == WsaIoPending;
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
