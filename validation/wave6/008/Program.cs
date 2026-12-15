using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var rows = new string?[] { "Merchant North", "merchant South", "Market", "NORTH backup", null };
var events = new List<string>();
var selected = -1;
ConfigMerchantSearchPolicy.Search("  NORTH  ", rows,
    index => { selected = index; events.Add($"select:{index}"); },
    index => events.Add($"click:{index}"));
Check(events.SequenceEqual(["select:0", "click:0", "select:3", "click:3"]),
    "search scans source order and invokes every matching row's click handler");
Check(selected == 3, "last matching row remains selected");

var emptyEvents = new List<int>();
ConfigMerchantSearchPolicy.Search(" \t ", rows, emptyEvents.Add, emptyEvents.Add);
Check(emptyEvents.Count == 0, "empty trimmed input exits without selection side effects");

var caseRows = new[] { "AbC", "abc", "aBc" };
var matches = new List<int>();
ConfigMerchantSearchPolicy.Search("BC", caseRows, matches.Add, _ => { });
Check(matches.SequenceEqual([0, 1, 2]), "matching is case-insensitive after lowercasing both strings");

var none = new List<int>();
ConfigMerchantSearchPolicy.Search("missing", rows, none.Add, _ => { });
Check(none.Count == 0, "no match leaves current selection untouched");

Console.WriteLine("ConfigMerchantSearchPolicy checks passed.");
