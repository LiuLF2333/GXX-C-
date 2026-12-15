using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

Wave8_035_LoginGateProtocolLayout.Validate();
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

Check(Wave8_035_LoginGateProtocol._STR_GRID_INDEX == "网关", "grid label");
Check(Wave8_035_LoginGateProtocol._STR_NOW_START == "正在启动登陆网关...", "login startup text");
Check(Wave8_035_LoginGateProtocol._STR_NOW_STOP == "在线", "login stop text");
Check(Wave8_035_LoginGateProtocol._STR_CONFIG_FILE == @".\Config.ini", "literal config path");
Check(Wave8_035_LoginGateProtocol.FIRST_PAKCET_MAX_LEN == 80, "first packet limit");
Check(Wave8_035_LoginGateProtocol._IDM_SERVERSOCK_MSG == 0x7E8, "socket message offset");
Check(Wave8_035_LoginGateProtocol._IDM_TIMER_THREAD_INFO == 0x7EC, "thread timer offset");

var pack = new TCmdPack { Recog = -5, Ident = 1, Param = 2, Tag = 3, Series = 4 };
var message = TDefaultMessage.From(pack);
Check(message.ToCmdPack().Recog == -5 && message.ToCmdPack().Series == 4, "default message alias projection");

Console.WriteLine("LoginGate protocol declarations match Delphi layout and constants.");

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}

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
