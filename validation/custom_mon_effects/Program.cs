using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var self = new TActor { m_nRx = 2, m_nRy = 2, m_nCurrX = 2, m_nCurrY = 2, m_nMagicExplosionSound = 77 };
var host = new EffectRuntime(self);
MagicEffectRuntime.Current = host;

// CustomActor's flight constructor supplies one target actor, frame count, explosion library,
// explosion locking and fire-gun mode (false); the object initializer supplies the remaining
// animation libraries, frame ranges, blend modes and frame times.
var target = new TActor { m_nRx = 2, m_nRy = 2, m_nCurrX = 2, m_nCurrY = 2 };
var flight = new TCustomMonFlyEffect(100, 96, 64, 96, 64, target, 2,
    host.ExplosionLibrary, explosionLockTarget: false, isFireGunMode: false)
{
    ImgLib = host.FlyLibrary,
    FlyEffImgLib = host.TrailLibrary,
    FlyEffStartIndex = 500,
    FlyDrawMode = TCustomDrawMode.mdmNormal,
    FlyEffDrawMode = TCustomDrawMode.mdmBlend,
    FlyLightRange = 3,
    ExplosionLightRange = 7,
    NextFrameTime = 30,
    NextExplosionFrameTime = 45,
    MagExplosionBase = 700,
    MagExplosionBase2 = 800,
    ExplosionFrame = 4,
    MagOwner = self
};
Check(flight.ServerMagicId == 111 && flight.EffectBase == 100 && flight.frame == 2,
    "flight base constructor mapping");
Check(ReferenceEquals(flight.TargetActor, target) && ReferenceEquals(flight.ImgLib, host.FlyLibrary),
    "flight target and fly library injection");

// Non-fixed DrawEff uses the dedicated trail index plus frame first, then the flight strip
// at EffectBase + frame. Each layer preserves its separately configured draw mode.
flight.FlyX = flight.fireX + 20;
flight.FlyY = flight.fireY + 12;
flight.curframe = 1;
flight.DrawEff();
Check(host.Trail.RequestedImages.SequenceEqual(new[] { 501 }), "trail image index");
Check(host.FlyImages.RequestedImages.SequenceEqual(new[] { 101 }), "flight image index");
Check(host.RecordingCanvas.Calls.Count == 2 && host.RecordingCanvas.Calls[0].Blend && !host.RecordingCanvas.Calls[1].Blend,
    "flight layer draw modes");
Check(flight.Light == 3, "flight light range applied during drawing");

// The inherited projectile motion turns into a fixed explosion on reaching the target. The
// custom Run wrapper switches to the explosion interval and plays the owner's hit sound once.
host.Now = 1100;
bool keepFlying = flight.Run();
Check(keepFlying && flight.FixedEffect && flight.curframe == 0,
    "projectile collision starts explosion frames");
Check(flight.NextFrameTime == 30 && host.PlayedSounds.SequenceEqual(new[] { 77 }),
    "post-collision owner sound is emitted once");
int explosions = 0, finished = 0;
flight.OnExplosion += _ => explosions++;
flight.OnFinished += _ => finished++;
host.RecordingCanvas.Calls.Clear();
host.ExplosionImages.RequestedImages.Clear();
flight.curframe = 2;
flight.DrawEff();
Check(flight.NextFrameTime == 45, "explosion frame interval selected by DrawEff");
Check(host.ExplosionImages.RequestedImages.SequenceEqual(new[] { 702, 802 }), "both explosion frame indices");
Check(host.RecordingCanvas.Calls.Count == 2 && host.RecordingCanvas.Calls.All(c => c.Blend), "dual explosion blend flags");
Check(flight.TargetActor is null && explosions == 1 && finished == 1,
    "unlocked explosion detaches target and raises lifecycle callbacks");
flight.DrawEff();
Check(explosions == 1 && finished == 1, "explosion callbacks are one-shot");

// Actor-locked target effect performs an initial Shift in its constructor, tracks subsequent
// actor tile/shift changes, draws both configured layers and fires OnFinished near completion.
host.RecordingCanvas.Calls.Clear();
host.EffectImages.RequestedImages.Clear();
var lockedActor = new TActor { m_nRx = 4, m_nRy = 5, m_nCurrX = 4, m_nCurrY = 5 };
var targetEffect = new TCustomMonTargetEffect(1200, 1300, 5, lockedActor)
{
    ImgLib = host.EffectLibrary,
    DrawMode = TCustomDrawMode.mdmNormal,
    DrawMode2 = TCustomDrawMode.mdmBlend
};
Check(targetEffect.FixedEffect && targetEffect.frame == 5 && ReferenceEquals(targetEffect.TargetActor, lockedActor),
    "locked target constructor and initial Shift");
Check(targetEffect.FlyX == 4 * ClientActorConstants.UnitX && targetEffect.FlyY == 5 * ClientActorConstants.UnitY,
    "locked effect initial screen position");
