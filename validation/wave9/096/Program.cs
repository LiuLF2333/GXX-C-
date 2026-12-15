using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Definition.pas"));
int declaration = delphi.IndexOf("TCustomMagicStatus = record", StringComparison.Ordinal);
Check(declaration >= 0, "Delphi declares TCustomMagicStatus");
string recordBody = delphi[declaration..delphi.IndexOf("end;", declaration, StringComparison.Ordinal)];
string[] fields = ["MagicLevel: Byte", "MagicID: Word", "EffectiveTime: Word", "StartTick: LongWord"];
int previous = -1;
foreach (string field in fields)
{
    int current = recordBody.IndexOf(field, StringComparison.Ordinal);
    Check(current > previous, $"Delphi field order includes {field}");
    previous = current;
}

Check(Marshal.SizeOf<TCustomMagicStatus>() == 12, "Delphi TCustomMagicStatus is 12 bytes");
Check(Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.MagicLevel)).ToInt32() == 0,
    "MagicLevel offset");
Check(Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.MagicID)).ToInt32() == 2,
    "MagicID offset with Delphi word alignment");
Check(Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.EffectiveTime)).ToInt32() == 4,
    "EffectiveTime offset");
Check(Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.StartTick)).ToInt32() == 8,
    "StartTick offset with 32-bit alignment");

Console.WriteLine("Wave9/096 M2Definition custom magic status layout checks passed.");
