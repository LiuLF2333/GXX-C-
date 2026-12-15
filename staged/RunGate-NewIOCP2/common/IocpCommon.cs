// Staged C# port of RunGate-NewIOCP2/common/IocpCommon.pas.
// Native IOCP/Winsock boundaries are represented with ABI-checked structs and an injectable
// socket runtime. The managed TCP server has its own managed async lifecycle adapter.
using System.Collections;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common.IocpCommon;

public static class IocpCommonConstants
{
    public const uint IOCP_QUEUED_SHUTDOWN = 0xFFFFFFFF;
    public const int UseIocpClient = 1;
    public const int MAX_IOCP_CLIENT_RECV_BUFFER_SIZE = 1 << 20;
    public const uint SIO_KEEPALIVE_VALS = 0x80000000u | 0x18000000u | 4u; // IOC_IN | IOC_VENDOR | 4
    public const int SOL_SOCKET = 0xFFFF;
    public const int SO_KEEPALIVE = 0x0008;
}

/// <summary>Delphi unit variables are mutable globals; these fields retain that property.</summary>
public static class IocpCommonSettings
{
    public static uint MAX_OVERLAPPEDEX_BUFFER_SIZE = 5; // units of KiB
    public static int MAX_PREALLOCATED_MEMORY_SIZE = 1024;
}

// Delphi's default enum storage is one byte for these small ordinal enums.
public enum TIoType : byte { itNone, itConnect, itRecv, itSend, itClose, itZeroByteRead, itZeroReadCompleted }
public enum TIocpErrorType : byte { Iocpet_Error, Iocpet_Info }

[StructLayout(LayoutKind.Sequential)]
public struct OVERLAPPED
{
    public IntPtr Internal;
    public IntPtr InternalHigh;
    public uint Offset;
    public uint OffsetHigh;
    public IntPtr EventHandle;
}

[StructLayout(LayoutKind.Sequential)]
public struct TWSABUF
{
    public uint Len;
    public IntPtr Buf;
}

[StructLayout(LayoutKind.Sequential)]
public struct OVERLAPPEDEx
{
    public OVERLAPPED Overlapped;
    public TWSABUF DataBuf;
    public TIoType IoType;
    public int AllocSize;
}

[StructLayout(LayoutKind.Sequential)]
public struct TWorkerData
{
    public UIntPtr IocpHandle;
    public uint WorkerID;
}

[StructLayout(LayoutKind.Sequential)]
public struct TSendBuffer
{
    public uint Position;
    public uint BufSize;
    /// <summary>Pointer to the caller-owned byte buffer (Delphi PChar).</summary>
    public IntPtr Buffer;
}

[StructLayout(LayoutKind.Sequential)]
public struct TKeepAlive
{
    public int OnOff;
    public int KeepAliveTime;
    public int KeepAliveInterval;
}

public interface IIocpSocketRuntime
{
    int SetSocketOption(UIntPtr socket, int level, int option, ref int value, int valueLength);
    int WsaIoctl(UIntPtr socket, uint controlCode, ref TKeepAlive input, uint inputSize,
        ref TKeepAlive output, uint outputSize, out uint bytesReturned);
}

/// <summary>Windows Winsock implementation used by production hosts.</summary>
public sealed class WindowsIocpSocketRuntime : IIocpSocketRuntime
{
    public static WindowsIocpSocketRuntime Instance { get; } = new();
    private WindowsIocpSocketRuntime() { }

    public int SetSocketOption(UIntPtr socket, int level, int option, ref int value, int valueLength) =>
        NativeSetSockOpt(socket, level, option, ref value, valueLength);

    public int WsaIoctl(UIntPtr socket, uint controlCode, ref TKeepAlive input, uint inputSize,
        ref TKeepAlive output, uint outputSize, out uint bytesReturned) =>
        NativeWsaIoctl(socket, controlCode, ref input, inputSize, ref output, outputSize,
            out bytesReturned, IntPtr.Zero, IntPtr.Zero);

    [DllImport("Ws2_32.dll", EntryPoint = "setsockopt", ExactSpelling = true, SetLastError = true)]
    private static extern int NativeSetSockOpt(UIntPtr socket, int level, int option, ref int value, int valueLength);

    [DllImport("Ws2_32.dll", EntryPoint = "WSAIoctl", ExactSpelling = true, SetLastError = true)]
    private static extern int NativeWsaIoctl(UIntPtr socket, uint controlCode, ref TKeepAlive input, uint inputSize,
        ref TKeepAlive output, uint outputSize, out uint bytesReturned, IntPtr overlapped, IntPtr completionRoutine);
}

