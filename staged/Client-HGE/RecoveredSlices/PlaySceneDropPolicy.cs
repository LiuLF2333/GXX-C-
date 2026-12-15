namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Texture array selected by ClearDropItem when the game canvas is ready.</summary>
public enum DropTextureVariant
{
    PreserveCurrent,
    Gray,
    Bright,
    Normal
}

/// <summary>How ClearDropItem updates the old-focus global while visiting one draw-list item.</summary>
public enum DropFocusAction
{
    None,
    SetOldFocusToCurrent,
    ClearOldFocus
}

/// <summary>Inputs corresponding to the Delphi globals and TDropItem fields read by ClearDropItem.</summary>
public readonly record struct DropFrameInput(
    uint Tick,
    uint FlashTime,
    uint FlashStepTime,
    uint GlobalFlashInterval,
    bool HasShowItem,
    bool ShowSpecial,
    bool SpecialQuickFlashingEnabled,
    bool ShowFlash,
    int FlashStep,
    bool CanvasActiveAndInitialized,
    bool PlayerDead,
    bool IsFocusItem,
    bool HasAnyFocusItem,
    bool OldFocusIsThisItem,
    bool PluginEnabled,
    bool ItemConfiguredToShowName,
    bool ShowAllItems,
    bool CurrentFontAvailable,
    int CachedNameImageIndexCount);

/// <summary>Effects ClearDropItem applies to its current TDropItem after the draw-list refresh.</summary>
public readonly record struct DropFrameDecision(
    uint FlashTime,
    uint FlashStepTime,
    bool ShowFlash,
    int FlashStep,
    DropTextureVariant TextureVariant,
    DropFocusAction FocusAction,
    bool ShowName,
    bool RebuildNameImage,
    bool ClearNameImage);

/// <summary>Resolved cached label image request from the overlap-name branches.</summary>
public readonly record struct DropNameImageRequest(string Text);

public enum DropLabelColorSource
{
    ItemColor,
    SpecialItemColor
}

/// <summary>One exact TextOut call in ShowItemName.</summary>
public readonly record struct DropTextOut(int X, int Y, uint Color);

/// <summary>
/// Rendering-independent port of the drop-item decisions in PlayScn.pas ClearDropItem and
/// ShowItemName. Timing, UI/cache and file-item facts enter as values so the host can preserve
/// the existing manager lock, font cache, global item database and renderer ownership.
/// </summary>
public static class PlaySceneDropPolicy
{
    private const uint SpecialFlashInterval = 300;
    private const uint FlashStepInterval = 20;
    private const int FlashStepCount = 10;

    /// <summary>
    /// Reproduces one draw-list item's ordered ClearDropItem state updates. Delphi DWORD
    /// subtraction wraps at 32 bits; the flash expiry comparison is strict, while the step
    /// comparison is inclusive.
    /// </summary>
    public static DropFrameDecision EvaluateFrame(DropFrameInput input)
    {
        uint flashTime = input.FlashTime;
        uint flashStepTime = input.FlashStepTime;
        bool showFlash = input.ShowFlash;
        int flashStep = input.FlashStep;

        uint interval = input.HasShowItem && input.SpecialQuickFlashingEnabled && input.ShowSpecial
            ? SpecialFlashInterval
            : input.GlobalFlashInterval;

        if (unchecked(input.Tick - flashTime) > interval)
        {
            flashTime = input.Tick;
            showFlash = true;
            flashStepTime = input.Tick;
            flashStep = 0;
        }

        if (showFlash)
        {
            if (unchecked(input.Tick - flashStepTime) >= FlashStepInterval)
            {
                flashStepTime = input.Tick;
                flashStep = unchecked(flashStep + 1);
            }

            if (flashStep >= FlashStepCount)
                showFlash = false;
        }

        DropTextureVariant texture = !input.CanvasActiveAndInitialized
            ? DropTextureVariant.PreserveCurrent
            : input.PlayerDead
                ? DropTextureVariant.Gray
                : input.IsFocusItem
                    ? DropTextureVariant.Bright
                    : DropTextureVariant.Normal;

        DropFocusAction focus = input.IsFocusItem && !input.OldFocusIsThisItem
            ? DropFocusAction.SetOldFocusToCurrent
            : !input.HasAnyFocusItem && input.OldFocusIsThisItem
                ? DropFocusAction.ClearOldFocus
                : DropFocusAction.None;

        bool showName = (input.PluginEnabled && input.ItemConfiguredToShowName) || input.ShowAllItems;
        bool clearNameImage = !input.CanvasActiveAndInitialized || !showName || !input.CurrentFontAvailable;
        bool rebuildNameImage = !clearNameImage && input.CachedNameImageIndexCount <= 0;

        return new DropFrameDecision(
            flashTime,
            flashStepTime,
            showFlash,
            flashStep,
            texture,
            focus,
            showName,
            rebuildNameImage,
            clearNameImage);
    }

    /// <summary>Creates the exact text requested from CurrentFont.GetImageInfo in ClearDropItem/ShowItemName.</summary>
    public static DropNameImageRequest BuildNameImageRequest(string itemName, int overlapCount, bool oldOverlapStyle)
    {
        ArgumentNullException.ThrowIfNull(itemName);
        string text = overlapCount > 1
            ? oldOverlapStyle
                ? itemName + " (" + overlapCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")"
                : itemName + "x" + overlapCount.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : itemName;
        return new DropNameImageRequest(text);
    }

    /// <summary>
    /// Returns the five source TextOut calls only when a cached image can be drawn. Delphi's
    /// division and integer coordinate arithmetic are preserved for the normal nonnegative UI sizes.
    /// </summary>
    public static IReadOnlyList<DropTextOut> BuildTextOutPlan(
        bool showName,
        bool currentFontAvailable,
        int imageIndexCount,
        int imageWidth,
        int imageHeight,
        int x,
        int y,
        int halfX,
        int halfY,
        uint itemColor,
        bool fileItemIsSpecial,
        uint specialColor)
    {
        if (!showName || !currentFontAvailable || imageIndexCount <= 0 || imageWidth <= 0 || imageHeight <= 0)
            return Array.Empty<DropTextOut>();

        int drawX = unchecked(x + halfX - imageWidth / 2);
        int drawY = unchecked(y + halfY - imageHeight * 2);
        var result = new DropTextOut[5];
        result[0] = new DropTextOut(unchecked(drawX - 1), drawY, 0x00000000);
        result[1] = new DropTextOut(unchecked(drawX + 1), drawY, 0x00000000);
        result[2] = new DropTextOut(drawX, unchecked(drawY - 1), 0x00000000);
        result[3] = new DropTextOut(drawX, unchecked(drawY + 1), 0x00000000);
        result[4] = new DropTextOut(drawX, drawY, fileItemIsSpecial ? specialColor : itemColor);
        return result;
    }

    public static DropLabelColorSource GetLabelColorSource(bool fileItemIsSpecial) =>
        fileItemIsSpecial ? DropLabelColorSource.SpecialItemColor : DropLabelColorSource.ItemColor;
}
