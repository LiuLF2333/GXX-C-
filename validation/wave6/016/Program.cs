using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var baseline = new SearchDialogState(false, false, false, false, false, true, true,
    "prior", "history", "replacement", "replace-history");

// Same-line selection wins over the saved query; regex control uses the dialog default,
// because the Delphi method never initializes SearchRegularExpression from its global.
var host = new FakeHost(values => values with { SearchText = "chosen", SearchHistory = "new-history" });
var result = SearchDialogStatePolicy.Execute(baseline, replace: true, hasSelection: true,
    selectionIsSingleLine: true, selectedText: "selected text", wordAtCaret: "caret-word",
    dialogDefaultRegex: false, host);
Check(host.Initial!.SearchText == "selected text", "single-line selection seeds dialog text");
Check(host.Initial.RegularExpression == false, "dialog regex remains its form default");
Check(host.Initial.ReplaceText == "replacement" && host.Initial.ReplaceHistory == "replace-history",
    "replace dialog receives replace text and history");
Check(result.SearchText == "chosen" && result.SearchHistory == "new-history" && result.FromCaret,
    "accepted values commit, search executes, and next search starts from caret");
Check(result.ReplaceText == "replacement" && result.ReplaceHistory == "replace-history",
    "replace values are committed from the accepted dialog");
Check(host.Events.SequenceEqual(new[] { "show:replace", "search:replace:forward" }), "show then operation order");

// A multi-line selection does not seed the search text; the current word is used instead.
var wordHost = new FakeHost(values => values);
SearchDialogStatePolicy.Execute(baseline with { UseSelectionOrWordAtCaret = true }, replace: false,
    hasSelection: true, selectionIsSingleLine: false, selectedText: "two\nlines", wordAtCaret: "word",
    dialogDefaultRegex: true, wordHost);
Check(wordHost.Initial!.SearchText == "word", "multi-line selection falls back to word at caret");
Check(wordHost.Initial.ReplaceText == "" && wordHost.Initial.ReplaceHistory == "",
    "search-only dialog does not receive replace history");

// Cancel leaves every persistent option and text untouched and never searches.
var cancelHost = new FakeHost(_ => null);
var cancelled = SearchDialogStatePolicy.Execute(baseline, replace: true, hasSelection: false,
    selectionIsSingleLine: false, selectedText: "ignored", wordAtCaret: "ignored",
    dialogDefaultRegex: false, cancelHost);
Check(Equals(cancelled, baseline), "cancel preserves global state");
Check(cancelHost.Events.SequenceEqual(new[] { "show:replace" }), "cancel has no commit/search side effects");

// An empty accepted search updates option globals but does not call the search routine.
var emptyHost = new FakeHost(values => values with { SearchText = "" });
var empty = SearchDialogStatePolicy.Execute(baseline, replace: false, hasSelection: false,
    selectionIsSingleLine: false, selectedText: null, wordAtCaret: null,
    dialogDefaultRegex: false, emptyHost);
Check(empty.SearchText == "" && !empty.FromCaret, "empty accepted query does not force caret mode");
Check(emptyHost.Events.SequenceEqual(new[] { "show:search" }), "empty query skips search call");

// A search callback failure propagates after accepted settings are committed to the result path.
var throwingHost = new FakeHost(values => values with { SearchText = "find" })
{ SearchException = new InvalidOperationException("search failed") };
try
{
    SearchDialogStatePolicy.Execute(baseline, replace: false, hasSelection: false,
        selectionIsSingleLine: false, selectedText: null, wordAtCaret: null,
        dialogDefaultRegex: false, throwingHost);
    throw new InvalidOperationException("expected search failure");
}
catch (InvalidOperationException ex) when (ex.Message == "search failed") { }

Console.WriteLine("SearchDialogStatePolicy checks passed.");

sealed class FakeHost(Func<SearchDialogValues, SearchDialogValues?> choose) : ISearchDialogStateHost
{
    public SearchDialogValues? Initial { get; private set; }
    public List<string> Events { get; } = [];
    public Exception? SearchException { get; init; }

    public SearchDialogValues? ShowDialog(bool replace, SearchDialogValues initialValues)
    {
        Events.Add(replace ? "show:replace" : "show:search");
        Initial = initialValues;
        return choose(initialValues);
    }

    public void DoSearchReplaceText(bool replace, bool backwards)
    {
        Events.Add($"search:{(replace ? "replace" : "search")}:{(backwards ? "backward" : "forward")}");
        if (SearchException is not null) throw SearchException;
    }
}
