namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Editor action selected by SynEdit's replace callback.</summary>
public enum ScriptReplaceAction
{
    Skip,
    Replace,
    ReplaceAll,
    Cancel
}

/// <summary>Delphi modal result values consumed by syndtScriptEditorReplaceText.</summary>
public enum ScriptReplaceModalResult
{
    Yes = 6,
    No = 7,
    YesToAll = 14
}

/// <summary>Editor and reusable confirmation-dialog operations required by the callback.</summary>
public interface IScriptEditorReplaceHost
{
    (int X, int Y) GetSearchPositionOnScreen(int column, int line);
    (int Left, int Top, int Right, int Bottom) GetEditorClientRectOnScreen();
    int LineHeight { get; }
    void EnsureConfirmReplaceDialog();
    void PrepareConfirmReplaceDialog(
        (int Left, int Top, int Right, int Bottom) editorRect,
        int x,
        int y1,
        int y2,
        string searchText);
    int ShowConfirmReplaceDialog();
}

/// <summary>
/// Ports fTxtEditor.syndtScriptEditorReplaceText: identical search/replacement strings
/// skip before touching UI; otherwise position and display the reusable prompt, then
/// map Delphi mrYes/mrYesToAll/mrNo and every other result to the SynEdit action.
/// </summary>
public static class ScriptEditorReplaceDecisionPolicy
{
    public static ScriptReplaceAction Decide(
        string searchText,
        string replacementText,
        int line,
        int column,
        IScriptEditorReplaceHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (string.Equals(searchText, replacementText, StringComparison.Ordinal))
            return ScriptReplaceAction.Skip;

        var point = host.GetSearchPositionOnScreen(column, line);
        var editorRect = host.GetEditorClientRectOnScreen();
        var lineHeight = host.LineHeight;
        host.EnsureConfirmReplaceDialog();
        host.PrepareConfirmReplaceDialog(editorRect, point.X, point.Y,
            unchecked(point.Y + lineHeight), searchText);

        return host.ShowConfirmReplaceDialog() switch
        {
            (int)ScriptReplaceModalResult.Yes => ScriptReplaceAction.Replace,
            (int)ScriptReplaceModalResult.YesToAll => ScriptReplaceAction.ReplaceAll,
            (int)ScriptReplaceModalResult.No => ScriptReplaceAction.Skip,
            _ => ScriptReplaceAction.Cancel
        };
    }
}
