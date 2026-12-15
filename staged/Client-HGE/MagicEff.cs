// Core lifecycle slice ported from GameOfGeeM2/Client-HGE/magiceff.pas.
// The source unit contains many specialized effect subclasses; this file deliberately implements
// the shared TMagicEff state machine and renderer boundary used by custom actor effects.
using System;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Numeric order of the original Delphi magiceff TMagicType declaration.</summary>
public enum TMagicEffectType
{
    mtReady = 0, mtFly, mtExplosion, mtFlyAxe, mtFireWind, mtFireGun,
    mtLightingThunder, mtThunder, mtExploBujauk, mtBujaukGroundEffect,
    mtKyulKai, mtFlyArrow, mt12, mt13, mt14, mt15, mt16, mtRedThunder,
    mtLava, mtFlyArrowEx
}

public interface IMagicEffectRuntime
{
    uint TickCount { get; }
    TActor? Self { get; }
    TGameImages? MagicImages { get; }
    TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId);
    TGameImages? Magic2Images { get; }
    TGameImages? GetMonsterImage(int index);
    IActorCanvas Canvas { get; }
    void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY);
    void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY);
    void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback);
    void PlaySound(int soundId);
    void PlaySound(int soundId, TActor owner);
    int Random(int exclusiveMaximum);
}

/// <summary>Bindings to PlayScene, HGE canvas, local actor, audio, tick count, and image loading.</summary>
public static class MagicEffectRuntime
{
    public static IMagicEffectRuntime? Current { get; set; }
    internal static IMagicEffectRuntime Require() => Current ??
        throw new InvalidOperationException("Bind IMagicEffectRuntime before creating or running magic effects.");
}

/// <summary>
/// Shared projectile/explosion effect lifecycle from magiceff.pas. This is a behavior slice;
/// specialized subclasses such as custom monster fireballs and thunder remain future ports.
/// </summary>
public class TMagicEff
{
    public const int MG_READY = 10, MG_FLY = 6, MG_EXPLOSION = 10;
    public const int READYTIME = 120, EXPLOSIONTIME = 100, FLYBASE = 10, EXPLOSIONBASE = 170;
    public const int MAXMAGIC = 10, FLYOMAAXEBASE = 447, THORNBASE = 2967, ARCHERBASE = 2607;
    public const int ARCHERBASE2 = 272, FLYFORSEC = 500, FIREGUNFRAME = 6, MAXMAGICTYPE = 16;

    public uint m_dwGhostTick;
    public bool m_boActive;
    public int ServerMagicId;
    public int MagicId;
    public int EffectNumber;
    public object? MagOwner;
    public object? TargetActor;
    public TGameImages? ImgLib;
    public int EffectBase;
    public int MagExplosionBase;
    public int px, py, rx, ry;
    public byte Dir16, OldDir16;
    public int targetx, targety;
    public int TargetRx, TargetRy;
    public int FlyX, FlyY, OldFlyX, OldFlyY;
    public double FlyXf, FlyYf;
    public bool Repetition, FixedEffect;
    public TMagicEffectType MagicType;
    public TMagicEff? NextEffect;
    public int ExplosionFrame, NextFrameTime, Light, n7C;
    public byte bt80, bt81;
    public int start, curframe, frame, NewLevel, m_nCurrentFrame;
    public bool m_DrawBlend;
    public bool PlayOwnerMagicExplosionSoundOnImpact;
    public uint m_LastRunTick;
    public uint m_dwRunTime, m_dwFrameTime, m_dwStartTime, repeattime, steptime;
    public int fireX, fireY, firedisX, firedisY, newfiredisX, newfiredisY;
    public int FireMyselfX, FireMyselfY, prevdisx, prevdisy;

    public int TargetX { get => targetx; set => targetx = value; }
    public int TargetY { get => targety; set => targety = value; }

