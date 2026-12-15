// C# staging port of Client-HGE/HerbActor.pas.
//
// This unit is part of the legacy client and depends on engine types/services
// (Actor, monster-action tables, image caches, scene, map, canvas, magic and
// audio). Those dependencies are deliberately referenced rather than stubbed;
// they must be supplied by the shared engine port during integration.

using System;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

public static class HerbActorConstants
{
    public const int BEEQUEENBASE = 600;
    public const int DOORDEATHEFFECTBASE = 120;
    public const int WALLLEFTBROKENEFFECTBASE = 224;
    public const int WALLRIGHTBROKENEFFECTBASE = 240;
}

public enum TDoorState { dsOpen, dsClose, dsBroken }

public class TKillingHerb : TActor
{
    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0)
        {
            if (IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT;
            base.CalcActorFrame();
            return;
        }

        m_boUseMagic = false;
        m_nCurrentFrame = -1;
        m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return;

        switch (m_nCurrentAction)
        {
            case SM_TURN:
                SetFrames(pm.ActStand, m_btDir, directional: false);
                m_nDefFrameCount = pm.ActStand.frame;
                Shift(m_btDir, 0, 0, 1);
                break;
            case SM_DIGUP:
                SetFrames(pm.ActWalk, m_btDir, directional: false);
                m_nMaxTick = pm.ActWalk.usetick;
                m_nCurTick = 0;
                m_nMoveStep = 1;
                Shift(m_btDir, 0, 0, 1);
                break;
            case SM_LIGHTINGEX:
                SetFrames(pm.ActAttack, m_btDir);
                m_dwWarModeTime = TimeGetTime;
                Shift(m_btDir, 0, 0, 1);
                PlayMagicIfAny();
                break;
            case SM_HIT:
                SetFrames(pm.ActAttack, m_btDir);
                m_dwWarModeTime = TimeGetTime;
                Shift(m_btDir, 0, 0, 1);
                break;
            case SM_STRUCK:
                SetFrames(pm.ActStruck, m_btDir, time: m_dwStruckFrameTime);
                Shift(m_btDir, 0, 0, 1);
                m_CustomMagicStatusEffect.m_nStruck = 0;
                break;
            case SM_DEATH:
                SetFrames(pm.ActDie, m_btDir);
                m_nStartFrame = m_nEndFrame;
                break;
            case SM_NOWDEATH:
                SetFrames(pm.ActDie, m_btDir);
                break;
            case SM_DIGDOWN:
                SetFrames(pm.ActDeath, directional: false);
                m_boDelActionAfterFinished = true;
                break;
        }
    }

    public override int GetDefaultFrame(bool wmode)
    {
        if (m_nChangeAppr >= 0) return base.GetDefaultFrame(wmode);
        var result = 0;
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return result;

        if (m_boDeath)
        {
            result = m_boSkeleton
                ? pm.ActDeath.start
                : pm.ActDie.start + m_btDir * (pm.ActDie.frame + pm.ActDie.skip) + (pm.ActDie.frame - 1);
        }
        else
        {
            m_nDefFrameCount = pm.ActStand.frame;
            var cf = m_nCurrentDefFrame < 0 || m_nCurrentDefFrame >= pm.ActStand.frame ? 0 : m_nCurrentDefFrame;
            result = pm.ActStand.start + cf;
        }
        return result;
    }

    protected void SetFrames(TActionInfo action, int direction = 0, bool directional = true, int? time = null)
    {
        m_nStartFrame = action.start + (directional ? direction * (action.frame + action.skip) : 0);
        m_nEndFrame = m_nStartFrame + action.frame - 1;
        m_dwFrameTime = time ?? action.ftime;
        m_dwStartTime = TimeGetTime;
    }

    protected void PlayMagicIfAny()
    {
        if (m_nMagicNum <= 0) return;
        SetMagicSound(m_nMagicNum);
        var fly = false;
        PlayScene.NewMagic(this, 111, m_nEffectNum, m_nCurrX, m_nCurrY, m_nTargetX, m_nTargetY,
            m_nTargetRecog, m_MagicType, true, 0, ref fly);
        g_PlaySound.PlaySound(fly ? m_nMagicFireSound : m_nMagicExplosionSound);
    }

    public static bool IsBasicAttack(int action) => action is SM_ATTACK01 or SM_ATTACK02 or SM_ATTACK03 or
        SM_ATTACK04 or SM_ATTACK05 or SM_ATTACK06;
}

