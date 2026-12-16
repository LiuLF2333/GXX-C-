using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmItemDropLog.pas"));
Check(source.Contains("S6, S7", StringComparison.Ordinal) &&
      source.Contains("StrToIntDef(S6, 0)", StringComparison.Ordinal) &&
      source.Contains("StrToIntDef(S7, 0)", StringComparison.Ordinal),
    "Delphi parses both coordinate fields with StrToIntDef and zero as the fallback");

Check(ItemDropLogParser.ParseDelphiIntegerDefault("$7FFFFFFF") == int.MaxValue,
    "positive hex at the signed maximum remains positive");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("$80000000") == int.MinValue,
    "hex high bit maps to the signed 32-bit minimum");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("$FFFFFFFF") == -1,
    "all-one hex bit pattern maps to negative one");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-$7FFFFFFF") == -int.MaxValue,
    "negative signed hex applies the leading sign");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-$80000000") == int.MinValue,
    "negating the signed minimum preserves the unchecked bit pattern");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-$FFFFFFFF") == 1,
    "negating the all-one bit pattern wraps to one");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("+$FFFFFFFF") == -1,
    "positive sign preserves the all-one bit pattern");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("$100000000") == 0,
    "hex values wider than 32 bits use the StrToIntDef fallback");

Console.WriteLine("ItemDropLog Delphi signed-hex boundary checks passed.");
