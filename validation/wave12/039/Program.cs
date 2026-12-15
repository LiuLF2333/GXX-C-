using GameOfGeeM2.CSharp.M2Engine.Forms;

var choices = ViewListItemSourcePolicy.CreateAvailableChoices(["Duplicate", "Middle", "Duplicate"]);
Require(choices.Select(item => item.ItemIndex).SequenceEqual([0, 1, 2]),
    "available choices use each StdItemList row's zero-based ordinal");
Require(choices.Select(item => item.ItemName).SequenceEqual(["Duplicate", "Middle", "Duplicate"]),
    "duplicate displayed names remain attached to separate source ordinals");
Require(choices[0].ChoiceText == "Duplicate" && choices[2].ChoiceText == "Duplicate",
    "available display text is the name without discarding its indexed row");

var existing = new ViewListItemSource(2, "Duplicate");
var added = ViewListItemSourcePolicy.AddSelected([existing], [choices[0], choices[2]]);
Require(added.Select(item => item.ItemIndex).SequenceEqual([2, 0]),
    "selection adds same-named rows by ordinal and avoids a duplicate existing ordinal");
Require(added.Select(item => item.ItemName).SequenceEqual(["Duplicate", "Duplicate"]),
    "selected row values stay paired with their original ordinals");
Require(added.Select(item => item.RuleText).SequenceEqual(["2  Duplicate", "0  Duplicate"]),
    "configured list text exposes Delphi's persisted ItemIdx with its value");

var saved = ViewListItemSourcePolicy.SortForSave(added);
Require(saved.Select(item => item.ItemIndex).SequenceEqual([0, 2]),
    "save orders rows by the zero-based index stored in TSortItem.ItemIdx");
Require(saved.Select(item => item.ItemName).SequenceEqual(["Duplicate", "Duplicate"]),
    "save preserves both values when item names collide");

var allSaved = ViewListItemSourcePolicy.SortForSave(choices);
Require(allSaved.Select(item => (item.ItemIndex, item.ItemName)).SequenceEqual(
    [(0, "Duplicate"), (1, "Middle"), (2, "Duplicate")]),
    "add-all/save projection preserves the complete indexed source sequence");

Console.WriteLine("Wave12/039 ViewList item-source index regression passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