    public TMagicEff(int id, int effnum, int sx, int sy, int tx, int ty,
        TMagicEffectType mtype, bool recusion, int anitime)
    {
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        TActor self = runtime.Self ?? throw new InvalidOperationException("The local player actor is required to initialize a magic effect.");

        NewLevel = 0;
        MagicType = mtype;
        m_nCurrentFrame = -1;
        MagicId = 0;
        m_DrawBlend = true;
        ImgLib = runtime.ResolveImageLibrary(mtype, id) ?? runtime.MagicImages;

        switch (mtype)
        {
            case TMagicEffectType.mtFly:
            case TMagicEffectType.mtBujaukGroundEffect:
            case TMagicEffectType.mtExploBujauk:
                start = 0; frame = 6; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 10;
                if (id == 38) frame = 10;
                if (id == 39) { frame = 4; ExplosionFrame = 8; }
                if (id - 81 - 3 < 0)
                {
                    bt80 = 1; Repetition = true;
                    if (id == 81)
                    {
                        EffectBase = self.m_nCurrX >= 84 ? 130 : 140;
                        bt81 = 1;
                        // The source shifts the firing origin only after the standard target
                        // and direction calculations; defer to the original post-case section.
                    }
                    if (id == 82)
                    {
                        EffectBase = self.m_nCurrX >= 78 && self.m_nCurrY >= 48 ? 150 : 160;
                        bt81 = 2;
                    }
                    if (id == 83) { EffectBase = 180; bt81 = 3; }
                    start = 0; frame = 10; MagExplosionBase = 190; ExplosionFrame = 10;
                }
                break;

            case TMagicEffectType.mtExplosion:
            case TMagicEffectType.mtThunder:
            case TMagicEffectType.mtLightingThunder:
                start = 0; frame = -1; ExplosionFrame = 10; curframe = start;
                FixedEffect = true; Repetition = false;
                if (id == 80)
                {
                    bt80 = 2;
                    EffectBase = new[] { 230, 240, 250, 230, 240, 250 }[runtime.Random(6)];
                    Light = 4; ExplosionFrame = 5;
                }
                if (id == 70)
                {
                    bt80 = 3;
                    EffectBase = new[] { 400, 410, 420 }[runtime.Random(3)];
                    Light = 4; ExplosionFrame = 5;
                }
                if (id == 71) { bt80 = 3; ExplosionFrame = 20; }
                if (id == 72) { bt80 = 3; Light = 3; ExplosionFrame = 10; }
                if (id == 73) { bt80 = 3; Light = 5; ExplosionFrame = 20; }
                if (id == 74) { bt80 = 3; Light = 4; ExplosionFrame = 35; }
                if (id == 90) { EffectBase = 350; MagExplosionBase = 350; ExplosionFrame = 30; }
                break;

            case TMagicEffectType.mt12:
                start = 0; frame = 6; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 1;
                break;

            case TMagicEffectType.mt13:
                start = 0; frame = 20; curframe = start; FixedEffect = true;
                Repetition = false; ExplosionFrame = 20;
                ImgLib = runtime.GetMonsterImage(21);
                break;

            case TMagicEffectType.mt14:
                start = 0; frame = -1; curframe = start; FixedEffect = true;
                Repetition = false;
                ImgLib = runtime.Magic2Images;
                break;

            case TMagicEffectType.mtFlyAxe:
                start = 0; frame = 3; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 3;
                break;

            case TMagicEffectType.mtFlyArrow:
                start = 0; frame = 1; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 1;
                break;

            case TMagicEffectType.mt15:
                start = 0; frame = 6; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 2;
                break;

            case TMagicEffectType.mt16:
                start = 0; frame = 1; curframe = start; FixedEffect = false;
                Repetition = recusion; ExplosionFrame = 1;
                break;

            case TMagicEffectType.mtReady:
                start = 0; frame = 0; ExplosionFrame = 0; curframe = 0;
                FixedEffect = false; Repetition = false;
                break;

            default:
                // Unhandled source TMagicType cases leave the class's zero-initialized fields.
                break;
        }

        n7C = 0;
        ServerMagicId = id;
        EffectNumber = effnum;
        EffectBase = effnum;
        targetx = tx; targety = ty;
        if (bt80 == 1)
        {
            if (id == 81) { sx -= 14; sy += 20; sx -= 70; sy -= 10; }
            if (id == 83) { sx -= 60; sy -= 70; }
            runtime.PlaySound(8208);
        }
        fireX = sx; fireY = sy;
        FlyX = sx; FlyY = sy; OldFlyX = sx; OldFlyY = sy;
        FlyXf = sx; FlyYf = sy;
        FireMyselfX = self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX;
        FireMyselfY = self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY;
        if (bt80 == 0) MagExplosionBase = EffectBase + EXPLOSIONBASE;

        Light = 1;
        int dx = tx - sx, dy = ty - sy;
        int tax = dx == 0 ? 1 : Math.Abs(dx);
        int tay = dy == 0 ? 1 : Math.Abs(dy);
        if (Math.Abs(dx) > Math.Abs(dy))
        {
            firedisX = Round(dx * (500.0 / tax)); firedisY = Round(dy * (500.0 / tax));
        }
        else
        {
            firedisX = Round(dx * (500.0 / tay)); firedisY = Round(dy * (500.0 / tay));
        }

        NextFrameTime = 50;
        uint now = runtime.TickCount;
        m_dwFrameTime = m_dwStartTime = m_dwRunTime = steptime = m_LastRunTick = now;
        repeattime = unchecked((uint)anitime);
        Dir16 = OldDir16 = (byte)ClFunc.GetFlyDirection16(sx, sy, tx, ty);
        NextEffect = null;
        m_boActive = true;
        prevdisx = prevdisy = 99999;
    }

