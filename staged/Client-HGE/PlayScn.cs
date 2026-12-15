// First-pass managed port of the stable coordinate, actor-picking, and ground-item
// hit-testing paths from Client-HGE/PlayScn.pas. Rendering, map ownership, actor
// lifetimes, and the drop-item lock remain application services (see interfaces below).
// The original Delphi unit remains the reference for scene rendering and gameplay dispatch.

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Map position of the local player, including render-only pixel shifts.</summary>
public readonly record struct ScenePlayerPosition(
    int MapX,
    int MapY,
    int ShiftX,
    int ShiftY);

/// <summary>Hit-testable actor facts read by the original TPlayScene selection loops.</summary>
public interface IPlaySceneActor
{
    int MapX { get; }
    int MapY { get; }
    int CurrentY { get; }
    int PixelX { get; }
    int PixelY { get; }
    int ShiftX { get; }
    int ShiftY { get; }
    int CharacterWidth { get; }
    int CharacterHeight { get; }
    int Race { get; }
    bool IsDead { get; }
    bool IsGhost { get; }
    bool IsSelf { get; }
    bool HoldsPlace { get; }
    bool IsVisible { get; }
    bool IsGamePet { get; }
    bool IsMounted { get; }
    bool HasHorseSurface { get; }
    bool HasBodySurface { get; }

    /// <summary>Equivalent to Delphi TActor.CheckSelect(localX, localY).</summary>
    bool CheckSelect(int localX, int localY);
}

/// <summary>
/// Provides actor access in the same order as TPlayScene.m_ActorList. The callback must
/// run synchronously while the actor-list lock is held (or the actor list is otherwise
/// protected in single-threaded builds); the live actor references must not escape the
/// callback except as the selected result. The lock must be reentrant, like Delphi's
/// critical section, because actor hit-testing can call back into actor code.
/// </summary>
public interface IPlaySceneActorSource
{
    ScenePlayerPosition? Self { get; }
    TResult WithActorListLocked<TResult>(Func<IReadOnlyList<IPlaySceneActor>, TResult> selection);
    bool HidePetEntities { get; }
    int MapClientLeft { get; }
    int MapClientTop { get; }
}

/// <summary>Screen geometry values that are Delphi globals in the original client.</summary>
public readonly record struct PlaySceneGeometry(
    int UnitX,
    int UnitY,
    int ScreenCenterX,
    int ScreenCenterY,
    int DefaultOffsetX,
    int DefaultOffsetY)
{
    public PlaySceneGeometry Validate()
    {
        if (UnitX <= 0) throw new ArgumentOutOfRangeException(nameof(UnitX));
        if (UnitY <= 0) throw new ArgumentOutOfRangeException(nameof(UnitY));
        return this;
    }
}

/// <summary>A visible ground item as exposed by the managed drop-manager adapter.</summary>
public interface IPlaySceneDropItem
{
    int X { get; }
    int Y { get; }
    int Looks { get; }
    string Name { get; }
    bool Visible { get; }
    int TextureWidth { get; }
    int TextureHeight { get; }
}

/// <summary>
/// Drop-manager and texture-alpha boundary. Each method returns a snapshot copied while
/// holding the Delphi drop-manager lock; renderer lookups must be safe from scene threads.
/// </summary>
public interface IPlaySceneDropRuntime
{
    IReadOnlyList<IPlaySceneDropItem> GetDropsAtSnapshot(int mapX, int mapY);
    IReadOnlyList<IPlaySceneDropItem> GetVisibleDropsSnapshot();
    bool TryGetTextureSize(int looks, out int width, out int height);
    bool IsTexturePixelOpaque(int looks, int x, int y);
}

/// <summary>
/// A behavior-preserving slice of TPlayScene. It ports map/screen conversion and the
/// actor/ground-item selection rules used by mouse targeting. Drawing, animation, map
/// movement policy, networking, actor creation, and combat remain outside this slice.
/// </summary>
public sealed class PlayScene
{
    private readonly IPlaySceneActorSource _actors;
    private readonly IPlaySceneDropRuntime _drops;
    private readonly PlaySceneGeometry _geometry;

