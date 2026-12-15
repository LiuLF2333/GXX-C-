using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Need(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var basic = new QuestItemSnapshot(1, "Dragon Potion", "Renamed Potion", 1, 12, true);
Need(QuestItemMatchPolicy.MatchesName(basic, "dragon potion", fullNameCheck: true, checkChangedName: false),
    "FullNameCheck is case-insensitive against the standard name.");
Need(!QuestItemMatchPolicy.MatchesName(basic, "dragon", fullNameCheck: true, checkChangedName: false),
    "FullNameCheck requires the whole name.");
Need(QuestItemMatchPolicy.MatchesName(basic, "Dragon", fullNameCheck: false, checkChangedName: false),
    "Partial-name Pos matches a case-sensitive substring.");
Need(!QuestItemMatchPolicy.MatchesName(basic, "dragon", fullNameCheck: false, checkChangedName: false),
    "Partial-name Pos remains case-sensitive.");

Need(!QuestItemMatchPolicy.MatchesName(basic, " Dragon Potion ", fullNameCheck: true, checkChangedName: false),
    "The source does not Trim a full-name query.");
Need(QuestItemMatchPolicy.MatchesName(basic, "Dragon ", fullNameCheck: false, checkChangedName: false),
    "Substring matching preserves trailing query whitespace when present in the candidate.");
Need(!QuestItemMatchPolicy.MatchesName(basic, "Potion ", fullNameCheck: false, checkChangedName: false),
    "Substring matching does not normalize trailing whitespace.");
Need(QuestItemMatchPolicy.MatchesName(basic, "", fullNameCheck: false, checkChangedName: false),
    "Delphi Pos with an empty search string matches at offset one.");
Need(!QuestItemMatchPolicy.MatchesName(basic with { StandardName = "" }, "", fullNameCheck: true, checkChangedName: false) == false,
    "Exact empty names compare equal.");

Need(QuestItemMatchPolicy.ResolveMatchName(basic, checkChangedName: true) == "Renamed Potion",
    "A marked, indexed item uses its changed name.");
Need(QuestItemMatchPolicy.ResolveMatchName(basic with { ChangedNameMarker = 0 }, checkChangedName: true) == "Dragon Potion",
    "Changed-name marker must equal one.");
Need(QuestItemMatchPolicy.ResolveMatchName(basic with { ItemIndex = 0 }, checkChangedName: true) == "Dragon Potion",
    "Changed name is ignored for an empty item slot.");
Need(QuestItemMatchPolicy.ResolveMatchName(basic with { ChangedName = "" }, checkChangedName: true) == "Dragon Potion",
    "Changed name must be non-empty.");
Need(QuestItemMatchPolicy.ResolveMatchName(basic, checkChangedName: false) == "Dragon Potion",
    "Changed-name checking can be disabled.");

var stack = QuestItemMatchPolicy.GetContribution(basic);
Need(stack.Count == 13 && stack.DurabilityParameter == 12 && stack.Durability == 12,
    "Stackable count is Dura+1; parameter/max durability use Dura.");
var single = QuestItemMatchPolicy.GetContribution(basic with { IsOverlappable = false, Durability = 12 });
Need(single.Count == 1 && single.DurabilityParameter == 12,
    "Non-stackable count is one, regardless of Dura.");

var totals = new QuestItemTotals(0, 0, 0)
    .Add(stack)
    .Add(QuestItemMatchPolicy.GetContribution(basic with { Durability = 20, IsOverlappable = false }));
Need(totals == new QuestItemTotals(14, 32, 20), "Totals add count and Dura, tracking max Dura independently.");

Need(!QuestItemMatchPolicy.TryMatch(basic, "absent", true, false, out var noMatch) && noMatch == default,
    "Non-match has no quantity contribution.");
Need(QuestItemMatchPolicy.TryMatch(basic, "Dragon Potion", true, false, out var match) && match == stack,
    "Match returns per-item quantity contribution.");

Console.WriteLine("Quest item name, Trim, quantity, and durability checks passed.");

