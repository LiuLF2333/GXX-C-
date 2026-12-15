using System.Text.RegularExpressions;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>SynEdit replacement actions used by the script editor's prompted search.</summary>
public enum ScriptEditorReplaceChoice
{
    Cancel,
    Replace,
    Skip,
    ReplaceAll
}

public readonly record struct ScriptEditorReplacement(int Index, int Length, string Text);

public sealed record ScriptEditorReplaceAllResult(
    string Text,
    IReadOnlyList<ScriptEditorReplacement> Applied);

/// <summary>
/// Applies prompted replacements in search order. A ReplaceAll choice accepts the current
/// match and disables later prompts, matching SynEdit's raReplaceAll handling.
/// </summary>
public static class ScriptEditorReplaceAllPolicy
{
    public static ScriptEditorReplaceAllResult Apply(
        string text,
        IEnumerable<Match> orderedMatches,
        string searchText,
        string replacementText,
        bool regexSearch,
        Func<Match, ScriptEditorReplaceChoice> confirm)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(orderedMatches);
        ArgumentNullException.ThrowIfNull(searchText);
        ArgumentNullException.ThrowIfNull(replacementText);
        ArgumentNullException.ThrowIfNull(confirm);

        var applied = new List<ScriptEditorReplacement>();
        if (string.Equals(searchText, replacementText, StringComparison.Ordinal))
            return new ScriptEditorReplaceAllResult(text, applied);

        var replaceAll = false;
        foreach (var match in orderedMatches)
        {
            if (!replaceAll)
            {
                switch (confirm(match))
                {
                    case ScriptEditorReplaceChoice.Replace:
                        break;
                    case ScriptEditorReplaceChoice.ReplaceAll:
                        replaceAll = true;
                        break;
                    case ScriptEditorReplaceChoice.Skip:
                        continue;
                    default:
                        return ApplyAccepted(text, applied);
                }
            }

            applied.Add(new ScriptEditorReplacement(
                match.Index,
                match.Length,
                regexSearch ? match.Result(replacementText) : replacementText));
        }

        return ApplyAccepted(text, applied);
    }

    private static ScriptEditorReplaceAllResult ApplyAccepted(
        string text,
        List<ScriptEditorReplacement> applied)
    {
        var result = text;
        foreach (var replacement in applied.OrderByDescending(item => item.Index))
            result = result.Remove(replacement.Index, replacement.Length)
                .Insert(replacement.Index, replacement.Text);
        return new ScriptEditorReplaceAllResult(result, applied.OrderBy(item => item.Index).ToArray());
    }
}
