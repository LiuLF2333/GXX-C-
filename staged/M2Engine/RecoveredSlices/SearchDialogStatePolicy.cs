namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Search/replace values held by the legacy editor's process-wide search state.</summary>
public sealed record SearchDialogState(
    bool Backwards,
    bool CaseSensitive,
    bool FromCaret,
    bool SelectionOnly,
    bool WholeWords,
    bool RegularExpression,
    bool UseSelectionOrWordAtCaret,
    string SearchText,
    string SearchHistory,
    string ReplaceText,
    string ReplaceHistory);

/// <summary>Values visible in the search dialog when it returns mrOK.</summary>
public sealed record SearchDialogValues(
    bool Backwards,
    bool CaseSensitive,
    bool FromCaret,
    bool SelectionOnly,
    bool WholeWords,
    bool RegularExpression,
    string SearchText,
    string SearchHistory,
    string ReplaceText,
    string ReplaceHistory);

/// <summary>Source-facing dialog and editor calls required by ShowSearchReplaceDialog.</summary>
public interface ISearchDialogStateHost
{
    SearchDialogValues? ShowDialog(bool replace, SearchDialogValues initialValues);
    void DoSearchReplaceText(bool replace, bool backwards);
}

/// <summary>
/// Ports fTxtEditor.ShowSearchReplaceDialog state projection and commit ordering.
/// The editor widget, modal form, and SynEdit operation remain host responsibilities.
/// </summary>
public static class SearchDialogStatePolicy
{
    public static SearchDialogState Execute(
        SearchDialogState state,
        bool replace,
        bool hasSelection,
        bool selectionIsSingleLine,
        string? selectedText,
        string? wordAtCaret,
        bool dialogDefaultRegex,
        ISearchDialogStateHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(host);

        string initialSearch = state.SearchText;
        if (state.UseSelectionOrWordAtCaret)
            initialSearch = hasSelection && selectionIsSingleLine
                ? selectedText ?? string.Empty
                : wordAtCaret ?? string.Empty;

        // Delphi assigns the other options but leaves SearchRegularExpression at
        // the form's DFM default instead of copying gbSearchRegex into the dialog.
        var initial = new SearchDialogValues(
            state.Backwards,
            state.CaseSensitive,
            state.FromCaret,
            state.SelectionOnly,
            state.WholeWords,
            dialogDefaultRegex,
            initialSearch,
            state.SearchHistory,
            replace ? state.ReplaceText : string.Empty,
            replace ? state.ReplaceHistory : string.Empty);

        SearchDialogValues? chosen = host.ShowDialog(replace, initial);
        if (chosen is null) return state;

        // Preserve Delphi assignment order; a later callback failure does not roll
        // back already committed globals.
        var committed = state with { Backwards = chosen.Backwards };
        committed = committed with { CaseSensitive = chosen.CaseSensitive };
        committed = committed with { FromCaret = chosen.FromCaret };
        committed = committed with { SelectionOnly = chosen.SelectionOnly };
        committed = committed with { WholeWords = chosen.WholeWords };
        committed = committed with { RegularExpression = chosen.RegularExpression };
        committed = committed with { SearchText = chosen.SearchText };
        committed = committed with { SearchHistory = chosen.SearchHistory };
        if (replace)
        {
            committed = committed with { ReplaceText = chosen.ReplaceText };
            committed = committed with { ReplaceHistory = chosen.ReplaceHistory };
        }

        // FSearchFromCaret is copied before the empty-text guard. A nonempty query
        // runs the selected search/replace and then forces the next search from caret.
        if (committed.SearchText.Length != 0)
        {
            host.DoSearchReplaceText(replace, committed.Backwards);
            committed = committed with { FromCaret = true };
        }
        return committed;
    }
}
