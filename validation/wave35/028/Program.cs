using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MagicIntervalUtils.pas"));
int loadStart = source.IndexOf("procedure TMagicIntervalList.LoadFromFile", StringComparison.Ordinal);
int saveStart = source.IndexOf("procedure TMagicIntervalList.SaveToFile", StringComparison.Ordinal);
Check(loadStart >= 0 && saveStart > loadStart, "Delphi load/save source anchors exist");
string loadSource = source[loadStart..saveStart];
Check(loadSource.Contains("StrToIntDef(sMagicID, -1)", StringComparison.Ordinal) &&
      loadSource.Contains("StrToIntDef(sMagicValue, -1)", StringComparison.Ordinal),
    "Delphi loads both ID and interval through StrToIntDef");

string directory = Path.Combine(Path.GetTempPath(), "wave35-magic-interval-hex-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
string path = Path.Combine(directory, "interval.ini");
try
{
    File.WriteAllText(path,
        "+$10=+$10\r\n-$FFFFFFFF=-$FFFFFFFF\r\n0x20=0x10\r\nx21=x10\r\n0X22=0X10\r\n" +
        "$FFFFFFFF=4\r\n-$80000000=4\r\n-1=4\r\n0x=4\r\n");

    using var list = new MagicIntervalList();
    list.LoadFromFile(path);
    Check(list.Count == 5, "valid signed and C++-style hexadecimal rows load while negative IDs and malformed values are skipped");
    Check(list.Find(16)?.Interval == 16 && list.Find(1)?.Interval == 1 &&
          list.Find(32)?.Interval == 16 && list.Find(33)?.Interval == 16 &&
          list.Find(34)?.Interval == 16,
        "Delphi signed hex, 32-bit reinterpretation, and x/0x prefixes are preserved");
}
finally
{
    Directory.Delete(directory, recursive: true);
}

Console.WriteLine("MagicInterval signed hexadecimal checks passed.");
