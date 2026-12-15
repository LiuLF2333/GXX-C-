using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Size<T>(int expected) where T : struct
{
    int actual = Marshal.SizeOf<T>();
    if (actual != expected) throw new InvalidOperationException($"{typeof(T).Name}: expected {expected}, got {actual}.");
}

static int Offset<T>(string field) where T : struct => checked((int)Marshal.OffsetOf<T>(field));

Size<TListFunc>(132);
Size<TMemuFunc>(152);
Size<TClientContextFunc>(256);
Size<TRunGateFunc>(348);
Size<TAppFuncDef>(4892);

if (Offset<TAppFuncDef>(nameof(TAppFuncDef.PluginID)) != 0 ||
    Offset<TAppFuncDef>(nameof(TAppFuncDef.List)) != 4 ||
    Offset<TAppFuncDef>(nameof(TAppFuncDef.Menu)) != 136 ||
    Offset<TAppFuncDef>(nameof(TAppFuncDef.Context)) != 288 ||
    Offset<TAppFuncDef>(nameof(TAppFuncDef.RunGate)) != 544 ||
    Offset<TAppFuncDef>(nameof(TAppFuncDef.Reserved)) != 892)
    throw new InvalidOperationException("TAppFuncDef field offsets differ from the Win32 Delphi ABI.");

if (Marshal.SizeOf<TDefaultMessage>() != 16)
    throw new InvalidOperationException("TDefaultMessage must be 16 bytes.");

if (Marshal.GetFunctionPointerForDelegate(new TNotifyEventEx(_ => { })) == IntPtr.Zero)
    throw new InvalidOperationException("StdCall notify callback conversion failed.");

Console.WriteLine("Win32 plug-in ABI sizes and TAppFuncDef offsets passed: 132/152/256/348/4892 bytes.");
