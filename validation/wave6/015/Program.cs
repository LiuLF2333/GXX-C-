using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var prompts = new List<string>();
var decisions = new Queue<ScriptEditorReplaceChoice>([
    ScriptEditorReplaceChoice.Skip,
    ScriptEditorReplaceChoice.ReplaceAll
]);
var regex = new Regex("a(\\d)", RegexOptions.CultureInvariant);
var result = ScriptEditorReplaceAllPolicy.Apply(
    "a1 a2 a3",
    regex.Matches("a1 a2 a3").Cast<Match>(),
    "a(\\d)",
    "b$1",
    regexSearch: true,
    confirm: match =>
    {
        prompts.Add(match.Value);
        return decisions.Dequeue();
    });
Check(result.Text == "a1 b2 b3", "Yes-to-All replaces current and all later matches, while preserving skipped matches");
Check(result.Applied.Select(item => item.Index).SequenceEqual(new[] { 3, 6 }), "replacement indexes stay tied to original text");
Check(prompts.SequenceEqual(new[] { "a1", "a2" }), "Yes-to-All suppresses further prompts");

prompts.Clear();
decisions = new Queue<ScriptEditorReplaceChoice>([
    ScriptEditorReplaceChoice.Replace,
    ScriptEditorReplaceChoice.Cancel
]);
result = ScriptEditorReplaceAllPolicy.Apply(
    "cat cat cat",
    Regex.Matches("cat cat cat", "cat").Cast<Match>(),
    "cat",
    "dog",
    regexSearch: false,
    confirm: match => { prompts.Add(match.Value); return decisions.Dequeue(); });
Check(result.Text == "dog cat cat", "cancel preserves already accepted edits and stops the remaining search");
Check(prompts.Count == 2, "cancel is asked at the next candidate and prevents more prompts");

result = ScriptEditorReplaceAllPolicy.Apply(
    "same same",
    Regex.Matches("same same", "same").Cast<Match>(),
    "same",
    "same",
    regexSearch: false,
    confirm: _ => throw new InvalidOperationException("equal replacement should be skipped"));
Check(result.Text == "same same" && result.Applied.Count == 0, "identical replacement skips prompts and edits");

Console.WriteLine("ScriptEditorReplaceAllPolicy checks passed.");