    /// <summary>Compatibility overload for the staged actor model's coarse magic type.</summary>
    public TMagicEff(int id, int effnum, int sx, int sy, int tx, int ty,
        Engine.TMagicType mtype, bool recusion, int anitime)
        : this(id, effnum, sx, sy, tx, ty, mtype switch
        {
            Engine.TMagicType.mtFly => TMagicEffectType.mtFly,
            Engine.TMagicType.mtExplosion => TMagicEffectType.mtExplosion,
            Engine.TMagicType.mtTarget => TMagicEffectType.mtExplosion,
            _ => TMagicEffectType.mtReady
        }, recusion, anitime) { }

    public virtual bool Run()
    {
        bool wasFixed = FixedEffect;
        int oldX = FlyX, oldY = FlyY, oldFrame = curframe;
        bool keep = Shift();
        if (keep)
        {
            uint now = MagicEffectRuntime.Require().TickCount;
            if (Elapsed(now, m_dwStartTime) > 10_000) keep = false;
            else if (wasFixed != FixedEffect || oldFrame != curframe || oldX != FlyX || oldY != FlyY)
                MagicEffectRuntime.Require().RequestSurfaceLoad(this, LoadSurface);
        }
        m_nCurrentFrame = curframe;
        return keep;
    }

    public virtual bool Shift()
    {
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        uint now = runtime.TickCount;
        bool result = true;
        if (Repetition)
        {
            if (Elapsed(now, steptime) > (uint)Math.Max(0, NextFrameTime))
            {
                steptime = now;
                curframe++;
                if (curframe > start + frame - 1) curframe = start;
            }
        }
        else if (frame > 0 && Elapsed(now, steptime) > (uint)Math.Max(0, NextFrameTime))
        {
            steptime = now;
            curframe++;
            if (curframe > start + frame - 1)
            {
                curframe = start + frame - 1;
                result = false;
            }
        }

        if (!FixedEffect)
        {
            bool crash = false;
            if (TargetActor is not null && TargetActor is not TActor)
                throw new InvalidCastException("TMagicEff.TargetActor must be a client TActor.");
            if (TargetActor is TActor target)
            {
                int ms = unchecked((int)Elapsed(now, m_dwFrameTime));
                m_dwFrameTime = now;
                runtime.ScreenXYFromMapCell(target.m_nRx, target.m_nRy, out targetx, out targety);
                TActor self = runtime.Self ?? throw new InvalidOperationException("The local player actor is required while updating a magic effect.");
                int scrollX = self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX;
                int scrollY = self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY;
                targetx += scrollX; targety += scrollY;

                int dx = targetx - FlyX, dy = targety - FlyY;
                int tax = dx == 0 ? 1 : Math.Abs(dx), tay = dy == 0 ? 1 : Math.Abs(dy);
                if (Math.Abs(dx) > Math.Abs(dy))
                {
                    newfiredisX = Round(dx * (500.0 / tax)); newfiredisY = Round(dy * (500.0 / tax));
                }
                else
                {
                    newfiredisX = Round(dx * (500.0 / tay)); newfiredisY = Round(dy * (500.0 / tay));
                }
                firedisX = Approach(firedisX, newfiredisX);
                firedisY = Approach(firedisY, newfiredisY);
                FlyXf += (firedisX / 700.0) * ms;
                FlyYf += (firedisY / 700.0) * ms;
                FlyX = Round(FlyXf); FlyY = Round(FlyYf);
                OldFlyX = FlyX; OldFlyY = FlyY;

                int passDir = ClFunc.GetFlyDirection16(FlyX, FlyY, targetx, targety);
                if ((Math.Abs(targetx - FlyX) <= 15 && Math.Abs(targety - FlyY) <= 15) ||
                    (Math.Abs(targetx - FlyX) >= prevdisx && Math.Abs(targety - FlyY) >= prevdisy) ||
                    OverThrough(OldDir16, passDir)) crash = true;
                else
                {
                    prevdisx = Math.Abs(targetx - FlyX);
                    prevdisy = Math.Abs(targety - FlyY);
                }
                OldDir16 = (byte)passDir;
            }
            else
            {
                int ms = unchecked((int)Elapsed(now, m_dwFrameTime));
                GetFlyXY(ms, out FlyX, out FlyY);
            }

            runtime.MapCellFromScreenXY(FlyX, FlyY, out rx, out ry);
            if (crash && TargetActor is TActor hitTarget)
            {
                FixedEffect = true; start = 0; frame = ExplosionFrame; curframe = start; Repetition = false;
                if (MagOwner is TActor owner && PlayOwnerMagicExplosionSoundOnImpact)
                    runtime.PlaySound(owner.m_nMagicExplosionSound, owner);
                _ = hitTarget;
            }
        }

        if (FixedEffect)
        {
            bool wasUninitialized = false;
            if (frame == -1) { frame = ExplosionFrame; wasUninitialized = true; }
            if (TargetActor is not null && TargetActor is not TActor)
                throw new InvalidCastException("TMagicEff.TargetActor must be a client TActor.");
            if (TargetActor is not TActor target)
            {
                TActor self = runtime.Self ?? throw new InvalidOperationException("The local player actor is required while updating a magic effect.");
                FlyX = targetx - (self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX);
                FlyY = targety - (self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY);
                if (wasUninitialized) runtime.MapCellFromScreenXY(FlyX, FlyY, out rx, out ry);
            }
            else
            {
                rx = target.m_nRx; ry = target.m_nRy;
                runtime.ScreenXYFromMapCell(rx, ry, out FlyX, out FlyY);
                FlyX += target.m_nShiftX; FlyY += target.m_nShiftY;
            }
        }
        return result;
    }