public sealed class TMineMon : TKillingHerb
{
    public override void CalcActorFrame() => base.CalcActorFrame();
    public override int GetDefaultFrame(bool wmode) => m_nChangeAppr >= 0 ? base.GetDefaultFrame(wmode) : 0;
}

public sealed class TBeeQueen : TActor
{
    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0)
        {
            if (TKillingHerb.IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT;
            base.CalcActorFrame();
            return;
        }
        m_boUseMagic = false;
        m_nCurrentFrame = -1;
        m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return;

        switch (m_nCurrentAction)
        {
            case SM_TURN:
                SetFrames(pm.ActStand, directional: false);
                m_nDefFrameCount = pm.ActStand.frame;
                Shift(m_btDir, 0, 0, 1);
                break;
            case SM_LIGHTINGEX:
                SetFrames(pm.ActAttack, directional: false);
                m_dwWarModeTime = TimeGetTime;
                Shift(m_btDir, 0, 0, 1);
                PlayMagicIfAny();
                break;
            case SM_HIT:
                SetFrames(pm.ActAttack, directional: false);
                m_dwWarModeTime = TimeGetTime;
                Shift(m_btDir, 0, 0, 1);
                break;
            case SM_STRUCK:
                SetFrames(pm.ActStruck, directional: false, time: m_dwStruckFrameTime);
                Shift(m_btDir, 0, 0, 1);
                m_CustomMagicStatusEffect.m_nStruck = 0;
                break;
            case SM_DEATH:
                SetFrames(pm.ActDie, directional: false);
                m_nStartFrame = m_nEndFrame;
                break;
            case SM_NOWDEATH:
                SetFrames(pm.ActDie, directional: false);
                break;
        }
    }

    public override int GetDefaultFrame(bool wmode)
    {
        if (m_nChangeAppr >= 0) return base.GetDefaultFrame(wmode);
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return 0;
        if (m_boDeath) return pm.ActDie.start + pm.ActDie.frame - 1;
        m_nDefFrameCount = pm.ActStand.frame;
        var cf = m_nCurrentDefFrame < 0 || m_nCurrentDefFrame >= pm.ActStand.frame ? 0 : m_nCurrentDefFrame;
        return pm.ActStand.start + cf;
    }

    private void SetFrames(TActionInfo action, bool directional, int? time = null)
    {
        m_nStartFrame = action.start + (directional ? m_btDir * (action.frame + action.skip) : 0);
        m_nEndFrame = m_nStartFrame + action.frame - 1;
        m_dwFrameTime = time ?? action.ftime;
        m_dwStartTime = TimeGetTime;
    }

    private void PlayMagicIfAny()
    {
        if (m_nMagicNum <= 0) return;
        SetMagicSound(m_nMagicNum);
        var fly = false;
        PlayScene.NewMagic(this, 111, m_nEffectNum, m_nCurrX, m_nCurrY, m_nTargetX, m_nTargetY,
            m_nTargetRecog, m_MagicType, true, 0, ref fly);
        g_PlaySound.PlaySound(fly ? m_nMagicFireSound : m_nMagicExplosionSound);
    }
}

