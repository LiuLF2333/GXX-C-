using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

var runtime = new FakeRuntime { TickCount = 100 };
MagicEffectRuntime.Current = runtime;
TMagicEff effect = new(80, 50, 0, 0, 900, 0, TMagicType.mtFly, true, 17);
Check(effect.m_boActive && effect.start == 0 && effect.frame == 10 && effect.curframe == 0, "flight initial state");
Check(effect.Repetition && effect.ExplosionFrame == 10 && effect.NextFrameTime == 50, "flight timing defaults");
Check(effect.EffectBase == 50 && effect.MagExplosionBase == 190, "effect frame bases");
Check(effect.repeattime == 17 && effect.Dir16 == 4, "animation metadata and initial direction");
Check(runtime.Sounds.SequenceEqual(new[] { 8208 }), "legacy special projectile sound branch");

runtime.TickCount = 151;
Check(effect.Run(), "looping projectile remains alive");
Check(effect.curframe == 1 && effect.FlyX == 28 && effect.FlyY == 0, "frame advance and normalized projectile travel");
Check(runtime.SurfaceLoads == 1 && effect.m_nCurrentFrame == 1, "surface refresh trigger and current frame latch");
runtime.TickCount = 202;
Check(effect.Run() && effect.curframe == 2, "repeated frame progression");
runtime.TickCount = 10_101;
Check(!effect.Run(), "ten-second effect lifetime cap");

runtime.TickCount = 20_000;
TMagicEff blast = new(2, 30, 100, 100, 100, 100, TMagicType.mtExplosion, false, 0)
{
    ImgLib = runtime.MagicImages,
    m_DrawBlend = false,
    Light = 9
};
Check(blast.FixedEffect && blast.frame == -1 && blast.MagExplosionBase == 200, "deferred explosion frame initialization");
Check(blast.Run() && blast.frame == 10 && blast.Light == 9, "explosion deferred frame initialization");
runtime.TickCount = 20_051;
Check(blast.Run() && blast.curframe == 1, "explosion frame progression");
blast.DrawEff();
Check(runtime.MagicImages!.Requests[^1] == (201, false), "explosion image index lookup");
Check(runtime.Canvas.Draws[^1] == ("normal:201", 201 + 2 + 100 - 24, 201 + 3 + 100 - 16, false), "normal explosion draw anchor and blend mode");

runtime.Self!.m_boDeath = true;
blast.DrawEff();
Check(runtime.MagicImages.Requests[^1] == (201, true), "dead local actor selects grayscale image");
Check(runtime.Canvas.Draws[^1].Texture == "gray:201", "grayscale texture draw");

runtime.TickCount = 0xFFFF_FFF0;
TMagicEff wrapped = new(200, 10, 0, 0, 1000, 0, TMagicType.mtFly, true, 0) { ImgLib = runtime.MagicImages };
runtime.TickCount = 0x0000_0025;
Check(wrapped.Run() && wrapped.curframe == 1, "unsigned tick wrap in frame clock");

var oneShot = new TMagicEff(100, 1, 0, 0, 10, 0, TMagicType.mtFly, false, 0) { frame = 2 };
runtime.TickCount += 51;
Check(oneShot.Shift() && oneShot.curframe == 1, "one-shot first frame");
runtime.TickCount += 51;
Check(!oneShot.Shift() && oneShot.curframe == 1, "one-shot final frame returns false");

runtime.TickCount = 30_000;
var target = new TActor { m_nRx = 0, m_nRy = 0 };
var homing = new TMagicEff(10, 3, 0, 0, 0, 0, TMagicEffectType.mtFly, false, 0)
{
    TargetActor = target
};
Check(homing.Run() && homing.FixedEffect && homing.frame == homing.ExplosionFrame,
    "homing projectile transitions to target explosion when in impact radius");
Check(homing.rx == 0 && homing.ry == 0, "target impact map coordinates");

Console.WriteLine("Magic effect base lifecycle checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + name);
}

sealed class FakeRuntime : IMagicEffectRuntime
{
    public uint TickCount { get; set; }
    public TActor? Self { get; } = new() { m_nRx = 2, m_nRy = 3, m_nCurrX = 2, m_nCurrY = 3 };
    public TGameImages? MagicImages { get; } = new();
    public TGameImages? Magic2Images => MagicImages;
    public TGameImages? GetMonsterImage(int index) => MagicImages;
    public TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId) => MagicImages;
    public FakeCanvas Canvas { get; } = new();
    IActorCanvas IMagicEffectRuntime.Canvas => Canvas;
    public int SurfaceLoads { get; private set; }
    public List<int> Sounds { get; } = new();
    public void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY)
    { screenX = mapX * 48; screenY = mapY * 32; }
    public void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY)
    { mapX = screenX / 48; mapY = screenY / 32; }
    public void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback)
    { SurfaceLoads++; callback(effect); }
    public void PlaySound(int soundId) => Sounds.Add(soundId);
    public void PlaySound(int soundId, TActor owner) => Sounds.Add(soundId);
    public int Random(int exclusiveMaximum) => 0;
}

sealed class FakeCanvas : IActorCanvas
{
    public List<(string Texture, int X, int Y, bool Blend)> Draws { get; } = new();
    public void Draw(int x, int y, TTexture texture) => Draws.Add((texture.Id, x, y, false));
    public void DrawBlend(int x, int y, TTexture texture) => Draws.Add((texture.Id, x, y, true));
}
