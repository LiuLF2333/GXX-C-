using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost { ModalResult = 6 };
var result = ScriptEditorReplaceDecisionPolicy.Decide("old", "new", line: 9, column: 4, host);
Check(result == ScriptReplaceAction.Replace, "mrYes maps to raReplace");
Check(host.Events.SequenceEqual(new[]
{
    "position:4:9", "rect", "line-height", "ensure", "prepare:10:20:500:324:old", "show"
}), $"screen lookup order: [{string.Join(",", host.Events)}]");

host = new TestHost { ModalResult = 14 };
Check(ScriptEditorReplaceDecisionPolicy.Decide("a", "b", 1, 2, host) == ScriptReplaceAction.ReplaceAll,
    "mrYesToAll maps to raReplaceAll");

host = new TestHost { ModalResult = 7 };
Check(ScriptEditorReplaceDecisionPolicy.Decide("a", "b", 1, 2, host) == ScriptReplaceAction.Skip,
    "mrNo maps to raSkip");

host = new TestHost { ModalResult = 2 };
Check(ScriptEditorReplaceDecisionPolicy.Decide("a", "b", 1, 2, host) == ScriptReplaceAction.Cancel,
    "mrCancel maps to raCancel");

host = new TestHost();
Check(ScriptEditorReplaceDecisionPolicy.Decide("same", "same", 10, 20, host) == ScriptReplaceAction.Skip,
    "identical search and replacement skips confirmation");
Check(host.Events.Count == 0, "identical strings cause no coordinate or dialog side effects");

var failing = new TestHost { ThrowAt = "prepare" };
try
{
    ScriptEditorReplaceDecisionPolicy.Decide("a", "b", 1, 2, failing);
    throw new InvalidOperationException("expected host failure");
}
catch (ApplicationException ex) when (ex.Message == "prepare") { }
Check(failing.Events.SequenceEqual(new[] { "position:2:1", "rect", "line-height", "ensure" }),
    "host exceptions propagate and prevent later modal display");

Console.WriteLine("ScriptEditorReplaceDecisionPolicy checks passed.");

sealed class TestHost : IScriptEditorReplaceHost
{
    public List<string> Events { get; } = [];
    public int ModalResult { get; init; }
    public string? ThrowAt { get; init; }

    public (int X, int Y) GetSearchPositionOnScreen(int column, int line)
    {
        Events.Add($"position:{column}:{line}");
        return (100, 300);
    }

    public (int Left, int Top, int Right, int Bottom) GetEditorClientRectOnScreen()
    {
        Events.Add("rect");
        return (10, 20, 500, 600);
    }

    public int LineHeight
    {
        get { Events.Add("line-height"); return 24; }
    }

    public void EnsureConfirmReplaceDialog() => Events.Add("ensure");

    public void PrepareConfirmReplaceDialog(
        (int Left, int Top, int Right, int Bottom) editorRect,
        int x,
        int y1,
        int y2,
        string searchText)
    {
        if (ThrowAt == "prepare") throw new ApplicationException("prepare");
        Events.Add($"prepare:{editorRect.Left}:{editorRect.Top}:{editorRect.Right}:{y2}:{searchText}");
    }

    public int ShowConfirmReplaceDialog()
    {
        Events.Add("show");
        return ModalResult;
    }
}