public sealed class TCentipedeKingMon : TKillingHerb
{
    private TTexture? AttackEffectSurface;
    private bool BoUseDieEffect;
    private int ax, ay;

    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0)
        {
            if (IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT;
            base.CalcActorFrame();
            return;
        }
        m_boUseMagic = false;
        m_nCurrentFrame = -1;
        m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return;
        switch (m_nCurrentAction)
        {
            case SM_TURN:
                m_btDir = 0;
                base.CalcActorFrame();
                break;
            case SM_LIGHTINGEX:
                StartCritical(pm.ActCritical);
                PlayMagicIfAny();
                break;
            case SM_HIT:
                StartCritical(pm.ActCritical);
                break;
            case SM_DIGDOWN:
                base.CalcActorFrame();
                break;
            default:
                m_btDir = 0;
                base.CalcActorFrame();
                break;
        }
    }

    private void StartCritical(TActionInfo action)
    {
        m_btDir = 0;
        m_nStartFrame = action.start + m_btDir * (action.frame + action.skip);
        m_nEndFrame = m_nStartFrame + action.frame - 1;
        m_dwFrameTime = action.ftime;
        m_dwStartTime = TimeGetTime;
        BoUseDieEffect = true;
        m_nEffectFrame = 0;
        m_nEffectStart = 0;
        m_nEffectEnd = m_nEffectStart + 9;
        m_dwEffectFrameTime = 62;
        Shift(m_btDir, 0, 0, 1);
    }

    private void LoadEffect()
    {
        AttackEffectSurface = null;
        if (!m_boUseEffect) return;
        var images = g_WMonImages.Indexs[15]
            ?? throw new InvalidOperationException("Centipede king effect image group 15 is required.");
        var frame = 100 + m_nEffectFrame - m_nEffectStart;
        AttackEffectSurface = m_ColorEffect switch
        {
            ceGrayScale => images.GetCachedGrayImage(frame, ref ax, ref ay),
            ceBright => images.GetCachedBrightImage(frame, ref ax, ref ay),
            _ => images.GetCachedImage(frame, ref ax, ref ay)
        };
    }

    public override void DrawEff(int dx, int dy)
    {
        if (m_boUseEffect && AttackEffectSurface is not null)
            GameCanvas.DrawBlend(dx + ax + m_nShiftX, dy + ay + m_nShiftY, AttackEffectSurface);
    }

    public override void LoadSurface(object? sender)
    {
        if (m_nChangeAppr >= 0) { base.LoadSurface(sender); return; }
        base.LoadSurface(sender);
        LoadEffect();
    }

    protected override void FinalizeActorResources()
    {
        base.FinalizeActorResources();
        AttackEffectSurface = null;
    }

    public override void Run()
    {
        if (m_nCurrentAction is SM_WALK or SM_BACKSTEP or SM_HORSERUN or SM_RUN) return;
        CheckLoadSurface();
        var oldEffectFrame = m_nEffectFrame;
        if (BoUseDieEffect && m_nCurrentFrame - m_nStartFrame >= 5)
        {
            BoUseDieEffect = false;
            m_boUseEffect = true;
            m_dwEffectStartTime = TimeGetTime;
            m_nEffectFrame = 0;
            LoadEffect();
        }
        if (m_boUseEffect && TimeGetTime - m_dwEffectStartTime > m_dwEffectFrameTime)
        {
            m_dwEffectStartTime = TimeGetTime;
            if (m_nEffectFrame < m_nEffectEnd) { ++m_nEffectFrame; LoadEffect(); }
            else m_boUseEffect = false;
        }
        if (oldEffectFrame != m_nEffectFrame) LoadSurface(this);
        base.Run();
    }
}

public sealed class TBigHeartMon : TKillingHerb
{
    public override void CalcActorFrame() { m_btDir = 0; base.CalcActorFrame(); }
}

public sealed class TSpiderHouseMon : TKillingHerb
{
    public override void CalcActorFrame() { m_btDir = 0; base.CalcActorFrame(); }
}

public sealed class TCastleDoor : TActor
{
    private TTexture? EffectSurface;
    private int ax, ay, oldunitx, oldunity;
    public bool BoDoorOpen;

    public TCastleDoor() { m_btDir = 0; m_nDownDrawLevel = 1; }

