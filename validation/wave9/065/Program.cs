using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HTTPService.pas"));
Check(pas.Contains("nParam1 := StrToIntDef(tempstr1, 0);", StringComparison.Ordinal) &&
      pas.Contains("nParam2 := StrToIntDef(tempstr, 0);", StringComparison.Ordinal) &&
      pas.Contains("if nParam1 > nParam2 then", StringComparison.Ordinal) &&
      pas.Contains("nParam2 := nParam1;", StringComparison.Ordinal),
    "source assigns the remainder to the first bound before normalizing the second");

HttpService.ParseLevelRange("10-20", out int low, out int high);
Check((low, high) == (20, 20), "production port preserves Delphi assignment order");
HttpService.ParseLevelRange("20-10", out low, out high);
Check((low, high) == (10, 20), "reverse range is normalized by Delphi's conditional assignment");
HttpService.ParseLevelRange("--12-", out low, out high);
Check((low, high) == (0, 12),
    "leading delimiters are skipped and an empty remainder disables range filtering");
HttpService.ParseLevelRange("$A-$14", out low, out high);
Check((low, high) == (20, 20),
    "hexadecimal remainder and token retain Delphi assignment order");

Console.WriteLine("Wave9/065 HTTPService online range compatibility checks passed.");
