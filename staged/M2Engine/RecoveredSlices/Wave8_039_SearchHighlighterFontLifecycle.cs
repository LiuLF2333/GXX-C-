namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Models the original SynEdit plug-in's font snapshot lifecycle.</summary>
public static class Wave8_039_SearchHighlighterFontLifecycle
{
    /// <summary>
    /// Runs the painting body, assigns the saved font only after painting succeeds,
    /// and always releases the snapshot once the Delphi try/finally has begun.
    /// </summary>
    public static void PaintThenRestoreOnSuccess(Action paint, Action restoreFont, Action releaseSnapshot)
    {
        ArgumentNullException.ThrowIfNull(paint);
        ArgumentNullException.ThrowIfNull(restoreFont);
        ArgumentNullException.ThrowIfNull(releaseSnapshot);

        try
        {
            paint();
            restoreFont();
        }
        finally
        {
            releaseSnapshot();
        }
    }
}