    protected void GetFlyXY(int milliseconds, out int x, out int y)
    {
        x = fireX + Round(firedisX / 900.0 * milliseconds);
        y = fireY + Round(firedisY / 900.0 * milliseconds);
    }

    public virtual void LoadSurface(object? sender)
    {
        // The corresponding Delphi method has its complete image-loading body commented out.
    }

    public virtual void DrawEff()
    {
        if (!m_boActive || (Math.Abs(FlyX - fireX) <= 1 && Math.Abs(FlyY - fireY) <= 1 && !FixedEffect)) return;
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        if (ImgLib is null) return;

        TActor? self = runtime.Self;
        int scrollX = self is null ? 0 : self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX;
        int scrollY = self is null ? 0 : self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY;
        int image;
        TTexture? texture;
        if (!FixedEffect)
        {
            image = EffectBase + FLYBASE + Dir16 * 10 + curframe;
            texture = self?.m_boDeath == true
                ? ImgLib.GetCachedGrayImage(image, ref px, ref py)
                : ImgLib.GetCachedImage(image, ref px, ref py);
            if (texture is not null)
                runtime.Canvas.DrawBlend(FlyX + px - ClientActorConstants.UnitX / 2 - scrollX,
                    FlyY + py - ClientActorConstants.UnitY / 2 - scrollY, texture);
        }
        else
        {
            image = MagExplosionBase + curframe;
            texture = self?.m_boDeath == true
                ? ImgLib.GetCachedGrayImage(image, ref px, ref py)
                : ImgLib.GetCachedImage(image, ref px, ref py);
            if (MagicId == 66 && curframe < 20) { py -= 225; px += 25; }
            if (texture is not null)
            {
                int x = FlyX + px - ClientActorConstants.UnitX / 2;
                int y = FlyY + py - ClientActorConstants.UnitY / 2;
                if (m_DrawBlend) runtime.Canvas.DrawBlend(x, y, texture);
                else runtime.Canvas.Draw(x, y, texture);
            }
        }
    }

    protected static int Round(double value) => checked((int)Math.Round(value, MidpointRounding.ToEven));
    protected static uint Elapsed(uint now, uint before) => unchecked(now - before);
    private static int Approach(int current, int target)
    {
        if (current < target) return current + Math.Max(1, (target - current) / 10);
        if (current > target) return current - Math.Max(1, (current - target) / 10);
        return current;
    }
    private static bool OverThrough(int oldDir, int newDir)
    {
        if (Math.Abs(oldDir - newDir) < 2) return false;
        return !((oldDir == 0 && newDir == 15) || (oldDir == 15 && newDir == 0));
    }
}

