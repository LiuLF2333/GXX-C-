using System.Runtime.InteropServices;
using System.Threading;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common.IocpCommon;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(IocpCommonConstants.IOCP_QUEUED_SHUTDOWN == uint.MaxValue, "shutdown sentinel");
Check(IocpCommonConstants.UseIocpClient == 1 && IocpCommonConstants.MAX_IOCP_CLIENT_RECV_BUFFER_SIZE == 1_048_576, "client receive constants");
Check(IocpCommonSettings.MAX_OVERLAPPEDEX_BUFFER_SIZE == 5 && IocpCommonSettings.MAX_PREALLOCATED_MEMORY_SIZE == 1024, "mutable settings defaults");
Check((byte)TIoType.itZeroReadCompleted == 6 && (byte)TIocpErrorType.Iocpet_Info == 1, "Delphi enum ordinals");
Check(Enum.GetUnderlyingType(typeof(TIoType)) == typeof(byte) && Enum.GetUnderlyingType(typeof(TIocpErrorType)) == typeof(byte), "Delphi enum storage width");
Check(Marshal.SizeOf<TKeepAlive>() == 12, "TCP keepalive ABI size");
Check(Marshal.SizeOf<TWSABUF>() == (IntPtr.Size == 8 ? 16 : 8), "WSABUF ABI size");
Check(Marshal.SizeOf<OVERLAPPED>() == (IntPtr.Size == 8 ? 32 : 20), "OVERLAPPED ABI size");
Check(Marshal.SizeOf<OVERLAPPEDEx>() == (IntPtr.Size == 8 ? 56 : 36), "OVERLAPPEDEx ABI size");
Check(Marshal.OffsetOf<OVERLAPPEDEx>(nameof(OVERLAPPEDEx.DataBuf)).ToInt32() == (IntPtr.Size == 8 ? 32 : 20), "WSABUF offset");
Check(Marshal.OffsetOf<OVERLAPPEDEx>(nameof(OVERLAPPEDEx.IoType)).ToInt32() == (IntPtr.Size == 8 ? 48 : 28), "IoType offset");
Check(Marshal.OffsetOf<OVERLAPPEDEx>(nameof(OVERLAPPEDEx.AllocSize)).ToInt32() == (IntPtr.Size == 8 ? 52 : 32), "AllocSize offset");
Check(Marshal.SizeOf<TWorkerData>() == (IntPtr.Size == 8 ? 16 : 8), "worker record layout");
Check(Marshal.SizeOf<TSendBuffer>() == (IntPtr.Size == 8 ? 16 : 12), "send record layout");
Check(Marshal.OffsetOf<TSendBuffer>(nameof(TSendBuffer.Buffer)).ToInt32() == (IntPtr.Size == 8 ? 8 : 8), "send pointer offset");

var runtime = new FakeRuntime();
Check(IocpSocketHelpers.InitializeSocketHeart((UIntPtr)0x1234, runtime), "keepalive success");
Check(runtime.OptionCalls == 1 && runtime.IoctlCalls == 1, "socket setup call count");
Check(runtime.Socket == (UIntPtr)0x1234 && runtime.Level == 0xFFFF && runtime.OptionName == 8 && runtime.OptionValue == 1 && runtime.OptionLength == 4, "setsockopt arguments");
Check(runtime.ControlCode == 0x98000004 && runtime.InputSize == 12 && runtime.OutputSize == 12, "WSAIoctl ABI arguments");
Check(runtime.Input.OnOff == 1 && runtime.Input.KeepAliveTime == 5000 && runtime.Input.KeepAliveInterval == 1, "keepalive values");
runtime.OptionResult = -1;
Check(!IocpSocketHelpers.InitializeSocketHeart(UIntPtr.Zero, runtime) && runtime.IoctlCalls == 1, "setsockopt failure exits before ioctl");
runtime.OptionResult = 0; runtime.IoctlResult = -1;
Check(!IocpSocketHelpers.InitializeSocketHeart(UIntPtr.Zero, runtime), "WSAIoctl failure");

var safeList = new TSafeList("test");
Check(safeList.TryLock(), "list try lock");
safeList.Add(1);
safeList.Lock(); safeList.UnLock(); // monitor-backed critical sections are reentrant like CRITICAL_SECTION
safeList.UnLock();
Check((int)safeList[0]! == 1, "caller-locked TList contents");

using var critical = new TIocpCriticalSection("critical");
Check(critical.TryLock(), "critical section try lock");
critical.Lock(); critical.UnLock(); critical.UnLock();

var gate = new TIocpCriticalSection();
int active = 0, maxActive = 0, total = 0;
Parallel.For(0, 20, _ =>
{
    for (int n = 0; n < 1000; n++)
    {
        gate.Lock();
        int now = Interlocked.Increment(ref active);
        int observed;
        while ((observed = Volatile.Read(ref maxActive)) < now && Interlocked.CompareExchange(ref maxActive, now, observed) != observed) { }
        total++;
        Interlocked.Decrement(ref active);
        gate.UnLock();
    }
});
gate.Dispose();
Check(total == 20_000 && maxActive == 1, "critical section mutual exclusion");

int spin = 0;
IocpSpinLock.SpinLock(ref spin, "check");
Check(spin == 1, "spin acquisition");
IocpSpinLock.SpinUnLock(ref spin, "check");
Check(spin == 0, "spin release");

Console.WriteLine("IocpCommon ABI and compatibility checks passed.");

sealed class FakeRuntime : IIocpSocketRuntime
{
    public UIntPtr Socket;
    public int Level, OptionName, OptionValue, OptionLength;
    public int OptionCalls, IoctlCalls, OptionResult, IoctlResult;
    public uint ControlCode, InputSize, OutputSize;
    public TKeepAlive Input;
    public int SetSocketOption(UIntPtr socket, int level, int option, ref int value, int valueLength)
    {
        Socket = socket; Level = level; OptionName = option; OptionValue = value; OptionLength = valueLength; OptionCalls++;
        return OptionResult;
    }
    public int WsaIoctl(UIntPtr socket, uint controlCode, ref TKeepAlive input, uint inputSize,
        ref TKeepAlive output, uint outputSize, out uint bytesReturned)
    {
        Socket = socket; ControlCode = controlCode; Input = input; InputSize = inputSize; OutputSize = outputSize; IoctlCalls++;
        bytesReturned = 0;
        return IoctlResult;
    }
}
