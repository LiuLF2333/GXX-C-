namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Adapts the temporary-font ownership and restoration order from
/// TSearchTextHightlighterSynEditPlugin.AfterPaint.
/// </summary>
public static class SearchHighlightFontLifecyclePolicy
{
    /// <summary>
    /// Saves the canvas font, paints, restores the saved font only after a
    /// successful paint, and always releases the saved font. Delphi's source
    /// places Assign(OldFont) inside the try body, before its finally Free;
    /// therefore a paint exception skips restoration but still frees OldFont.
    /// </summary>
    public static void PaintWithTemporaryFont<TFont>(
        Func<TFont> saveFont,
        Action<TFont> restoreFont,
        Action<TFont> releaseFont,
        Action paint)
        where TFont : class
    {
        ArgumentNullException.ThrowIfNull(saveFont);
        ArgumentNullException.ThrowIfNull(restoreFont);
        ArgumentNullException.ThrowIfNull(releaseFont);
        ArgumentNullException.ThrowIfNull(paint);

        TFont savedFont = saveFont();
        try
        {
            paint();
            restoreFont(savedFont);
        }
        finally
        {
            releaseFont(savedFont);
        }
    }
}
