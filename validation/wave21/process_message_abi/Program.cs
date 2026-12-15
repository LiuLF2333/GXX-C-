using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(IntPtr.Size == 8, "this projection validates the active x64 Delphi build");
var expected = new (string Name, int Offset)[]
{
    (nameof(TProcessMessageLayout64.wIdent), 0),
    (nameof(TProcessMessageLayout64.boLateDelivery), 2),
    (nameof(TProcessMessageLayout64.wParam), 8),
    (nameof(TProcessMessageLayout64.nParam1), 16),
    (nameof(TProcessMessageLayout64.nParam2), 24),
    (nameof(TProcessMessageLayout64.nParam3), 32),
    (nameof(TProcessMessageLayout64.BaseObject), 40),
    (nameof(TProcessMessageLayout64.dwTimeTick), 48),
    (nameof(TProcessMessageLayout64.dwDeliveryTime), 52),
    (nameof(TProcessMessageLayout64.sMsg), 56)
};
foreach (var item in expected)
    Check(ProcessMessageLayout.Offset64(item.Name) == item.Offset,
        $"{item.Name}: expected {item.Offset}, got {ProcessMessageLayout.Offset64(item.Name)}");
Check(ProcessMessageLayout.Size64 == 64, $"size: expected 64, got {ProcessMessageLayout.Size64}");
Check(Marshal.SizeOf<TProcessMessageLayout64>() == Marshal.SizeOf(typeof(TProcessMessageLayout64)), "marshaler size agreement");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "Common", "Grobal2.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
string source = File.ReadAllText(Path.Combine(root!.FullName, "Common", "Grobal2.pas"));
int start = source.IndexOf("TProcessMessage = record", StringComparison.Ordinal);
Check(start >= 0, "Delphi TProcessMessage declaration exists");
string declaration = source[start..source.IndexOf("pTProcessMessage", start, StringComparison.Ordinal)];
foreach (string field in new[] { "wIdent: Word", "boLateDelivery: Boolean", "wParam: Int64", "nParam1: Int64", "nParam2: Int64", "nParam3: Int64", "BaseObject: Int64", "dwTimeTick: LongWord", "dwDeliveryTime: LongWord", "sMsg: AnsiString", "{$IFNDEF CPUX64}" })
    Check(declaration.Contains(field, StringComparison.Ordinal), $"Delphi field anchor: {field}");
Console.WriteLine("TProcessMessage x64 ABI checks passed (64 bytes)");
