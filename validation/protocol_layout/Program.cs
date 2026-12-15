using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.SelGate;

ProtocolLayout.Validate();
AssertSize<TCmdPack>(16);
AssertSize<TDefaultMessage>(16);
AssertSize<TSvrCmdPack>(20);
AssertSize<TCmdHeader>(12);
AssertSize<TEnDeInfo>(12);
AssertSize<TPerIPAddr>(8);
AssertSize<TNewIDAddr>(12);
AssertSize<TIPArea>(8);

AssertOffset<TCmdPack>(nameof(TCmdPack.Ident), 8);
AssertOffset<TSvrCmdPack>(nameof(TSvrCmdPack.Seq), 8);
AssertOffset<TSvrCmdPack>(nameof(TSvrCmdPack.Cmd), 10);
AssertOffset<TSvrCmdPack>(nameof(TSvrCmdPack.GGSock), 12);
AssertOffset<TSvrCmdPack>(nameof(TSvrCmdPack.DataLen), 16);
AssertOffset<TCmdHeader>(nameof(TCmdHeader.Tail), 8);
AssertOffset<TEnDeInfo>(nameof(TEnDeInfo.Tail), 8);
AssertOffset<TNewIDAddr>(nameof(TNewIDAddr.dwIDCountTick), 8);

if (Marshal.SizeOf(Enum.GetUnderlyingType(typeof(TBlockIPMethod))) != 1 ||
    Marshal.SizeOf(Enum.GetUnderlyingType(typeof(TSockThreadStutas))) != 1)
    throw new Exception("Delphi enum projections must remain one byte.");

Console.WriteLine("Protocol Delphi-compatible layout checks passed.");

static void AssertSize<T>(int expected) where T : struct
{
    int actual = Marshal.SizeOf<T>();
    if (actual != expected) throw new Exception($"{typeof(T).Name}: {actual} != {expected}");
}

static void AssertOffset<T>(string field, int expected) where T : struct
{
    int actual = checked((int)Marshal.OffsetOf<T>(field));
    if (actual != expected) throw new Exception($"{typeof(T).Name}.{field}: {actual} != {expected}");
}
