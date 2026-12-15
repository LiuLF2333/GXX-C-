using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var matches = Regex.Matches("x find outside; find inside; find inside too; find outside", "find").Cast<Match>().ToArray();
int firstInside = matches[1].Index;
int secondInside = matches[2].Index;
int selectionStart = firstInside;
int selectionLength = secondInside + matches[2].Length - selectionStart;

var fromStart = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart, selectionLength,
    selectionStart, backwards: false, selectionOnly: true);
Check(fromStart?.Index == firstInside, "forward search starts at first match within selection");

var nextInside = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart, selectionLength,
    firstInside + matches[1].Length, backwards: false, selectionOnly: true);
Check(nextInside?.Index == secondInside, "a later in-selection match is considered after skipping outside matches");

var wrappedInside = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart, selectionLength,
    secondInside + matches[2].Length, backwards: false, selectionOnly: true);
Check(wrappedInside?.Index == firstInside, "forward wrap stays inside selected range");

var backwards = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart, selectionLength,
    secondInside, backwards: true, selectionOnly: true);
Check(backwards?.Index == firstInside, "backward search selects prior in-range match");

var emptySelectionUsesWholeDocument = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart, 0,
    matches[0].Index, backwards: false, selectionOnly: true);
Check(emptySelectionUsesWholeDocument?.Index == matches[0].Index, "SynEdit ignores selected-only when no selection exists");

var noMatchesInSelection = ScriptEditorSearchSelectionPolicy.FindNext(matches, selectionStart + 1, 2,
    selectionStart + 1, backwards: false, selectionOnly: true);
Check(noMatchesInSelection is null, "no in-range match remains not found");

Console.WriteLine("ScriptEditorSearchSelectionPolicy checks passed.");