    private void ApplyDoorState(TDoorState state)
    {
        Map.MarkCanWalk(m_nCurrX, m_nCurrY - 2, true);
        Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 1, true);
        Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 2, true);
        var walkable = state != TDoorState.dsClose;
        Map.MarkCanWalk(m_nCurrX, m_nCurrY, walkable);
        Map.MarkCanWalk(m_nCurrX, m_nCurrY - 1, walkable);
        Map.MarkCanWalk(m_nCurrX, m_nCurrY - 2, walkable);
        Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 1, walkable);
        Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 2, walkable);
        Map.MarkCanWalk(m_nCurrX - 1, m_nCurrY - 1, walkable);
        Map.MarkCanWalk(m_nCurrX - 1, m_nCurrY, walkable);
        Map.MarkCanWalk(m_nCurrX - 1, m_nCurrY + 1, walkable);
        Map.MarkCanWalk(m_nCurrX - 2, m_nCurrY, walkable);
        if (state == TDoorState.dsOpen)
        {
            Map.MarkCanWalk(m_nCurrX, m_nCurrY - 2, false);
            Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 1, false);
            Map.MarkCanWalk(m_nCurrX + 1, m_nCurrY - 2, false);
        }
    }

    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0)
        {
            if (TKillingHerb.IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT;
            base.CalcActorFrame(); return;
        }
        m_boUseEffect = false; m_nCurrentFrame = -1;
        m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance);
        if (pm is null) return;
        m_sUserName = " ";
        switch (m_nCurrentAction)
        {
            case SM_NOWDEATH:
                SetFrames(pm.ActDie); Shift(m_btDir, 0, 0, 1); m_boUseEffect = true; ApplyDoorState(TDoorState.dsBroken); break;
            case SM_STRUCK:
                SetFrames(pm.ActStruck, directional: true, time: m_dwStruckFrameTime); Shift(m_btDir, 0, 0, 1); m_CustomMagicStatusEffect.m_nStruck = 0; break;
            case SM_DIGUP:
                SetFrames(pm.ActAttack, directional: false); ApplyDoorState(TDoorState.dsOpen); break;
            case SM_DIGDOWN:
                SetFrames(pm.ActCritical, directional: false); BoDoorOpen = false; m_boHoldPlace = true; ApplyDoorState(TDoorState.dsClose); break;
            case SM_DEATH:
                m_nStartFrame = pm.ActDie.start + pm.ActDie.frame - 1; m_nEndFrame = m_nStartFrame; m_nDefFrameCount = 0; ApplyDoorState(TDoorState.dsBroken); break;
            default:
                if (m_btDir < 3)
                {
                    m_nStartFrame = pm.ActStand.start + m_btDir * (pm.ActStand.frame + pm.ActStand.skip);
                    m_nEndFrame = m_nStartFrame; m_dwFrameTime = pm.ActStand.ftime; m_dwStartTime = TimeGetTime;
                    m_nDefFrameCount = 0; Shift(m_btDir, 0, 0, 1); BoDoorOpen = false; m_boHoldPlace = true; ApplyDoorState(TDoorState.dsClose);
                }
                else
                {
                    m_nStartFrame = pm.ActCritical.start; m_nEndFrame = m_nStartFrame; m_nDefFrameCount = 0;
                    BoDoorOpen = true; m_boHoldPlace = false; ApplyDoorState(TDoorState.dsOpen);
                }
                break;
        }
    }

    private void SetFrames(TActionInfo action, bool directional = false, int? time = null)
    {
        m_nStartFrame = action.start + (directional ? m_btDir * (action.frame + action.skip) : 0);
        m_nEndFrame = m_nStartFrame + action.frame - 1; m_dwFrameTime = time ?? action.ftime; m_dwStartTime = TimeGetTime;
    }

    public override int GetDefaultFrame(bool wmode)
    {
        if (m_nChangeAppr >= 0) return base.GetDefaultFrame(wmode);
        m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance); if (pm is null) return 0;
        if (m_boDeath) { m_nDownDrawLevel = 2; return pm.ActDie.start + pm.ActDie.frame - 1; }
        if (BoDoorOpen) { m_nDownDrawLevel = 2; return pm.ActCritical.start; }
        m_nDownDrawLevel = 1; return pm.ActStand.start + m_btDir * (pm.ActStand.frame + pm.ActStand.skip);
    }

    public override void ActionEnded()
    {
        if (m_nCurrentAction == SM_DIGUP) { BoDoorOpen = true; m_boHoldPlace = false; }
    }

    public override void LoadSurface(object? sender)
    {
        if (m_nChangeAppr >= 0) { base.LoadSurface(sender); return; }
        base.LoadSurface(this); EffectSurface = null;
        var image = g_WMonImages.Images[m_wAppearance];
        if (!m_boUseEffect || image is null) return;
        var frame = HerbActorConstants.DOORDEATHEFFECTBASE + (m_nCurrentFrame - m_nStartFrame);
        EffectSurface = GetImage(image, frame, ref ax, ref ay);
    }

    private TTexture? GetImage(TGameImages image, int frame, ref int x, ref int y) => m_ColorEffect switch
    {
        ceGrayScale => image.GetCachedGrayImage(frame, ref x, ref y),
        ceBright => image.GetCachedBrightImage(frame, ref x, ref y),
        _ => image.GetCachedImage(frame, ref x, ref y)
    };

    public override void Run()
    {
        if (Map.m_nCurUnitX != oldunitx || Map.m_nCurUnitY != oldunity)
            ApplyDoorState(m_boDeath ? TDoorState.dsBroken : BoDoorOpen ? TDoorState.dsOpen : TDoorState.dsClose);
        oldunitx = Map.m_nCurUnitX; oldunity = Map.m_nCurUnitY;
        base.Run();
    }

    public override void DrawChr(int dx, int dy, bool blend, bool boFlag)
    {
        if (m_nChangeAppr >= 0) { base.DrawChr(dx, dy, blend, boFlag); return; }
        base.DrawChr(dx, dy, blend, false);
        if (m_boUseEffect && !blend && EffectSurface is not null)
            GameCanvas.DrawBlend(dx + ax + m_nShiftX, dy + ay + m_nShiftY, EffectSurface);
    }

    protected override void FinalizeActorResources()
    {
        base.FinalizeActorResources();
        EffectSurface = null;
    }
}

