using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Native ABI projection of M2Definition.TSendMessage. BaseObject and Buff are
/// represented as opaque native pointers; ownership remains with the engine.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct TSendMessageLayout
{
    public ushort wIdent;
    public nint wParam;
    public nint nParam1;
    public nint nParam2;
    public nint nParam3;
    public nint BaseObject;
    public uint dwTimeTick;
    public uint dwDeliveryTime;
    [MarshalAs(UnmanagedType.I1)] public bool boLateDelivery;
    public nint Buff;
    public int BuffLen;
}

public static class SendMessageLayout
{
    public static int Size => Marshal.SizeOf<TSendMessageLayout>();

    public static int OffsetOf(string fieldName) =>
        Marshal.OffsetOf<TSendMessageLayout>(fieldName).ToInt32();
}