    public PlayScene(IPlaySceneActorSource actors, IPlaySceneDropRuntime drops, PlaySceneGeometry geometry)
    {
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _drops = drops ?? throw new ArgumentNullException(nameof(drops));
        _geometry = geometry.Validate();
    }

    /// <summary>
    /// Converts map coordinates to screen coordinates using the player's tile origin and
    /// render shift. As in Delphi, no-player calls leave caller-provided values unchanged.
    /// </summary>
    public void ScreenXYfromMCXY(int mapX, int mapY, ref int screenX, ref int screenY)
    {
        var self = _actors.Self;
        if (self is null) return;

        screenX = _geometry.ScreenCenterX + (mapX - self.Value.MapX) * _geometry.UnitX - self.Value.ShiftX;
        screenY = _geometry.ScreenCenterY + (mapY - self.Value.MapY) * _geometry.UnitY - self.Value.ShiftY;
    }

    /// <summary>
    /// Converts a mouse point to a map tile. This intentionally retains Delphi's two-stage
    /// rounding: the shifted absolute distance determines the quotient, while the remainder
    /// threshold is computed from the unshifted center distance.
    /// </summary>
    public bool TryCXYfromMouseXY(int mouseX, int mouseY, out int mapX, out int mapY)
    {
        mapX = 0;
        mapY = 0;
        var self = _actors.Self;
        if (self is null) return false;

        int width = Math.Abs(mouseX - _geometry.ScreenCenterX + self.Value.ShiftX) / _geometry.UnitX;
        int height = Math.Abs(mouseY - _geometry.ScreenCenterY + self.Value.ShiftY) / _geometry.UnitY;
        if (Math.Abs(_geometry.ScreenCenterX - mouseX) % _geometry.UnitX > _geometry.UnitX / 2)
            width++;
        if (Math.Abs(_geometry.ScreenCenterY - mouseY) % _geometry.UnitY > _geometry.UnitY / 2)
            height++;

        mapX = mouseX < _geometry.ScreenCenterX ? self.Value.MapX - width : self.Value.MapX + width;
        mapY = mouseY < _geometry.ScreenCenterY ? self.Value.MapY - height : self.Value.MapY + height;
        return true;
    }

    /// <summary>Legacy-style overload: unchanged values when the local player is absent.</summary>
    public void CXYfromMouseXY(int mouseX, int mouseY, ref int mapX, ref int mapY)
    {
        if (TryCXYfromMouseXY(mouseX, mouseY, out int x, out int y))
        {
            mapX = x;
            mapY = y;
        }
    }

    /// <summary>
    /// Finds the actor under the cursor. The legacy scan is ordered from lower screen rows
    /// to upper rows and from the end of the actor list backward; wantSelect is zero-based.
    /// </summary>
    public IPlaySceneActor? GetCharacter(int screenX, int screenY, int wantSelect, out int nowSelect, bool liveOnly)
    {
        nowSelect = -1;
        if (!TryCXYfromMouseXY(screenX, screenY, out _, out int tileY)) return null;
        var self = _actors.Self;
        if (self is null) return null;

        int selectedCount = -1;
        IPlaySceneActor? result = null;
        for (int row = tileY + 8; row >= tileY - 1; row--)
        {
            bool selectionComplete = _actors.WithActorListLocked(snapshot =>
            {
                for (int i = snapshot.Count - 1; i >= 0; i--)
                {
                    var actor = snapshot[i];
                    if (actor.IsSelf || !IsSelectable(actor, liveOnly)) continue;
                    if (actor.CurrentY != row) continue;

                    int drawX = (actor.MapX - _actors.MapClientLeft) * _geometry.UnitX +
                                _geometry.DefaultOffsetX + actor.PixelX + actor.ShiftX;
                    int drawY = (actor.MapY - _actors.MapClientTop - 1) * _geometry.UnitY +
                                _geometry.DefaultOffsetY + actor.PixelY + actor.ShiftY;
                    if (!actor.CheckSelect(screenX - drawX, screenY - drawY)) continue;

                    result = actor;
                    selectedCount++;
                    if (selectedCount >= wantSelect) return true;
                }
                return false;
            });
            if (selectionComplete) break;
        }
        nowSelect = selectedCount;
        return result;
    }