public class TWallStructure : TActor
{
    protected TTexture? EffectSurface, BrokenSurface;
    protected int ax, ay, bx, by, deathframe;
    protected bool bomarkpos;

    public TWallStructure() { m_btDir = 0; bomarkpos = false; }
    protected override void FinalizeActorResources()
    {
        base.FinalizeActorResources();
        EffectSurface = BrokenSurface = null;
    }

    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0) { if (TKillingHerb.IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT; base.CalcActorFrame(); return; }
        m_boUseEffect = false; m_nCurrentFrame = -1; m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance); if (pm is null) return;
        m_sUserName = " "; deathframe = 0;
        switch (m_nCurrentAction)
        {
            case SM_NOWDEATH:
                SetFrames(pm.ActDie); deathframe = pm.ActStand.start + m_btDir; Shift(m_btDir, 0, 0, 1); m_boUseEffect = true; break;
            case SM_DEATH:
                m_nStartFrame = pm.ActDie.start + pm.ActDie.frame - 1; m_nEndFrame = m_nStartFrame; m_nDefFrameCount = 0; deathframe = pm.ActStand.start + m_btDir; break;
            case SM_DIGUP:
                SetFrames(pm.ActDie); deathframe = pm.ActStand.start + m_btDir; m_boUseEffect = true; break;
            default:
                m_nStartFrame = pm.ActStand.start + m_btDir; m_nEndFrame = m_nStartFrame; m_dwFrameTime = pm.ActStand.ftime; m_dwStartTime = TimeGetTime;
                m_nDefFrameCount = 0; Shift(m_btDir, 0, 0, 1); m_boHoldPlace = true;
                if (m_nCurrentAction == SM_TURN) deathframe = pm.ActStand.start + m_btDir;
                break;
        }
    }

    protected void SetFrames(TActionInfo action)
    { m_nStartFrame = action.start; m_nEndFrame = action.start + action.frame - 1; m_dwFrameTime = action.ftime; m_dwStartTime = TimeGetTime; }

    public override void LoadSurface(object? sender)
    {
        if (m_nChangeAppr >= 0) { base.LoadSurface(sender); return; }
        m_dwLoadSurfaceTime = MyGetTickCount; m_boLoadSurface = false; m_BodySurface = null; BrokenSurface = EffectSurface = null;
        var image = g_WMonImages.Images[m_wAppearance];
        if (deathframe > 0 && image is not null) m_BodySurface = GetImage(image, GetOffset(m_wAppearance) + deathframe, ref m_nPx, ref m_nPy);
        else base.LoadSurface(this);
        if (m_wAppearance < 904 && image is not null)
            BrokenSurface = GetImage(image, GetOffset(m_wAppearance) + 8 + m_btDir, ref bx, ref by);
        if (image is not null && m_boUseEffect && m_wAppearance < 904)
            EffectSurface = GetImage(image, HerbActorConstants.WALLLEFTBROKENEFFECTBASE + (m_nCurrentFrame - m_nStartFrame), ref ax, ref ay);
        ActionChanged();
    }

    protected TTexture? GetImage(TGameImages image, int frame, ref int x, ref int y) => m_ColorEffect switch
    {
        ceGrayScale => image.GetCachedGrayImage(frame, ref x, ref y),
        ceBright => image.GetCachedBrightImage(frame, ref x, ref y),
        _ => image.GetCachedImage(frame, ref x, ref y)
    };

    public override int GetDefaultFrame(bool wmode)
    {
        if (m_nChangeAppr >= 0) return base.GetDefaultFrame(wmode);
        m_nBodyOffset = GetOffset(m_wAppearance); var pm = GetRaceByPM(m_btRace, m_wAppearance);
        return pm is null ? 0 : pm.ActStand.start + m_btDir;
    }

    public override void DrawChr(int dx, int dy, bool blend, bool boFlag)
    {
        if (m_nChangeAppr >= 0) { base.DrawChr(dx, dy, blend, boFlag); return; }
        base.DrawChr(dx, dy, blend, boFlag);
        if (BrokenSurface is not null && !blend) GameCanvas.Draw(dx + bx + m_nShiftX, dy + by + m_nShiftY, BrokenSurface.ClientRect, BrokenSurface);
        if (m_boUseEffect && !blend && EffectSurface is not null) GameCanvas.DrawBlend(dx + ax + m_nShiftX, dy + ay + m_nShiftY, EffectSurface);
    }

    public override void Run()
    {
        if (m_boDeath) { if (bomarkpos) { Map.MarkCanWalk(m_nCurrX, m_nCurrY, true); bomarkpos = false; } }
        else if (!bomarkpos) { Map.MarkCanWalk(m_nCurrX, m_nCurrY, false); bomarkpos = true; }
        PlayScene.SetActorDrawLevel(this, 0); base.Run();
    }
}

