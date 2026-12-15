using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.TcpListServer;

/// <summary>
/// Thin managed wrapper over the Windows Slim Reader/Writer Lock used by the
/// recovered TcpListServer Delphi unit. It intentionally keeps the native
/// non-recursive lock semantics and does not add disposal or upgrade behavior.
/// </summary>
public sealed class TWinSRWLock
{
    // SRWLOCK is an opaque pointer-sized native value. Windows initializes it
    // in-place; the Delphi reconstruction also records one unused reserved
    // field solely to explain its historical 12-byte Win32 instance size.
    private nint _srwLock;

    public TWinSRWLock()
    {
        Native.InitializeSRWLock(ref _srwLock);
    }

    /// <summary>Acquire the lock for shared (reader) access.</summary>
    public void BeginRead() => Native.AcquireSRWLockShared(ref _srwLock);

    /// <summary>Release shared (reader) access.</summary>
    public void EndRead() => Native.ReleaseSRWLockShared(ref _srwLock);

    /// <summary>Acquire the lock for exclusive (writer) access.</summary>
    public void BeginWrite() => Native.AcquireSRWLockExclusive(ref _srwLock);

    /// <summary>Release exclusive (writer) access.</summary>
    public void EndWrite() => Native.ReleaseSRWLockExclusive(ref _srwLock);

    /// <summary>Try to acquire shared access without waiting.</summary>
    public bool TryBeginRead() => Native.TryAcquireSRWLockShared(ref _srwLock);

    /// <summary>Try to acquire exclusive access without waiting.</summary>
    public bool TryBeginWrite() => Native.TryAcquireSRWLockExclusive(ref _srwLock);

    // Names used by the TcpListServer porting contract; behavior maps directly
    // to the recovered Delphi method names above.
    public void AcquireShared() => BeginRead();
    public void ReleaseShared() => EndRead();
    public void AcquireExclusive() => BeginWrite();
    public void ReleaseExclusive() => EndWrite();

    private static class Native
    {
        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern void InitializeSRWLock(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern void AcquireSRWLockShared(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern void ReleaseSRWLockShared(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern void AcquireSRWLockExclusive(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern void ReleaseSRWLockExclusive(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        // Win32 BOOLEAN is an 8-bit value (unlike BOOL's 32-bit value).
        [return: MarshalAs(UnmanagedType.I1)]
        internal static extern bool TryAcquireSRWLockShared(ref nint srwLock);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        internal static extern bool TryAcquireSRWLockExclusive(ref nint srwLock);
    }
}