    /// <summary>
    /// Selects using the normal pixel mask first, then applies the original rectangular
    /// fallback for actors whose incomplete resource update makes their mask unreliable.
    /// The inclusive bounds and small-resource minimum sizes mirror PlayScn.pas.
    /// </summary>
    public IPlaySceneActor? GetAttackFocusCharacter(
        int screenX, int screenY, int wantSelect, out int nowSelect, bool liveOnly)
    {
        var result = GetCharacter(screenX, screenY, wantSelect, out nowSelect, liveOnly);
        if (result is not null) return result;
        if (!TryCXYfromMouseXY(screenX, screenY, out _, out int tileY)) return null;
        nowSelect = -1;

        var self = _actors.Self;
        if (self is null) return null;
        int selectedCount = -1;
        bool fallBackMatched = false;
        IPlaySceneActor? fallbackResult = null;
        for (int row = tileY + 8; row >= tileY - 1 && !fallBackMatched; row--)
        {
            fallBackMatched = _actors.WithActorListLocked(snapshot =>
            {
                for (int i = snapshot.Count - 1; i >= 0; i--)
                {
                    var actor = snapshot[i];
                    if (actor.IsSelf || !IsSelectable(actor, liveOnly) || actor.CurrentY != row)
                        continue;

                    int pixelX = actor.PixelX;
                    int pixelY = actor.PixelY;
                    if (actor.IsMounted)
                    {
                        // Original uses horse offsets when mounted; absent sprite data falls
                        // back to tile origin for broken/incomplete resource bundles.
                        if (!actor.HasHorseSurface) { pixelX = 0; pixelY = 0; }
                    }
                    else if (!actor.HasBodySurface)
                    {
                        pixelX = 0;
                        pixelY = 0;
                    }

                    int drawX = (actor.MapX - _actors.MapClientLeft) * _geometry.UnitX +
                                _geometry.DefaultOffsetX + pixelX + actor.ShiftX;
                    int drawY = (actor.MapY - _actors.MapClientTop - 1) * _geometry.UnitY +
                                _geometry.DefaultOffsetY + pixelY + actor.ShiftY;
                    int width = actor.CharacterWidth;
                    int height = actor.CharacterHeight;
                    int centerX = width > 40 ? (width - 40) / 2 : 0;
                    if (width < 10 && !(actor.Race == 56 && (actor.IsDead || actor.IsGhost)))
                    {
                        width = 60;
                        centerX = (width - 40) / 2;
                    }
                    int centerY = height > 70 ? (height - 70) / 2 : 0;
                    if (height < 10 && !(actor.Race == 56 && (actor.IsDead || actor.IsGhost)))
                    {
                        height = 80;
                        centerY = (height - 70) / 2;
                    }

                    if (screenX - drawX < centerX || screenX - drawX > width - centerX ||
                        screenY - drawY < centerY || screenY - drawY > height - centerY)
                        continue;

                    fallbackResult = actor;
                    selectedCount++;
                    if (selectedCount >= wantSelect)
                        return true;
                }
                return false;
            });
        }
        nowSelect = selectedCount;
        return fallbackResult;
    }

