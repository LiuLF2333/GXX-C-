namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Inputs observed by the PlayScene branch of TfrmMain.TimerEvent.</summary>
public readonly record struct TileMapFrameState(
    bool ApplicationExiting,
    bool CanvasAvailable,
    bool IsPlayScene,
    bool CanvasActive,
    bool CanvasInitialized,
    bool IsMinimized,
    bool HasLocalPlayer,
    bool RenderTargetEnabled,
    bool SceneTileMapDirty,
    bool GlobalTileMapDirty,
    bool AutoUpdateEnabled,
    bool HasUpdateEngine,
    bool UpdateEngineNeedsDraw,
    bool MapLoaded,
    bool DepthStencilEnabled);

/// <summary>
/// The decision and one-shot flag effects of the Delphi timer gate. Flag consumption occurs
/// only after the app, scene, and active canvas checks pass. A map-load check belongs to the
/// RenderTileMap callback and therefore does not suppress scheduling of its render target.
/// </summary>
public readonly record struct TileMapFrameDecision(
    bool TimerBranchEntered,
    bool ClearGlobalDirtyFlag,
    bool ClearUpdateEngineNeedDraw,
    bool ShouldInvokeRenderTarget,
    bool ShouldClearRenderTargetToBlack,
    bool MapCallbackWillIterateTiles);

/// <summary>
/// Recovered tile-map scheduling rules from PlayScn.pas and the adjacent TimerEvent gate in
/// ClMain.pas. Drawing, texture lookup, and render-target ownership remain with the client host.
/// </summary>
public static class PlaySceneRenderPolicy
{
    /// <summary>
    /// TPlayScene.CanDrawTileMap currently initializes Result to False and never changes it.
    /// This method is not the scene dirty field: TimerEvent reads m_boCanDrawTileMap directly.
    /// </summary>
    public static bool CanDrawTileMap() => false;

    public static TileMapFrameDecision Evaluate(in TileMapFrameState state)
    {
        bool entered = !state.ApplicationExiting &&
                       state.CanvasAvailable &&
                       state.IsPlayScene &&
                       state.CanvasActive &&
                       state.CanvasInitialized &&
                       !state.IsMinimized;

        // ClMain.TimerEvent consumes both invalidation flags only inside this branch.
        bool clearGlobal = entered;
        bool clearEngine = entered && state.HasUpdateEngine;

        bool pendingRedraw = state.GlobalTileMapDirty ||
                             (state.HasUpdateEngine && state.AutoUpdateEnabled && state.UpdateEngineNeedsDraw);
        bool invoke = entered && state.HasLocalPlayer && state.RenderTargetEnabled &&
                      (state.SceneTileMapDirty || pendingRedraw);

        // RenderTileMap first clears a depth/stencil tile target to black, then exits if the
        // map is not loaded. Thus unloaded maps still invoke and may clear the target.
        return new TileMapFrameDecision(
            TimerBranchEntered: entered,
            ClearGlobalDirtyFlag: clearGlobal,
            ClearUpdateEngineNeedDraw: clearEngine,
            ShouldInvokeRenderTarget: invoke,
            ShouldClearRenderTargetToBlack: invoke && state.DepthStencilEnabled,
            MapCallbackWillIterateTiles: invoke && state.MapLoaded);
    }

    /// <summary>
    /// The direct image branch in RenderTileMap marks the shared redraw flag when an image
    /// exists, auto-update is enabled, that image needs updating, and its area is at most 4 px.
    /// The product intentionally uses unchecked Int32 arithmetic like Delphi Integer.
    /// </summary>
    public static bool ShouldInvalidateForTinyResolvedTile(
        bool autoUpdateEnabled,
        bool tileNeedsUpdate,
        bool textureResolved,
        int width,
        int height)
    {
        if (!autoUpdateEnabled || !tileNeedsUpdate || !textureResolved)
            return false;
        return unchecked(width * height) <= 4;
    }

    /// <summary>
    /// DrawTileMap's cached-size fast path marks redraw when cached dimensions are known and
    /// are at most 4 px, before resolving the texture object. This is separate from the direct
    /// image branch, which requires a non-null texture.
    /// </summary>
    public static bool ShouldInvalidateForTinyCachedTile(
        bool autoUpdateEnabled,
        bool tileNeedsUpdate,
        bool cachedSizeAvailable,
        int width,
        int height)
    {
        if (!autoUpdateEnabled || !tileNeedsUpdate || !cachedSizeAvailable)
            return false;
        return unchecked(width * height) <= 4;
    }
}
