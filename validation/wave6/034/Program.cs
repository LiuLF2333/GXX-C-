using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var fields = new (string Name, int Size)[]
{
    (nameof(TSendMessageLayout.wIdent), 2),
    (nameof(TSendMessageLayout.wParam), IntPtr.Size),
    (nameof(TSendMessageLayout.nParam1), IntPtr.Size),
    (nameof(TSendMessageLayout.nParam2), IntPtr.Size),
    (nameof(TSendMessageLayout.nParam3), IntPtr.Size),
    (nameof(TSendMessageLayout.BaseObject), IntPtr.Size),
    (nameof(TSendMessageLayout.dwTimeTick), 4),
    (nameof(TSendMessageLayout.dwDeliveryTime), 4),
    (nameof(TSendMessageLayout.boLateDelivery), 1),
    (nameof(TSendMessageLayout.Buff), IntPtr.Size),
    (nameof(TSendMessageLayout.BuffLen), 4)
};

int cursor = 0;
int maxAlignment = 1;
foreach (var field in fields)
{
    int alignment = Math.Min(field.Size, 8);
    cursor = Align(cursor, alignment);
    Check(SendMessageLayout.OffsetOf(field.Name) == cursor,
        $"{field.Name} offset: expected {cursor}, got {SendMessageLayout.OffsetOf(field.Name)}");
    cursor += field.Size;
    maxAlignment = Math.Max(maxAlignment, alignment);
}
int expectedSize = Align(cursor, maxAlignment);
Check(SendMessageLayout.Size == expectedSize,
    $"native size: expected {expectedSize}, got {SendMessageLayout.Size}");
Check(Marshal.SizeOf<TSendMessageLayout>() == Marshal.SizeOf(typeof(TSendMessageLayout)),
    "generic and runtime marshaler sizes agree");

var message = new TSendMessageLayout
{
    wIdent = 0xBEEF,
    wParam = (nint)0x1234,
    nParam1 = (nint)(-17),
    nParam2 = unchecked((nint)((long)int.MaxValue + 1)),
    nParam3 = unchecked((nint)(-1L)),
    BaseObject = (nint)0x5678,
    dwTimeTick = uint.MaxValue,
    dwDeliveryTime = 0xAABBCCDD,
    boLateDelivery = true,
    Buff = (nint)0x9ABC,
    BuffLen = -1
};
Check(message.wIdent == 0xBEEF && message.nParam1 == -17 && message.dwTimeTick == uint.MaxValue,
    "native and 32-bit source values remain representable");
Check(message.boLateDelivery && message.BuffLen == -1, "one-byte Delphi Boolean and signed length fields");

Console.WriteLine($"TSendMessage ABI checks passed ({IntPtr.Size * 8}-bit, {SendMessageLayout.Size} bytes).");

static int Align(int value, int alignment) => (value + alignment - 1) & -alignment;
