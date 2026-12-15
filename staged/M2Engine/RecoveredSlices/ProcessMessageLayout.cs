using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Native layout projection of Common/Grobal2.pas TProcessMessage for the
/// active 64-bit M2 build. The Delphi AnsiString field is represented by its
/// native pointer-sized slot; managed string lifetime is owned by the adapter.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct TProcessMessageLayout64
{
    public ushort wIdent;
    [MarshalAs(UnmanagedType.I1)] public bool boLateDelivery;
    public long wParam;
    public long nParam1;
    public long nParam2;
    public long nParam3;
    public long BaseObject;
    public uint dwTimeTick;
    public uint dwDeliveryTime;
    public nint sMsg;
}

public static class ProcessMessageLayout
{
    public static int Size64 => Marshal.SizeOf<TProcessMessageLayout64>();
    public static int Offset64(string fieldName) => Marshal.OffsetOf<TProcessMessageLayout64>(fieldName).ToInt32();
}
