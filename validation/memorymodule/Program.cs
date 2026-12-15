using GameOfGeeM2.CSharp.Common;

static byte[] MinimalPe()
{
    var b = new byte[0x200];
    static void W16(byte[] x, int o, ushort v) { x[o] = (byte)v; x[o + 1] = (byte)(v >> 8); }
    static void W32(byte[] x, int o, uint v) { W16(x, o, (ushort)v); W16(x, o + 2, (ushort)(v >> 16)); }
    W16(b, 0, 0x5A4D); W32(b, 0x3C, 0x40);
    bool x64 = Environment.Is64BitProcess;
    W32(b, 0x40, 0x00004550); W16(b, 0x44, x64 ? (ushort)0x8664 : (ushort)0x14C); W16(b, 0x46, 1); W16(b, 0x54, x64 ? (ushort)240 : (ushort)224);
    int opt = 0x58;
    W16(b, opt, x64 ? (ushort)0x20B : (ushort)0x10B); W32(b, opt + 32, 0x1000); W32(b, opt + 56, 0x2000); W32(b, opt + 60, 0x200); if (!x64) W32(b, opt + 92, 16);
    int sec = opt + (x64 ? 240 : 224); W32(b, sec + 8, 0x1000); W32(b, sec + 12, 0x1000); W32(b, sec + 16, 0); W32(b, sec + 20, 0);
    return b;
}

static void Check(byte[] bytes, int expectedStage)
{
    int stage = -1;
    var module = MemoryModuleLoader.MemoryLoadLibary(bytes, ref stage);
    if (module != null) throw new Exception("Malformed/synthetic DLL should not execute in this harness.");
    if (stage != expectedStage) throw new Exception($"Expected run stage {expectedStage}, got {stage}.");
}

var shortData = new byte[10]; Check(shortData, 0);
var badDos = new byte[0x200]; Check(badDos, 1);
var badNtBounds = new byte[0x100]; badNtBounds[0] = 0x4D; badNtBounds[1] = 0x5A; badNtBounds[0x3C] = 0xF0; Check(badNtBounds, 2);
var badPe = MinimalPe(); badPe[0x40] = 0; Check(badPe, 3);
var wrongMachine = MinimalPe(); wrongMachine[0x44] = Environment.Is64BitProcess ? (byte)0x4C : (byte)0x64; wrongMachine[0x45] = Environment.Is64BitProcess ? (byte)0x01 : (byte)0x86; Check(wrongMachine, 4);
var badAlignment = MinimalPe(); badAlignment[0x58 + 32] = 1; Check(badAlignment, 5);
int noAttachStage = -1;
if (MemoryModuleLoader.MemoryLoadLibary(MinimalPe(), ref noAttachStage, isProcessAttach: false) != null || noAttachStage != 6)
    throw new Exception("Expected unsupported no-attach mode to fail at stage 6.");
Console.WriteLine("MemoryModule validation stages passed.");