    /// <summary>
    /// Gets the first visible ground item whose sprite alpha contains the click (or whose
    /// click falls in the legacy forgiving 20x20 neighborhood). Matching names retain the
    /// source's trailing backslash convention.
    /// </summary>
    public IPlaySceneDropItem? GetDropItems(int screenX, int screenY, out string itemNames)
    {
        itemNames = string.Empty;
        if (!TryCXYfromMouseXY(screenX, screenY, out int mapX, out int mapY)) return null;
        int tileScreenX = 0, tileScreenY = 0;
        ScreenXYfromMCXY(mapX, mapY, ref tileScreenX, ref tileScreenY);

        IPlaySceneDropItem? result = null;
        foreach (var item in _drops.GetDropsAtSnapshot(mapX, mapY))
        {
            if (!_drops.TryGetTextureSize(item.Looks, out int width, out int height)) continue;
            int alphaX = screenX - tileScreenX + width / 2 - 3;
            int alphaY = screenY - tileScreenY + height / 2;
            int clippedWidth = Math.Min(width, 16);
            int clippedHeight = Math.Min(height, 16);
            int forgivingX = screenX - tileScreenX + clippedWidth / 2 - 3;
            int forgivingY = screenY - tileScreenY + clippedHeight / 2;

            bool nearCenter = forgivingX is >= -10 and <= 10 && forgivingY is >= -10 and <= 10;
            if (!nearCenter && !_drops.IsTexturePixelOpaque(item.Looks, alphaX, alphaY)) continue;
            result ??= item;
            itemNames += item.Name + "\\";
        }
        return result;
    }

    /// <summary>
    /// Hit-tests all visible drops using their individual screen rectangles and the same
    /// five-pixel alpha tolerance as the Delphi hint tooltip path. Names are returned in
    /// draw-manager enumeration order.
    /// </summary>
    public IReadOnlyList<IPlaySceneDropItem> GetDropItemsForHint(int screenX, int screenY)
    {
        var hits = new List<IPlaySceneDropItem>();
        if (_actors.Self is null) return hits;
        foreach (var item in _drops.GetVisibleDropsSnapshot())
        {
            int itemX = 0, itemY = 0;
            ScreenXYfromMCXY(item.X, item.Y, ref itemX, ref itemY);
            int width = item.TextureWidth;
            int height = item.TextureHeight;
            if (screenX < itemX - width / 2 || screenY < itemY - height / 2 ||
                screenX > itemX + width / 2 || screenY > itemY + height / 2)
                continue;
            if (!_drops.TryGetTextureSize(item.Looks, out _, out _)) continue;

            int alphaX = screenX - (itemX - width / 2);
            int alphaY = screenY - (itemY - height / 2);
            if (_drops.IsTexturePixelOpaque(item.Looks, alphaX, alphaY) ||
                _drops.IsTexturePixelOpaque(item.Looks, alphaX + 1, alphaY) ||
                _drops.IsTexturePixelOpaque(item.Looks, alphaX - 1, alphaY) ||
                _drops.IsTexturePixelOpaque(item.Looks, alphaX, alphaY + 1) ||
                _drops.IsTexturePixelOpaque(item.Looks, alphaX, alphaY - 1))
                hits.Add(item);
        }
        return hits;
    }

    /// <summary>Returns the first visible item at an exact map tile, preserving list order.</summary>
    public IPlaySceneDropItem? GetXYDropItems(int mapX, int mapY)
    {
        foreach (var item in _drops.GetDropsAtSnapshot(mapX, mapY))
            if (item.Visible && item.X == mapX && item.Y == mapY)
                return item;
        return null;
    }

    /// <summary>
    /// Legacy GetXYDropItemsList adds only the first matching visible item and exits.
    /// This method preserves that source behavior despite the plural name.
    /// </summary>
    public void GetXYDropItemsList(int mapX, int mapY, ICollection<IPlaySceneDropItem> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        var item = GetXYDropItems(mapX, mapY);
        if (item is not null) destination.Add(item);
    }

    private bool IsSelectable(IPlaySceneActor actor, bool liveOnly) =>
        (!liveOnly || !actor.IsDead) && actor.HoldsPlace && actor.IsVisible &&
        (!actor.IsGamePet || !_actors.HidePetEntities);
}