public static class IocpSocketHelpers
{
    /// <summary>
    /// Matches InitializeSocketHeart: enable SO_KEEPALIVE, then set SIO_KEEPALIVE_VALS to
    /// OnOff=1, KeepAliveTime=5000ms and KeepAliveInterval=1ms. Winsock's SOCKET_ERROR is -1.
    /// </summary>
    public static bool InitializeSocketHeart(UIntPtr socket, IIocpSocketRuntime? runtime = null)
    {
        runtime ??= WindowsIocpSocketRuntime.Instance;
        int option = 1;
        if (runtime.SetSocketOption(socket, IocpCommonConstants.SOL_SOCKET,
            IocpCommonConstants.SO_KEEPALIVE, ref option, sizeof(int)) == -1)
            return false;

        var input = new TKeepAlive { OnOff = 1, KeepAliveTime = 5000, KeepAliveInterval = 1 };
        var output = default(TKeepAlive);
        return runtime.WsaIoctl(socket, IocpCommonConstants.SIO_KEEPALIVE_VALS,
            ref input, (uint)Marshal.SizeOf<TKeepAlive>(), ref output,
            (uint)Marshal.SizeOf<TKeepAlive>(), out _) != -1;
    }
}

/// <summary>32-bit millisecond tick counter exposed by winmm.timeGetTime.</summary>
public static class IocpClock
{
    public static uint MyGetTickCount() => unchecked((uint)NativeTimeGetTime());
    [DllImport("winmm.dll", EntryPoint = "timeGetTime", ExactSpelling = true)]
    private static extern uint NativeTimeGetTime();
}

/// <summary>
/// Managed TList plus its Delphi-compatible explicit reentrant lock. Collection methods
/// intentionally remain caller-locked, as with TSafeList; locking is not implicit.
/// </summary>
public sealed class TSafeList : ArrayList
{
    private readonly object _gate = new();
    public TSafeList() { }
    public TSafeList(string name) => Name = name ?? string.Empty;
    public string Name { get; } = string.Empty;
    public bool TryLock() => Monitor.TryEnter(_gate);
    public void Lock() => Monitor.Enter(_gate);
    public void UnLock() => Monitor.Exit(_gate);
}

/// <summary>Managed reentrant equivalent of TIocpCriticalSection.</summary>
public sealed class TIocpCriticalSection : IDisposable
{
    private readonly object _gate = new();
    private bool _disposed;
    public TIocpCriticalSection() { }
    public TIocpCriticalSection(string name) => Name = name ?? string.Empty;
    public string Name { get; } = string.Empty;
    public bool TryLock() { ObjectDisposedException.ThrowIf(_disposed, this); return Monitor.TryEnter(_gate); }
    public void Lock() { ObjectDisposedException.ThrowIf(_disposed, this); Monitor.Enter(_gate); }
    public void UnLock() => Monitor.Exit(_gate);
    public void Dispose() { _disposed = true; }
}

/// <summary>
/// Optional implementation of the unit's {$IFDEF USE_SPINLOCK} helpers. The checked-in
/// Iocp.inc leaves USE_SPINLOCK disabled, so normal production instances use Windows-style
/// reentrant critical sections above.
/// </summary>
public static class IocpSpinLock
{
    public static void SpinLock(ref int target, string lockName, Action<string>? deadlockLog = null,
        Func<uint>? tickCount = null)
    {
        tickCount ??= static () => unchecked((uint)Environment.TickCount);
        uint start = tickCount();
        while (Interlocked.CompareExchange(ref target, 1, 0) != 0)
        {
            Thread.Sleep(0);
            if (unchecked(tickCount() - start) >= 3000)
            {
                deadlockLog?.Invoke("发现死锁:" + lockName);
                break;
            }
        }
    }

    public static void SpinUnLock(ref int target, string lockName, Action<string>? deadlockLog = null,
        Func<uint>? tickCount = null)
    {
        tickCount ??= static () => unchecked((uint)Environment.TickCount);
        uint start = tickCount();
        while (Interlocked.CompareExchange(ref target, 0, 1) != 1)
        {
            Thread.Sleep(0);
            if (unchecked(tickCount() - start) >= 3000)
            {
                deadlockLog?.Invoke("发现死锁:" + lockName);
                break;
            }
        }
    }
}
