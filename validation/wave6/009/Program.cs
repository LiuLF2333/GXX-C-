using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var values = new[] { "Overview", "QUEST", "Quest" };
var compared = new List<(string? Left, string? Right)>();
bool found = MissionPageCaptionLookupPolicy.Contains("quest", values, Compare);
Check(found, "case-insensitive matching returns true");
Check(compared.SequenceEqual(new (string?, string?)[] { ("quest", "Overview"), ("quest", "QUEST") }),
    "preserves list order and stops on first match");

compared.Clear();
Check(!MissionPageCaptionLookupPolicy.Contains("Missing", values, Compare), "unmatched caption returns false");
Check(compared.Count == values.Length, "no match scans entire list");

compared.Clear();
Check(!MissionPageCaptionLookupPolicy.Contains("anything", Array.Empty<string>(), Compare), "empty list returns false");
Check(compared.Count == 0, "empty list performs no comparisons");

compared.Clear();
Check(MissionPageCaptionLookupPolicy.Contains(null, new string?[] { null! }, Compare), "null inputs are passed to runtime comparator");
Check(compared.SequenceEqual(new (string?, string?)[] { (null, null) }), "null strings pass through unchanged");

Console.WriteLine("MissionPageCaptionLookupPolicy checks passed.");

bool Compare(string? left, string? right)
{
    compared.Add((left, right));
    return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