public sealed class TNewWallStructure : TWallStructure
{
    public override void CalcActorFrame()
    {
        if (m_nChangeAppr >= 0) { if (TKillingHerb.IsBasicAttack(m_nCurrentAction)) m_nCurrentAction = SM_HIT; base.CalcActorFrame(); return; }
        m_boUseEffect = false; m_nCurrentFrame = -1; m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance); if (pm is null) return;
        m_sUserName = " "; deathframe = 0;
        switch (m_nCurrentAction)
        {
            case SM_NOWDEATH:
                SetFrames(pm.ActDie); deathframe = pm.ActStand.start + m_btDir; Shift(m_btDir, 0, 0, 1); break;
            case SM_DEATH:
                m_nStartFrame = pm.ActDie.start + pm.ActDie.frame - 1; m_nEndFrame = m_nStartFrame; m_nDefFrameCount = 0; break;
            case SM_DIGUP:
                SetFrames(pm.ActDie); deathframe = pm.ActStand.start + m_btDir; break;
            default:
                m_nStartFrame = pm.ActStand.start + m_btDir; m_nEndFrame = m_nStartFrame; m_dwFrameTime = pm.ActStand.ftime; m_dwStartTime = TimeGetTime;
                m_nDefFrameCount = 0; Shift(m_btDir, 0, 0, 1); m_boHoldPlace = true; break;
        }
    }

    public override void LoadSurface(object? sender)
    {
        if (m_nChangeAppr >= 0) { base.LoadSurface(sender); return; }
        m_dwLoadSurfaceTime = MyGetTickCount; m_boLoadSurface = false; m_BodySurface = null; BrokenSurface = EffectSurface = null;
        var image = g_WMonImages.Images[m_wAppearance];
        if (deathframe > 0 && image is not null) m_BodySurface = GetImage(image, GetOffset(m_wAppearance) + deathframe, ref m_nPx, ref m_nPy);
        else base.LoadSurface(this);
        var brokenImage = g_WMonImages.Images[m_wAppearance - 904];
        if (brokenImage is not null)
        {
            BrokenSurface = GetImage(brokenImage, GetOffset(m_wAppearance - 904) + 8 + m_btDir, ref bx, ref by);
            if (m_boUseEffect) EffectSurface = GetImage(brokenImage, HerbActorConstants.WALLLEFTBROKENEFFECTBASE + (m_nCurrentFrame - m_nStartFrame), ref ax, ref ay);
        }
        ActionChanged();
    }

    public override int GetDefaultFrame(bool wmode)
    {
        if (m_nChangeAppr >= 0) return base.GetDefaultFrame(wmode);
        m_nBodyOffset = GetOffset(m_wAppearance); var pm = GetRaceByPM(m_btRace, m_wAppearance);
        return pm is null ? 0 : pm.ActStand.start + m_btDir;
    }
}

