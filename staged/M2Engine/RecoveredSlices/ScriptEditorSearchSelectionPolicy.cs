using System.Text.RegularExpressions;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Applies SynEdit's selected-text range when choosing the next script search match.</summary>
public static class ScriptEditorSearchSelectionPolicy
{
    public static Match? FindNext(
        IEnumerable<Match> matches,
        int selectionStart,
        int selectionLength,
        int start,
        bool backwards,
        bool selectionOnly)
    {
        ArgumentNullException.ThrowIfNull(matches);

        int selectionEnd = selectionStart + selectionLength;
        IEnumerable<Match> candidates = matches;
        // SynEdit ignores ssoSelectedOnly when there is no active selection.
        if (selectionOnly && selectionLength > 0)
            candidates = candidates.Where(match =>
                match.Index >= selectionStart && match.Index + match.Length <= selectionEnd);

        var ordered = candidates.ToArray();
        if (ordered.Length == 0) return null;

        Match? selected = backwards
            ? ordered.LastOrDefault(match => match.Index < start)
            : ordered.FirstOrDefault(match => match.Index >= start);

        // Like the editor's ordinary find operation, reaching the edge wraps within
        // the active search range. With selection-only enabled that range is selection.
        return selected ?? (backwards ? ordered[^1] : ordered[0]);
    }
}
