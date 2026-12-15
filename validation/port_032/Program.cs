using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(string name, long actual, long expected)
{
    if (actual != expected)
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var pointerSize = IntPtr.Size;
var expectedOverlappedSize = pointerSize == 4 ? 20 : 32;
var expectedWsabufSize = pointerSize == 4 ? 8 : 16;
var expectedOffsets = pointerSize == 4
    ? new Dictionary<string, int>
    {
        [nameof(TIOCPCommObj.PTRIOKey)] = 0,
        [nameof(TIOCPCommObj.Socket)] = 20,
        [nameof(TIOCPCommObj.WorkType)] = 24,
        [nameof(TIOCPCommObj.PostTime)] = 28,
        [nameof(TIOCPCommObj.WBuf)] = 32,
        [nameof(TIOCPCommObj.AddObject)] = 40,
        [nameof(TIOCPCommObj.MemIndex)] = 44,
        [nameof(TIOCPCommObj.ABuffer)] = 48,
        [nameof(TIOCPCommObj.BBuffer)] = 52,
    }
    : new Dictionary<string, int>
    {
        [nameof(TIOCPCommObj.PTRIOKey)] = 0,
        [nameof(TIOCPCommObj.Socket)] = 32,
        [nameof(TIOCPCommObj.WorkType)] = 36,
        [nameof(TIOCPCommObj.PostTime)] = 40,
        [nameof(TIOCPCommObj.WBuf)] = 48,
        [nameof(TIOCPCommObj.AddObject)] = 64,
        [nameof(TIOCPCommObj.MemIndex)] = 72,
        [nameof(TIOCPCommObj.ABuffer)] = 80,
        [nameof(TIOCPCommObj.BBuffer)] = 88,
    };

Check("WSAOVERLAPPED size", Marshal.SizeOf<WSAOVERLAPPED>(), expectedOverlappedSize);
Check("WSABUF size", Marshal.SizeOf<WSABUF>(), expectedWsabufSize);
Check("WSABUF.Len offset", Marshal.OffsetOf<WSABUF>(nameof(WSABUF.Len)).ToInt64(), 0);
Check("WSABUF.Buf offset", Marshal.OffsetOf<WSABUF>(nameof(WSABUF.Buf)).ToInt64(), pointerSize == 4 ? 4 : 8);
foreach (var (field, offset) in expectedOffsets)
    Check($"TIOCPCommObj.{field}", Marshal.OffsetOf<TIOCPCommObj>(field).ToInt64(), offset);
Check("TIOCPCommObj size", Marshal.SizeOf<TIOCPCommObj>(), pointerSize == 4 ? 56 : 96);

Console.WriteLine($"LoginGate IOCP layout checks passed for {pointerSize * 8}-bit process.");
