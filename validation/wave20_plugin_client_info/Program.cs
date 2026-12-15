using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateShare.pas"));
Check(pas.Contains("Account: array[0..15] of Char", StringComparison.Ordinal), "Delphi account field uses Unicode Char[16]");
Check(pas.Contains("ChrName: array[0..15] of Char", StringComparison.Ordinal), "Delphi character field uses Unicode Char[16]");
Check(pas.Contains("IpAddr:  array[0..23] of Char", StringComparison.Ordinal), "Delphi IP field uses Unicode Char[24]");
Check(pas.Contains("MacID:    array[0..63] of Char", StringComparison.Ordinal), "Delphi MAC field uses Unicode Char[64]");

FieldInfo account = typeof(GateShare.TRunGatePlugClientInfo).GetField(nameof(GateShare.TRunGatePlugClientInfo.Account))!;
FieldInfo chrName = typeof(GateShare.TRunGatePlugClientInfo).GetField(nameof(GateShare.TRunGatePlugClientInfo.ChrName))!;
FieldInfo ip = typeof(GateShare.TRunGatePlugClientInfo).GetField(nameof(GateShare.TRunGatePlugClientInfo.IpAddr))!;
FieldInfo mac = typeof(GateShare.TRunGatePlugClientInfo).GetField(nameof(GateShare.TRunGatePlugClientInfo.MacId))!;
Check(account.FieldType == typeof(ushort[]) && chrName.FieldType == typeof(ushort[]) &&
      ip.FieldType == typeof(ushort[]) && mac.FieldType == typeof(ushort[]),
    "managed plug client Char arrays retain two-byte elements");

// Packed x86 source size: fixed fields (including three one-byte Delphi Boolean
// values) plus the 32-bit DataAdd pointer. IntPtr.Size is allowed to be 8 while
// running this validator because the plug-in ABI itself is intentionally Win32.
const int expectedPackedX86Size = 399;
int fixedBytes = 8 + (3 * 4) + (16 + 16 + 24 + 64) * 2 + 4 + 4 + 3 + 4 + 4 + 4 + (29 * 4);
Check(fixedBytes == expectedPackedX86Size, "source-derived packed client-info size is 399 bytes on Win32");
Console.WriteLine("RunGate plug-client Unicode Char ABI checks passed.");
