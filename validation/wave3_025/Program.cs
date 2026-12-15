using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var self = new TActor { m_nRx = 10, m_nRy = 20, m_nCurrX = 10, m_nCurrY = 20 };
var host = new Runtime(self);
MagicEffectRuntime.Current = host;

var fire = new TMagicEff(100, 3, 0, 0, 100, 40, TMagicEffectType.mtFly, true, 500);
Check(fire.MagicType == TMagicEffectType.mtFly && fire.Repetition && !fire.FixedEffect, "fly initialization");
Check(fire.frame == 6 && fire.ExplosionFrame == 10 && fire.NextFrameTime == 50, "fly frames");
Check(fire.fireX == 0 && fire.targetx == 100 && fire.FlyX == 0 && fire.m_boActive, "initial coordinates and active state");
Check(fire.m_dwFrameTime == 1000 && fire.m_dwStartTime == 1000 && fire.steptime == 1000, "tick initialization");
host.Now = 1051;
Check(fire.Shift() && fire.curframe == 1, "repeating frame advance after strict interval");
host.Now = 1102;
Check(fire.Shift() && fire.curframe == 2, "repeating frame advance");

var explosion = new TMagicEff(80, 0, 10, 20, 10, 20, TMagicEffectType.mtExplosion, false, 0);
Check(explosion.FixedEffect && !explosion.Repetition && explosion.frame == -1, "explosion lazy frame initialization");
Check(explosion.EffectBase == 0 && explosion.MagExplosionBase == 0, "source explosion post-switch base assignment semantics");
host.Now = 1200;
Check(explosion.Shift() && explosion.frame == 5 && explosion.curframe == 0, "lazy explosion frame count");

var special13 = new TMagicEff(13, 9, 0, 0, 0, 0, TMagicEffectType.mt13, false, 0);
var special14 = new TMagicEff(14, 9, 0, 0, 0, 0, TMagicEffectType.mt14, false, 0);
Check(ReferenceEquals(special13.ImgLib, host.Monster21), "mt13 uses monster image index 21");
Check(ReferenceEquals(special14.ImgLib, host.Magic2), "mt14 uses second magic image library");

var target = new TActor { m_nRx = 11, m_nRy = 20 };
var homing = new TMagicEff(100, 0, 0, 0, 48, 0, TMagicEffectType.mtFly, false, 0) { TargetActor = target };
host.Now = 1300;
Check(homing.Shift(), "homing projectile remains active on first movement");
Check(homing.FlyX > 0, "homing projectile advances in screen coordinates");
Check(host.MapConversions > 0 && host.ScreenConversions > 0, "map and screen adapter calls");

var wrapping = new TMagicEff(100, 0, 0, 0, 50, 0, TMagicEffectType.mtFly, false, 0);
host.Now = uint.MaxValue - 10;
wrapping.m_dwStartTime = host.Now;
host.Now = 20;
Check(wrapping.Run(), "tick wraparound remains below ten-second lifetime");

host.Now = 2000;
var expiring = new TMagicEff(100, 0, 0, 0, 50, 0, TMagicEffectType.mtFly, false, 0);
host.Now = 12001;
Check(!expiring.Run(), "base effect expires after ten seconds");

MagicEffectRuntime.Current = null;
Console.WriteLine("Magic effect initialization, frames, movement, adapters and tick wrap checks passed.");

sealed class Runtime(TActor self) : IMagicEffectRuntime
{
    public uint Now { get; set; } = 1000;
    public uint TickCount => Now;
    public TActor? Self { get; } = self;
    public TGameImages? MagicImages { get; } = new(new ImageLibrary());
    public TGameImages? Magic2 { get; } = new(new ImageLibrary());
    public TGameImages? Magic2Images => Magic2;
    public TGameImages? Monster21 { get; } = new(new ImageLibrary());
    public TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId) => MagicImages;
    public TGameImages? GetMonsterImage(int index) => index == 21 ? Monster21 : null;
    public IActorCanvas Canvas { get; } = new Canvas();
    public int MapConversions { get; private set; }
    public int ScreenConversions { get; private set; }
    public void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY)
    { ScreenConversions++; screenX = mapX * ClientActorConstants.UnitX; screenY = mapY * ClientActorConstants.UnitY; }
    public void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY)
    { MapConversions++; mapX = screenX / ClientActorConstants.UnitX; mapY = screenY / ClientActorConstants.UnitY; }
    public void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback) => callback(null);
    public void PlaySound(int soundId) { }
    public void PlaySound(int soundId, TActor owner) { }
    public int Random(int exclusiveMaximum) => 0;
}

sealed class Canvas : IActorCanvas
{
    public bool Active => true;
    public bool Initialized => true;
    public void Draw(int x, int y, TTexture texture) { }
    public void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture) { }
    public void DrawBlend(int x, int y, TTexture texture) { }
}

sealed class ImageLibrary : IActorImageLibrary
{
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY) => null;
}