lockedActor.m_nRx = 6;
lockedActor.m_nRy = 7;
lockedActor.m_nShiftX = 3;
lockedActor.m_nShiftY = -2;
targetEffect.Shift();
Check(targetEffect.FlyX == 6 * ClientActorConstants.UnitX + 3 &&
      targetEffect.FlyY == 7 * ClientActorConstants.UnitY - 2,
    "locked effect follows actor movement");
int targetFinished = 0;
targetEffect.OnFinished += _ => targetFinished++;
targetEffect.curframe = 3;
targetEffect.DrawEff();
Check(host.EffectImages.RequestedImages.SequenceEqual(new[] { 1203, 1303 }), "target dual image indices");
Check(host.RecordingCanvas.Calls.Count == 2 && !host.RecordingCanvas.Calls[0].Blend && host.RecordingCanvas.Calls[1].Blend,
    "target layer draw modes");
Check(targetFinished == 1, "target finish callback threshold");
targetEffect.DrawEff();
Check(targetFinished == 1, "target finish callback is one-shot");

// Non-actor target constructor takes map-cell coordinates, converts once to screen coordinates,
// then keeps the effect at that location relative to the local actor's scroll origin.
host.RecordingCanvas.Calls.Clear();
var pointEffect = new TCustomMonTargetEffect(10, -1, 2, 3, 4) { ImgLib = host.EffectLibrary };
Check(host.ScreenConversions > 0 && pointEffect.TargetActor is null &&
      pointEffect.TargetX == 3 * ClientActorConstants.UnitX && pointEffect.TargetY == 4 * ClientActorConstants.UnitY,
    "map-point target constructor coordinates");
pointEffect.Shift();
Check(pointEffect.FlyX == pointEffect.TargetX && pointEffect.FlyY == pointEffect.TargetY,
    "map-point target remains at its captured point without scroll");

MagicEffectRuntime.Current = null;
Console.WriteLine("Custom monster fly/target constructors, locking, rendering and callbacks passed.");

sealed class EffectRuntime : IMagicEffectRuntime
{
    public EffectRuntime(TActor self)
    {
        Self = self;
        FlyImages = new ImageLibrary();
        Trail = new ImageLibrary();
        ExplosionImages = new ImageLibrary();
        EffectImages = new ImageLibrary();
        FlyLibrary = new TGameImages(FlyImages);
        TrailLibrary = new TGameImages(Trail);
        ExplosionLibrary = new TGameImages(ExplosionImages);
        EffectLibrary = new TGameImages(EffectImages);
    }

    public uint Now { get; set; } = 1000;
    public uint TickCount => Now;
    public TActor? Self { get; }
    public IActorCanvas Canvas { get; } = new RecordingCanvas();
    public TGameImages? MagicImages => FlyLibrary;
    public TGameImages? Magic2Images => EffectLibrary;
    public TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId) =>
        type == TMagicEffectType.mtExplosion ? EffectLibrary : FlyLibrary;
    public TGameImages? GetMonsterImage(int index) => null;
    public RecordingCanvas RecordingCanvas => (RecordingCanvas)Canvas;
    public ImageLibrary FlyImages { get; }
    public ImageLibrary Trail { get; }
    public ImageLibrary ExplosionImages { get; }
    public ImageLibrary EffectImages { get; }
    public TGameImages FlyLibrary { get; }
    public TGameImages TrailLibrary { get; }
    public TGameImages ExplosionLibrary { get; }
    public TGameImages EffectLibrary { get; }
    public List<int> PlayedSounds { get; } = new();
    public int ScreenConversions { get; private set; }

    public void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY)
    {
        ScreenConversions++;
        screenX = mapX * ClientActorConstants.UnitX;
        screenY = mapY * ClientActorConstants.UnitY;
    }
    public void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY)
    { mapX = screenX / ClientActorConstants.UnitX; mapY = screenY / ClientActorConstants.UnitY; }
    public void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback) => callback(null);
    public void PlaySound(int soundId) => PlayedSounds.Add(soundId);
    public void PlaySound(int soundId, TActor owner) => PlayedSounds.Add(soundId);
    public int Random(int exclusiveMaximum) => 0;
}

sealed class ImageLibrary : IActorImageLibrary
{
    public List<int> RequestedImages { get; } = new();
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY)
    {
        RequestedImages.Add(index);
        offsetX = 2; offsetY = 3;
        return new TTexture(20, 20);
    }
}

sealed class RecordingCanvas : IActorCanvas
{
    public readonly record struct DrawCall(int X, int Y, bool Blend, TTexture Texture);
    public List<DrawCall> Calls { get; } = new();
    public bool Active => true;
    public bool Initialized => true;
    public void Draw(int x, int y, TTexture texture) => Calls.Add(new DrawCall(x, y, false, texture));
    public void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture) =>
        Calls.Add(new DrawCall(x, y, false, texture));
    public void DrawBlend(int x, int y, TTexture texture) => Calls.Add(new DrawCall(x, y, true, texture));
}
