using System.Text.RegularExpressions;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCombatPowerUtils.pas"));
Match doSearch = Regex.Match(source,
    @"function TCombatPowerVarMgr\.DoSearch\(.*?\nend;",
    RegexOptions.Singleline | RegexOptions.CultureInvariant);
Check(doSearch.Success, "Delphi DoSearch method located");
Check(doSearch.Value.Contains("H := I - 1", StringComparison.Ordinal), "equal comparison moves the high bound left");
Check(doSearch.Value.Contains("Index := L", StringComparison.Ordinal), "search returns the final lower-bound index");

var names = new[] { "alpha", "duplicate", "duplicate", "duplicate", "omega" };
Check(Wave9_085_CombatPowerVariableSearchPolicy.Search(
    names, "duplicate", out int duplicateIndex, StringComparer.OrdinalIgnoreCase),
    "duplicate search succeeds");
Check(duplicateIndex == 1, "binary search continues left to the first equal item");

Check(!Wave9_085_CombatPowerVariableSearchPolicy.Search(
    names, "delta", out int insertionIndex, StringComparer.OrdinalIgnoreCase),
    "missing search fails");
Check(insertionIndex == 1, "missing search returns sorted insertion point");
Check(Wave9_085_CombatPowerVariableSearchPolicy.Search(
    names, "OMEGA", out int lastIndex, StringComparer.OrdinalIgnoreCase) && lastIndex == 4,
    "case-insensitive final item search");

using var production = new CombatPowerVariableManager();
production.Add("alpha", 0, 0, 0, string.Empty);
var firstDuplicate = production.Add("bravo", 0, 0, 0, string.Empty)!;
production.Add("charlie", 0, 0, 0, string.Empty)!.Name = "duplicate";
production.Add("delta", 0, 0, 0, string.Empty)!.Name = "duplicate";
firstDuplicate.Name = "duplicate";
production.Add("omega", 0, 0, 0, string.Empty);
Check(ReferenceEquals(production.GetValueRecord("DUPLICATE"), firstDuplicate),
    "production manager lookup selects the first matching duplicate");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var cp936 = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
var byteLimitedManager = new CombatPowerVariableManager(cp936);
var byteLimited = byteLimitedManager.Add(new string('中', 21), 0, 0, 0, string.Empty)!;
Check(byteLimited.Name == new string('中', 20), "production Add enforces the Delphi 40-byte ANSI name limit");
byteLimited.Name = new string('中', 21);
Check(byteLimited.Name == new string('中', 20), "production name setter enforces the Delphi 40-byte ANSI limit");
byteLimitedManager.Dispose();

Console.WriteLine("Wave9/085 CombatPower variable search checks passed.");