public sealed class TSoccerBall : TActor { }

public sealed class TDragonBody : TKillingHerb
{
    public override void CalcActorFrame()
    {
        m_btDir = 0; m_boUseMagic = false; m_nCurrentFrame = -1; m_nBodyOffset = GetOffset(m_wAppearance);
        var pm = GetRaceByPM(m_btRace, m_wAppearance); if (pm is null) return;
        if (m_nCurrentAction == SM_DIGUP) { m_nMaxTick = pm.ActWalk.ftime; m_nCurTick = 0; m_nMoveStep = 1; Shift(m_btDir, 0, 0, 1); }
        m_nStartFrame = 0; m_nEndFrame = 1; m_dwFrameTime = 400; m_dwStartTime = TimeGetTime;
    }

    public override void DrawEff(int dx, int dy)
    {
        if (m_btDir is < 0 or > 7) return;
        if (m_BodySurface is not null) GameCanvas.DrawBlend(dx + m_nPx + m_nShiftX, dy + m_nPy + m_nShiftY, m_BodySurface);
    }

    public override void LoadSurface(object? sender)
    {
        if (m_nChangeAppr >= 0) { base.LoadSurface(sender); return; }
        m_dwLoadSurfaceTime = MyGetTickCount; m_boLoadSurface = false; m_BodySurface = null;
        var frame = GetOffset(m_wAppearance);
        m_BodySurface = m_ColorEffect switch
        {
            ceGrayScale => g_WDragonImg.GetCachedGrayImage(frame, ref m_nPx, ref m_nHpy),
            ceBright => g_WDragonImg.GetCachedBrightImage(frame, ref m_nPx, ref m_nHpy),
            _ => g_WDragonImg.GetCachedImage(frame, ref m_nPx, ref m_nHpy)
        };
        LoadActorIcons(); ActionChanged();
    }
}

// Dependency note: Actor action constants and fields, MonsterActionFrame,
// image cache APIs, map walkability, rendering, effect scheduling, and sound
// calls are owned by the original HGE client engine. Their C# implementations
// are intentionally not duplicated in this per-unit port.
