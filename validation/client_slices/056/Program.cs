using System;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var plain = PlaySceneDropPolicy.EvaluateFrame(new DropFrameInput(
    Tick: 1000, FlashTime: 700, FlashStepTime: 995, GlobalFlashInterval: 500,
    HasShowItem: true, ShowSpecial: true, SpecialQuickFlashingEnabled: true,
    ShowFlash: false, FlashStep: 0, CanvasActiveAndInitialized: true, PlayerDead: true,
    IsFocusItem: true, HasAnyFocusItem: true, OldFocusIsThisItem: false,
    PluginEnabled: false, ItemConfiguredToShowName: true, ShowAllItems: false,
    CurrentFontAvailable: true, CachedNameImageIndexCount: 0));
Check(plain.FlashTime == 700 && !plain.ShowFlash, "special flash interval uses strict greater-than at 300ms");
Check(plain.TextureVariant == DropTextureVariant.Gray, "dead texture wins over focus texture");
Check(plain.FocusAction == DropFocusAction.SetOldFocusToCurrent, "focus item updates old-focus pointer");
Check(!plain.ShowName && plain.ClearNameImage && !plain.RebuildNameImage, "plugin-disabled item hides and clears cached name");

var specialFlash = PlaySceneDropPolicy.EvaluateFrame(new DropFrameInput(
    Tick: 1001, FlashTime: 700, FlashStepTime: 700, GlobalFlashInterval: 9000,
    HasShowItem: true, ShowSpecial: true, SpecialQuickFlashingEnabled: true,
    ShowFlash: false, FlashStep: 3, CanvasActiveAndInitialized: true, PlayerDead: false,
    IsFocusItem: true, HasAnyFocusItem: true, OldFocusIsThisItem: true,
    PluginEnabled: true, ItemConfiguredToShowName: true, ShowAllItems: false,
    CurrentFontAvailable: true, CachedNameImageIndexCount: 0));
Check(specialFlash.FlashTime == 1001 && specialFlash.FlashStepTime == 1001 && specialFlash.FlashStep == 0 && specialFlash.ShowFlash,
    "special item uses 300ms and resets animation when strictly expired");
Check(specialFlash.TextureVariant == DropTextureVariant.Bright && specialFlash.RebuildNameImage && !specialFlash.ClearNameImage,
    "live focused item selects bright texture and requests label cache");
Check(specialFlash.FocusAction == DropFocusAction.None, "already-current old focus is unchanged");

var globalFlash = PlaySceneDropPolicy.EvaluateFrame(new DropFrameInput(
    Tick: 1001, FlashTime: 1000, FlashStepTime: 981, GlobalFlashInterval: 500,
    HasShowItem: true, ShowSpecial: true, SpecialQuickFlashingEnabled: false,
    ShowFlash: true, FlashStep: 9, CanvasActiveAndInitialized: false, PlayerDead: false,
    IsFocusItem: false, HasAnyFocusItem: false, OldFocusIsThisItem: true,
    PluginEnabled: false, ItemConfiguredToShowName: true, ShowAllItems: true,
    CurrentFontAvailable: true, CachedNameImageIndexCount: 4));
Check(globalFlash.FlashTime == 1000 && globalFlash.FlashStepTime == 1001 && globalFlash.FlashStep == 10 && !globalFlash.ShowFlash,
    "non-special interval and inclusive 20ms step; tenth frame ends flashing");
Check(globalFlash.TextureVariant == DropTextureVariant.PreserveCurrent && globalFlash.FocusAction == DropFocusAction.ClearOldFocus,
    "inactive canvas preserves texture while clearing only matching old focus");
Check(globalFlash.ShowName && globalFlash.ClearNameImage, "show-all hotkey overrides plugin gate but inactive canvas clears images");

var regularFlash = PlaySceneDropPolicy.EvaluateFrame(new DropFrameInput(
    Tick: 1001, FlashTime: 500, FlashStepTime: 900, GlobalFlashInterval: 500,
    HasShowItem: true, ShowSpecial: true, SpecialQuickFlashingEnabled: false,
    ShowFlash: false, FlashStep: 7, CanvasActiveAndInitialized: true, PlayerDead: false,
    IsFocusItem: false, HasAnyFocusItem: false, OldFocusIsThisItem: false,
    PluginEnabled: false, ItemConfiguredToShowName: false, ShowAllItems: false,
    CurrentFontAvailable: false, CachedNameImageIndexCount: 1));
Check(regularFlash.FlashTime == 1001 && regularFlash.FlashStepTime == 1001 && regularFlash.FlashStep == 0 && regularFlash.ShowFlash,
    "disabled special quick-flash setting uses global 500ms interval");

var wrapFlash = PlaySceneDropPolicy.EvaluateFrame(new DropFrameInput(
    Tick: 10, FlashTime: uint.MaxValue - 5, FlashStepTime: uint.MaxValue - 5, GlobalFlashInterval: 10,
    HasShowItem: false, ShowSpecial: false, SpecialQuickFlashingEnabled: true,
    ShowFlash: false, FlashStep: 0, CanvasActiveAndInitialized: true, PlayerDead: false,
    IsFocusItem: false, HasAnyFocusItem: false, OldFocusIsThisItem: false,
    PluginEnabled: true, ItemConfiguredToShowName: true, ShowAllItems: false,
    CurrentFontAvailable: false, CachedNameImageIndexCount: 1));
Check(wrapFlash.FlashTime == 10 && wrapFlash.ShowFlash, "DWORD elapsed interval wraps");
Check(wrapFlash.ClearNameImage, "missing font invalidates old name image");

Check(PlaySceneDropPolicy.BuildNameImageRequest("药水", 1, true).Text == "药水", "single item label");
Check(PlaySceneDropPolicy.BuildNameImageRequest("药水", 3, true).Text == "药水 (3)", "legacy overlap label format");
Check(PlaySceneDropPolicy.BuildNameImageRequest("药水", 3, false).Text == "药水x3", "compact overlap label format");
Check(PlaySceneDropPolicy.GetLabelColorSource(true) == DropLabelColorSource.SpecialItemColor, "special file-item label color source");

var draws = PlaySceneDropPolicy.BuildTextOutPlan(
    showName: true, currentFontAvailable: true, imageIndexCount: 2,
    imageWidth: 31, imageHeight: 8, x: 100, y: 200, halfX: 320, halfY: 240,
    itemColor: 0x00112233, fileItemIsSpecial: true, specialColor: 0x00ABCDEF);
Check(draws.Count == 5, "four outline calls and foreground call");
Check(draws[0] == new DropTextOut(404, 424, 0) && draws[1] == new DropTextOut(406, 424, 0) &&
      draws[2] == new DropTextOut(405, 423, 0) && draws[3] == new DropTextOut(405, 425, 0),
    "outline call order and integer-divided placement");
Check(draws[4] == new DropTextOut(405, 424, 0x00ABCDEF), "special foreground color");
Check(PlaySceneDropPolicy.BuildTextOutPlan(true, true, 0, 31, 8, 0, 0, 0, 0, 0, false, 0).Count == 0,
    "empty cached glyph array produces no TextOut calls");

Console.WriteLine("PlayScene drop policy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}
