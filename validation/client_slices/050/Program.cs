using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static TileMapFrameState State(
    bool appExit = false, bool canvasAvailable = true, bool playScene = true,
    bool canvasActive = true, bool initialized = true,
    bool minimized = false, bool player = true, bool renderTarget = true, bool sceneDirty = false,
    bool globalDirty = false, bool autoUpdate = false, bool updateEngine = false,
    bool engineDirty = false, bool mapLoaded = true, bool depthStencil = false) =>
    new(appExit, canvasAvailable, playScene, canvasActive, initialized, minimized, player, renderTarget, sceneDirty,
        globalDirty, autoUpdate, updateEngine, engineDirty, mapLoaded, depthStencil);

if (PlaySceneRenderPolicy.CanDrawTileMap())
    throw new Exception("The source CanDrawTileMap implementation always returns False.");

// Every gate must pass; scene dirtiness independently requests render-target refresh.
var dirtyScene = PlaySceneRenderPolicy.Evaluate(State(sceneDirty: true));
if (!dirtyScene.ShouldInvokeRenderTarget || !dirtyScene.ClearGlobalDirtyFlag)
    throw new Exception("Scene dirty field should schedule and consume the frame flags.");

// Global dirty is independent of auto-update and update-engine presence.
var global = PlaySceneRenderPolicy.Evaluate(State(globalDirty: true));
if (!global.ShouldInvokeRenderTarget || !global.ClearGlobalDirtyFlag || global.ClearUpdateEngineNeedDraw)
    throw new Exception("Global redraw flag handling mismatch.");

// Engine request requires both auto-update and a live engine. Its request is cleared even
// when auto-update is off, matching the timer's unconditional NeedDrawTileMap := False.
var autoRequest = PlaySceneRenderPolicy.Evaluate(State(autoUpdate: true, updateEngine: true, engineDirty: true));
if (!autoRequest.ShouldInvokeRenderTarget || !autoRequest.ClearUpdateEngineNeedDraw)
    throw new Exception("Auto-update engine request did not trigger rendering.");
var consumedButSuppressed = PlaySceneRenderPolicy.Evaluate(State(autoUpdate: false, updateEngine: true, engineDirty: true));
if (consumedButSuppressed.ShouldInvokeRenderTarget || !consumedButSuppressed.ClearUpdateEngineNeedDraw)
    throw new Exception("Engine flag must be consumed but not trigger while auto-update is disabled.");
var noEngine = PlaySceneRenderPolicy.Evaluate(State(autoUpdate: true, updateEngine: false, engineDirty: true));
if (noEngine.ShouldInvokeRenderTarget || noEngine.ClearUpdateEngineNeedDraw)
    throw new Exception("Absent update engine must contribute no request and no engine clear.");

// Application/canvas/window/scene gate failures leave the one-shot flags untouched.
foreach (var blocked in new[]
{
    State(appExit: true, globalDirty: true, updateEngine: true, engineDirty: true),
    State(canvasAvailable: false, globalDirty: true, updateEngine: true, engineDirty: true),
    State(playScene: false, globalDirty: true, updateEngine: true, engineDirty: true),
    State(canvasActive: false, globalDirty: true, updateEngine: true, engineDirty: true),
    State(initialized: false, globalDirty: true, updateEngine: true, engineDirty: true),
    State(minimized: true, globalDirty: true, updateEngine: true, engineDirty: true)
})
{
    var blockedDecision = PlaySceneRenderPolicy.Evaluate(blocked);
    if (blockedDecision.TimerBranchEntered || blockedDecision.ClearGlobalDirtyFlag ||
        blockedDecision.ClearUpdateEngineNeedDraw || blockedDecision.ShouldInvokeRenderTarget)
        throw new Exception("Blocked timer branch consumed flags or rendered.");
}

// No player or no render-target mode prevents tile-map rendering, even when dirty.
if (PlaySceneRenderPolicy.Evaluate(State(player: false, globalDirty: true)).ShouldInvokeRenderTarget)
    throw new Exception("Self-null gate failed.");
if (PlaySceneRenderPolicy.Evaluate(State(renderTarget: false, globalDirty: true)).ShouldInvokeRenderTarget)
    throw new Exception("Render-target mode gate failed.");

// Map load is deliberately after the render callback gate. An unloaded map still invokes
// and clears the target when depth/stencil is enabled, but performs no tile iteration.
var unloaded = PlaySceneRenderPolicy.Evaluate(State(globalDirty: true, mapLoaded: false, depthStencil: true));
if (!unloaded.ShouldInvokeRenderTarget || !unloaded.ShouldClearRenderTargetToBlack || unloaded.MapCallbackWillIterateTiles)
    throw new Exception("Unloaded-map callback behavior mismatch.");
var loaded = PlaySceneRenderPolicy.Evaluate(State(globalDirty: true, mapLoaded: true, depthStencil: true));
if (!loaded.ShouldInvokeRenderTarget || !loaded.ShouldClearRenderTargetToBlack || !loaded.MapCallbackWillIterateTiles)
    throw new Exception("Loaded-map callback behavior mismatch.");
if (PlaySceneRenderPolicy.Evaluate(State(sceneDirty: true, renderTarget: false, depthStencil: true)).ShouldClearRenderTargetToBlack)
    throw new Exception("Black clear is allowed only when the callback runs.");

// Tile invalidation uses a strict >4 draw threshold, so exactly 4 px requests another draw.
if (!PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(true, true, true, 2, 2) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(true, true, true, 3, 2) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(false, true, true, 1, 1) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(true, false, true, 1, 1) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(true, true, false, 1, 1))
    throw new Exception("Resolved-tile invalidation edge mismatch.");
if (!PlaySceneRenderPolicy.ShouldInvalidateForTinyCachedTile(true, true, true, 4, 1) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyCachedTile(true, true, false, 1, 1) ||
    PlaySceneRenderPolicy.ShouldInvalidateForTinyCachedTile(true, true, true, 5, 1))
    throw new Exception("Cached-size invalidation edge mismatch.");

// Delphi Integer multiplication is unchecked; preserve overflow wrap behavior.
if (!PlaySceneRenderPolicy.ShouldInvalidateForTinyResolvedTile(true, true, true, 1 << 30, 4))
    throw new Exception("Int32 tile-area overflow behavior changed.");

Console.WriteLine("PlayScene render policy checks passed.");
