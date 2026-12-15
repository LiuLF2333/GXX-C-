using GameOfGeeM2.CSharp.Client;

static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException(name);
}

Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse(string.Empty).Count == 0, "empty text creates no items");
Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse(null).Count == 0, "nil Delphi string creates no items");
Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse("\r\n").SequenceEqual(new[] { string.Empty }), "single empty line");
Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse("a\r\nb\nc\r").SequenceEqual(new[] { "a", "b", "c" }), "mixed line endings");
Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse("a\n\n").SequenceEqual(new[] { "a", string.Empty }), "trailing blank line");
Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse("a\0ignored\r\nb").SequenceEqual(new[] { "a" }), "PChar null termination");
foreach (string input in new[] { string.Empty, "\r\n", "a\r\nb\n", "a\n\n", "a\0ignored\r\nb" })
    Check(Wave8_015_DelphiTStringsSetTextPolicy.Parse(input).SequenceEqual(NGItemEditText.SetText(input)),
        $"production TStrings parser matches Delphi for {input.Replace("\0", "\\0", StringComparison.Ordinal)}");

Console.WriteLine("Wave8/015 Delphi TStrings.SetTextStr checks passed.");
