using System.Numerics;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var repo = FindGameRoot(AppContext.BaseDirectory);
Check(File.Exists(Path.Combine(repo, "Common", "Grobal2.pas")) &&
      File.Exists(Path.Combine(repo, "CSharpPort", "staged", "Common", "Grobal2.cs")),
    "Common Grobal2 source and staged candidate exist");

string pascal = File.ReadAllText(Path.Combine(repo, "Common", "Grobal2.pas"));
string candidate = File.ReadAllText(Path.Combine(repo, "CSharpPort", "staged", "Common", "Grobal2.cs"));
var delphiLiterals = ReadPascalIntegerConstants(pascal);
var csharpLiterals = ReadCSharpIntegerConstants(candidate);
int compared = 0;
foreach ((string name, BigInteger expected) in delphiLiterals)
{
    if (!csharpLiterals.TryGetValue(name, out BigInteger actual)) continue;
    Check(actual == expected, $"{name} matches the active Delphi integer constant ({expected} vs {actual})");
    compared++;
}
Check(compared > 2_500, "source and candidate share a broad set of explicit integer protocol constants");

Check(Grobal2.MG_EDCODE == "GEEM2" && pascal.Contains("MG_EDCODE = 'GEEM2'", StringComparison.Ordinal),
    "login marker preserves the source literal");
Check(Grobal2.ALL_BAG_ITEM_COUNT == 206 &&
      pascal.Contains("ALL_BAG_ITEM_COUNT = DEF_MAX_BAG_ITEM + MAX_EXT_BAG_PAGE_COUNT * MAX_EXT_ONE_PAGE_ITEM_COUNT", StringComparison.Ordinal),
    "bag array extent includes the base bag and four extension pages");
Check(Grobal2.RC_MERCHANT == Grobal2.RC_ANIMAL && Grobal2.RC_MERCHANT == 50 &&
      pascal.Contains("RC_MERCHANT = RC_ANIMAL", StringComparison.Ordinal),
    "merchant race aliases the peaceful animal/NPC race");
Check(Grobal2.CM_43HIT == 3043 && Grobal2.SM_OUTOFCONNECTION == 528,
    "active attack and disconnect message identifiers remain stable");

Console.WriteLine($"Common/Grobal2 source contracts passed ({compared} explicit integer constants compared); Release warnings are errors.");

static string FindGameRoot(string start)
{
    for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "Grobal2.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}

static Dictionary<string, BigInteger> ReadPascalIntegerConstants(string source)
{
    int begin = Regex.Match(source, @"(?im)^\s*const\s*$").Index;
    Match typeMarker = Regex.Match(source[begin..], @"(?im)^\s*type\s*$");
    Check(typeMarker.Success, "Delphi constant section has a type-section boundary");
    string section = source.Substring(begin, typeMarker.Index);
    section = Regex.Replace(section, @"\{[\s\S]*?\}|\(\*[\s\S]*?\*\)|//[^\r\n]*", string.Empty);
    var values = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
    foreach (Match declaration in Regex.Matches(section,
                 @"(?m)^\s*(?<name>[A-Za-z_]\w*)\s*=\s*(?<value>\$[0-9A-Fa-f]+|-?\d+)\s*;"))
        values[declaration.Groups["name"].Value] = ParseInteger(declaration.Groups["value"].Value);
    return values;
}

static Dictionary<string, BigInteger> ReadCSharpIntegerConstants(string source)
{
    var values = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
    foreach (Match declaration in Regex.Matches(source,
                 @"(?m)^\s*public const (?:int|uint|ushort|byte|long)\s+(?<name>[A-Za-z_]\w*)\s*=\s*(?<value>0x[0-9A-Fa-f]+[uUlL]*|-?\d+[uUlL]*)\s*;"))
        values[declaration.Groups["name"].Value] = ParseInteger(declaration.Groups["value"].Value);
    return values;
}

static BigInteger ParseInteger(string text)
{
    text = text.TrimEnd('u', 'U', 'l', 'L');
    if (text.StartsWith('$')) return BigInteger.Parse("0" + text[1..], System.Globalization.NumberStyles.HexNumber);
    if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        return BigInteger.Parse("0" + text[2..], System.Globalization.NumberStyles.HexNumber);
    return BigInteger.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
}
