namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Keeps the cleanup order of TSearchTextHightlighterSynEditPlugin.AfterPaint:
/// restore the canvas font after successful painting, then always free the saved font.
/// If painting or font restoration throws, the saved font is still freed and the
/// exception propagates; a painting exception does not trigger font restoration.
/// </summary>
public static class SearchHighlightFontLifetimePolicy
{
    public static void PaintAndRelease(
        Action paint,
        Action restoreFont,
        Action releaseSavedFont)
    {
        ArgumentNullException.ThrowIfNull(paint);
        ArgumentNullException.ThrowIfNull(restoreFont);
        ArgumentNullException.ThrowIfNull(releaseSavedFont);

        try
        {
            paint();
            restoreFont();
        }
        finally
        {
            releaseSavedFont();
        }
    }
}
