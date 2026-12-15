using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

Check(Wave7AddProtectIndexDelimiterPolicy.Extract("1, 2;3|4").SequenceEqual(["1", "2", "3", "4"]),
    "explicit comma/semicolon/pipe and space delimiters split fields");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("'1,2';3").SequenceEqual(["1", "2", "3"]),
    "quote characters themselves delimit; quoted commas are not protected");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("\"1 2\"|3").SequenceEqual(["1", "2", "3"]),
    "double quotes and interior spaces split fields");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("1,,;|| 2\r\n3").SequenceEqual(["1", "2", "3"]),
    "adjacent separators and CR/LF drop empty fields");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("1\t2;3").SequenceEqual(["1\t2", "3"]),
    "tab is not in the supplied whitespace set and remains inside a token");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("1;2\0;3").SequenceEqual(["1", "2"]),
    "PChar content ends at the first embedded NUL");
Check(Wave7AddProtectIndexDelimiterPolicy.Extract("  | ;, \"").Count == 0,
    "separator-only input yields no tokens");

Console.WriteLine("Wave7 Delphi ExtractStrings delimiter checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}
